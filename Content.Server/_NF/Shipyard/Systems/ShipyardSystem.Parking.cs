using System.Linq;
using System.Numerics;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Server._NF.Shipyard.Components;
using Content.Shared._NF.Shipyard;
using Content.Server.Shuttles.Systems;
using Content.Shared._NF.Bank.Components;
using Content.Shared._NF.Shipyard.BUI;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared._NF.Shipyard.Events;
using Content.Shared.Access.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Database;
using Robust.Shared.Map;

namespace Content.Server._NF.Shipyard.Systems;

public sealed partial class ShipyardSystem
{
    private readonly Dictionary<EntityUid, (EntityUid Station, MapId Map)> _parkedShuttles = new();

    internal bool IsStationParked(EntityUid station)
    {
        return _parkedShuttles.Count > 0 && _station.GetLargestGrid(station) is { } grid &&
            _parkedShuttles.ContainsKey(grid);
    }

    private ShipyardParkingStatus GetParkingStatus(EntityUid console, EntityUid? targetId)
    {
        if (!TryComp<ShuttleDeedComponent>(targetId, out var deed) ||
            deed.ShuttleUid is not { } shuttle || Deleted(shuttle))
            return ShipyardParkingStatus.Unavailable;

        if (!_parkedShuttles.TryGetValue(shuttle, out var parking))
            return ShipyardParkingStatus.CanPark;

        return _station.GetOwningStation(console) == parking.Station
            ? ShipyardParkingStatus.ParkedHere
            : ShipyardParkingStatus.ParkedElsewhere;
    }

    private void OnParkingMessage(EntityUid uid, ShipyardConsoleComponent console, ShipyardConsoleParkingMessage args)
    {
        if (!_enabled || !console.Initialized ||
            !TryComp<BankAccountComponent>(args.Actor, out var bank) ||
            console.TargetIdSlot.ContainerSlot?.ContainedEntity is not { } targetId ||
            !TryComp<ShuttleDeedComponent>(targetId, out var deed) ||
            deed.ShuttleUid is not { } shuttle || TerminatingOrDeleted(shuttle) || !HasComp<ShuttleComponent>(shuttle) ||
            _station.GetOwningStation(uid) is not { } station ||
            _station.GetLargestGrid(station) is not { } stationGrid ||
            args.UiKey is not ShipyardConsoleUiKey key)
            return;

        if (TryComp<AccessReaderComponent>(uid, out var reader) && !_access.IsAllowed(args.Actor, uid, reader))
        {
            ConsolePopup(args.Actor, Loc.GetString("comms-console-permission-denied"));
            PlayDenySound(args.Actor, uid, console);
            return;
        }

        var error = args.Recall ? RecallShuttle(shuttle, station, stationGrid) : ParkShuttle(shuttle, station, stationGrid);
        if (error != null)
        {
            ConsolePopup(args.Actor, error);
            PlayDenySound(args.Actor, uid, console);
            return;
        }

        var message = args.Recall ? "shipyard-parking-returned" : "shipyard-parking-stored";
        ConsolePopup(args.Actor, Loc.GetString(message));
        PlayConfirmSound(args.Actor, uid, console);
        _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low,
            $"{ToPrettyString(args.Actor):actor} {(args.Recall ? "recalled" : "parked")} {ToPrettyString(shuttle)} via {ToPrettyString(uid)}");
        EntityManager.System<ShuttleConsoleSystem>().RefreshShuttleConsoles();
        EntityManager.System<StationJobsSystem>().UpdateJobsAvailable();

        var voucher = HasComp<ShipyardVoucherComponent>(targetId);
        var sellValue = voucher ? 0 : CalculateShipResaleValue((uid, console), (int)_pricing.AppraiseGrid(shuttle, LacksPreserveOnSaleComp));
        RefreshState(uid, bank.Balance, true, GetFullName(deed), sellValue, targetId, key, voucher);
    }

    internal string? ParkShuttle(EntityUid shuttle, EntityUid station, EntityUid stationGrid)
    {
        if (_parkedShuttles.ContainsKey(shuttle) || HasComp<FTLComponent>(shuttle))
            return Loc.GetString("shipyard-parking-dock-first");

        var connected = _docking.GetDocks(shuttle).Where(dock => dock.Comp.Docked).ToArray();
        if (connected.Length == 0 || connected.Any(dock =>
            dock.Comp.DockedWith is not { } other || Transform(other).GridUid != stationGrid))
            return Loc.GetString("shipyard-parking-dock-first");

        if (FoundOrganics(shuttle, GetEntityQuery<MobStateComponent>(), GetEntityQuery<TransformComponent>()) is { } occupant)
            return Loc.GetString("shipyard-parking-occupied", ("name", occupant));

        var mapEntity = _map.CreateMap(out var map);
        foreach (var dock in connected)
            _docking.Undock(dock);

        _transform.SetCoordinates(shuttle, Transform(shuttle), new EntityCoordinates(mapEntity, Vector2.Zero));
        _map.SetPaused(map, true);
        _parkedShuttles.Add(shuttle, (station, map));
        return null;
    }

    internal string? RecallShuttle(EntityUid shuttle, EntityUid station, EntityUid stationGrid)
    {
        if (!_parkedShuttles.TryGetValue(shuttle, out var parking) || parking.Station != station)
            return Loc.GetString("shipyard-parking-elsewhere");

        var config = _docking.GetDockingConfig(shuttle, stationGrid, dockType: DockType.Airlock);
        if (config == null)
            return Loc.GetString("shipyard-parking-no-dock");

        _shuttle.FTLDock((shuttle, Transform(shuttle)), config);
        _parkedShuttles.Remove(shuttle);
        if (_map.MapExists(parking.Map))
            _map.DeleteMap(parking.Map);

        return null;
    }

    private void CleanupParking()
    {
        foreach (var (_, map) in _parkedShuttles.Values)
        {
            if (_map.MapExists(map))
                _map.DeleteMap(map);
        }

        _parkedShuttles.Clear();
    }
}
