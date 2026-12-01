using System.Linq;
using Content.Server._NF.Shipyard.Components;
using Content.Server.Shuttles.Components;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared.Access.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.PDA;
using Content.Shared.Shuttles.Components;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedAudioSystem _lockAudio = default!;

    private void InitializeOwnerLock()
    {
        SubscribeLocalEvent<ShuttleConsoleComponent, AfterInteractUsingEvent>(OnOwnerLockSwipe);
        SubscribeLocalEvent<ShuttleConsoleComponent, GetVerbsEvent<AlternativeVerb>>(AddOwnerLockVerb);
        SubscribeLocalEvent<ShuttleConsoleComponent, ActivatableUIOpenAttemptEvent>(OnOwnerLockOpen);
        SubscribeLocalEvent<DroneConsoleComponent, ActivatableUIOpenAttemptEvent>((uid, _, args) => CheckDroneOwnerLockOpen(uid, args));
        SubscribeLocalEvent<NFDroneConsoleComponent, ActivatableUIOpenAttemptEvent>((uid, _, args) => CheckDroneOwnerLockOpen(uid, args));
        SubscribeLocalEvent<ShuttleConsoleComponent, BoundUserInterfaceMessageAttempt>(OnOwnerLockMessage);
        SubscribeLocalEvent<DroneConsoleComponent, BoundUserInterfaceMessageAttempt>((uid, _, args) => CheckDroneOwnerLockMessage(uid, args));
        SubscribeLocalEvent<NFDroneConsoleComponent, BoundUserInterfaceMessageAttempt>((uid, _, args) => CheckDroneOwnerLockMessage(uid, args));
    }

    /// <summary>
    /// Locks all current and future shuttle consoles on a newly purchased grid.
    /// </summary>
    public void LockPurchasedShuttle(EntityUid grid)
    {
        EnsureComp<ShuttleOwnerLockedComponent>(grid);
    }

    private bool IsOwnerLocked(EntityUid console)
    {
        return HasComp<ShuttleOwnerLockedComponent>(Transform(console).GridUid);
    }

    private void OnOwnerLockOpen(EntityUid uid, ShuttleConsoleComponent component, ActivatableUIOpenAttemptEvent args)
    {
        CheckOwnerLockOpen(uid, args);
    }

    private void CheckDroneOwnerLockOpen(EntityUid uid, ActivatableUIOpenAttemptEvent args)
    {
        if (GetDroneConsole(uid) is { } console)
            CheckOwnerLockOpen(console, args);
    }

    private void CheckOwnerLockOpen(EntityUid console, ActivatableUIOpenAttemptEvent args)
    {
        if (!IsOwnerLocked(console))
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("uneon-shuttle-owner-lock-blocked"), console, args.User);
    }

    private void OnOwnerLockMessage(EntityUid uid, ShuttleConsoleComponent component, BoundUserInterfaceMessageAttempt args)
    {
        if (ShuttleConsoleUiKey.Key.Equals(args.UiKey) && IsOwnerLocked(uid))
            args.Cancel();
    }

    private void CheckDroneOwnerLockMessage(EntityUid uid, BoundUserInterfaceMessageAttempt args)
    {
        if (ShuttleConsoleUiKey.Key.Equals(args.UiKey) && GetDroneConsole(uid) is { } console && IsOwnerLocked(console))
            args.Cancel();
    }

    private EntityUid? GetDeedCredential(EntityUid item)
    {
        if (TryComp<PdaComponent>(item, out var pda))
            return pda.ContainedId;

        return HasComp<IdCardComponent>(item) || HasComp<ShipyardVoucherComponent>(item) ? item : null;
    }

    private void OnOwnerLockSwipe(EntityUid uid, ShuttleConsoleComponent component, AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || GetDeedCredential(args.Used) is not { } credential ||
            !TryGetOwnedGrid(uid, out var grid))
            return;

        args.Handled = true;
        if (!HasMatchingDeed(credential, grid))
        {
            _popup.PopupEntity(Loc.GetString("uneon-shuttle-owner-lock-wrong-deed"), uid, args.User);
            return;
        }

        ToggleOwnerLock(uid, grid, args.User);
    }

    private void AddOwnerLockVerb(EntityUid uid, ShuttleConsoleComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !TryGetOwnedGrid(uid, out var grid))
            return;

        foreach (var item in _hands.EnumerateHeld(args.User))
        {
            if (GetDeedCredential(item) is not { } credential || !HasMatchingDeed(credential, grid))
                continue;

            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString(IsOwnerLocked(uid) ? "uneon-shuttle-owner-unlock-verb" : "uneon-shuttle-owner-lock-verb"),
                Act = () =>
                {
                    if (_hands.EnumerateHeld(args.User).Contains(item) &&
                        GetDeedCredential(item) == credential &&
                        TryGetOwnedGrid(uid, out var currentGrid) && currentGrid == grid &&
                        HasMatchingDeed(credential, grid))
                        ToggleOwnerLock(uid, grid, args.User);
                },
            });
            return;
        }
    }

    private bool TryGetOwnedGrid(EntityUid console, out EntityUid grid)
    {
        grid = Transform(console).GridUid ?? EntityUid.Invalid;
        return grid.Valid && TryComp<ShuttleDeedComponent>(grid, out var deed) && deed.ShuttleUid == grid;
    }

    private bool HasMatchingDeed(EntityUid credential, EntityUid grid)
    {
        return TryComp<ShuttleDeedComponent>(credential, out var deed) && deed.ShuttleUid == grid;
    }

    private void ToggleOwnerLock(EntityUid console, EntityUid grid, EntityUid user)
    {
        var locked = !HasComp<ShuttleOwnerLockedComponent>(grid);
        if (locked)
        {
            EnsureComp<ShuttleOwnerLockedComponent>(grid);
            var consoles = EntityQueryEnumerator<ShuttleConsoleComponent, TransformComponent>();
            while (consoles.MoveNext(out var uid, out var helm, out var xform))
            {
                if (xform.GridUid != grid)
                    continue;

                _ui.CloseUi(uid, ShuttleConsoleUiKey.Key);
                foreach (var pilot in helm.SubscribedPilots.ToArray())
                    RemovePilot(pilot);
            }

            CloseLinkedDroneConsoles<DroneConsoleComponent>(grid);
            CloseLinkedDroneConsoles<NFDroneConsoleComponent>(grid);
        }
        else
        {
            RemComp<ShuttleOwnerLockedComponent>(grid);
        }

        _lockAudio.PlayPvs(new SoundPathSpecifier("/Audio/Machines/id_swipe.ogg"), console);
        _popup.PopupEntity(Loc.GetString(locked ? "uneon-shuttle-owner-lock-set" : "uneon-shuttle-owner-lock-cleared"), console, user);
    }

    private void CloseLinkedDroneConsoles<T>(EntityUid grid) where T : IComponent
    {
        var drones = EntityQueryEnumerator<T>();
        while (drones.MoveNext(out var uid, out _))
        {
            if (_ui.IsUiOpen(uid, ShuttleConsoleUiKey.Key) &&
                GetDroneConsole(uid) is { } target && Transform(target).GridUid == grid)
                _ui.CloseUi(uid, ShuttleConsoleUiKey.Key);
        }
    }
}
