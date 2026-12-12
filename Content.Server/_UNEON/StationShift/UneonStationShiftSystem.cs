using Content.Server._Mono.Cleanup;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking;
using Content.Server.Maps;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared._UNEON.StationShift;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._UNEON.StationShift;

public sealed partial class UneonStationShiftSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameMapManager _gameMaps = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private StationSystem _stations = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private ShuttleSystem _shuttles = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<GameMapPrototype> ShiftMap = "UneonStationShiftSilly";
    private static readonly ResPath CentcommPath = new("/Maps/centcomm.yml");
    private static readonly ResPath ShuttlePath = new("/Maps/Shuttles/emergency_box.yml");
    private static readonly TimeSpan BoardingTime = TimeSpan.FromMinutes(2);
    public static readonly LocId EvacuationCalled = "uneon-station-shift-evacuation-called";

    private MapId? _shiftMap;
    private EntityUid? _shiftStation;
    private EntityUid? _evacuationShuttle;
    private MapId? _evacuationStagingMap;
    private EntityUid? _centcomm;
    private TimeSpan? _departure;
    private bool _evacuationCalled;
    private bool _evacuationArrived;
    private bool _returningToCentcomm;

    public bool IsOnShiftMap(EntityUid entity)
    {
        return _shiftMap is { } map && TryComp<TransformComponent>(entity, out var xform) && xform.MapID == map;
    }

    public bool EvacuationActive => _evacuationCalled && _evacuationShuttle is { } shuttle && !Deleted(shuttle);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
        SubscribeLocalEvent<UneonShiftEvacuationComponent, FTLCompletedEvent>(OnEvacuationArrival);
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New == GameRunLevel.InRound)
        {
            if (_gameMaps.GetSelectedMap()?.ID == "Frontier" && _shiftMap == null)
                Log.Info(Loc.GetString(StartShift()));
            return;
        }

        if (args.New != GameRunLevel.PreRoundLobby)
            return;

        _shiftMap = null;
        _retiredMaps.Clear();
        _shiftStation = null;
        _evacuationShuttle = null;
        _evacuationStagingMap = null;
        _centcomm = null;
        _departure = null;
        _evacuationCalled = false;
        _evacuationArrived = false;
        _returningToCentcomm = false;
        _salvageShuttle = null;
        QueueDel(_frontierRouteBeacon);
        _frontierRouteBeacon = null;
    }

    public LocId StartShift()
    {
        if (_ticker.RunLevel != GameRunLevel.InRound)
            return "uneon-station-shift-round-required";

        if (_shiftMap != null)
            return "uneon-station-shift-already-started";

        var prototype = _prototypes.Index(ShiftMap);
        var grids = _ticker.LoadGameMap(prototype, out var mapId, stationName: prototype.MapName);
        foreach (var grid in grids)
            EnsureComp<CleanupImmuneComponent>(grid);

        foreach (var grid in grids)
        {
            if (!TryComp<StationMemberComponent>(grid, out var member))
                continue;

            _shiftStation = member.Station;
            _shiftMap = mapId;
            EnsureComp<UneonSillyEconomyComponent>(_map.GetMap(mapId));
            if (!_map.IsInitialized(mapId))
                _map.InitializeMap(mapId);
            if (!PrepareEvacuation())
            {
                EndShift();
                return "uneon-station-shift-evacuation-failed";
            }
            EquipShift(member.Station, mapId);
            return "uneon-station-shift-started";
        }

        _map.DeleteMap(mapId);
        return "uneon-station-shift-station-missing";
    }

    public LocId EndShift()
    {
        if (_shiftMap is not { } mapId)
            return "uneon-station-shift-inactive";

        if (EvacuationActive && !_evacuationArrived)
            return "uneon-station-shift-evacuation-active";

        CloseSalvageRoute(mapId);

        if (_map.TryGetMap(mapId, out var map))
        {
            _world.DeleteMapChunks(map.Value);
            RetireShiftMap(map.Value);
        }

        if (_shiftStation is { } station && !Deleted(station))
            _stations.DeleteStation(station);

        if (_evacuationStagingMap is { } staging && _map.MapExists(staging))
            _map.DeleteMap(staging);

        _shiftMap = null;
        _shiftStation = null;
        _evacuationShuttle = null;
        _evacuationStagingMap = null;
        _departure = null;
        _evacuationCalled = false;
        _evacuationArrived = false;
        _returningToCentcomm = false;
        return "uneon-station-shift-ended";
    }

    private bool PrepareEvacuation()
    {
        if (_centcomm == null || Deleted(_centcomm))
        {
            _map.CreateMap(out var centcommMap);
            if (!_loader.TryLoadGrid(centcommMap, CentcommPath, out var centcomm))
            {
                _map.DeleteMap(centcommMap);
                return false;
            }

            _centcomm = centcomm.Value.Owner;
            _map.SetPaused(centcommMap, true);
        }

        // Keep the next shuttle separate from Central Command, where earlier crews may still be playing.
        _map.CreateMap(out var staging);
        if (!_loader.TryLoadGrid(staging, ShuttlePath, out var grid))
        {
            _map.DeleteMap(staging);
            return false;
        }

        var shuttle = grid.Value.Owner;
        if (!HasComp<ShuttleComponent>(shuttle))
        {
            _map.DeleteMap(staging);
            return false;
        }

        _evacuationStagingMap = staging;
        _evacuationShuttle = shuttle;
        AddComp<UneonShiftEvacuationComponent>(shuttle);
        _map.SetPaused(staging, true);
        return true;
    }

    public LocId CallEvacuation()
    {
        if (_shiftStation is not { } station || _stations.GetLargestGrid(station) is not { } stationGrid)
            return "uneon-station-shift-inactive";

        if (EvacuationActive)
            return "uneon-station-shift-evacuation-active";

        if (_evacuationShuttle is not { } shuttle || !TryComp<ShuttleComponent>(shuttle, out var shuttleComponent) ||
            HasComp<FTLComponent>(shuttle) || _centcomm is not { } centcomm || Deleted(centcomm))
            return "uneon-station-shift-evacuation-failed";

        if (_evacuationStagingMap is { } staging && _map.MapExists(staging))
            _map.SetPaused(staging, false);

        _departure = null;
        _returningToCentcomm = false;
        _shuttles.FTLToDock(shuttle, shuttleComponent, stationGrid, priorityTag: "DockArrivals");
        _evacuationCalled = true;
        _chat.DispatchStationAnnouncement(stationGrid, Loc.GetString(EvacuationCalled));
        return EvacuationCalled;
    }

    private void OnEvacuationArrival(Entity<UneonShiftEvacuationComponent> ent, ref FTLCompletedEvent args)
    {
        if (_evacuationShuttle != ent.Owner)
            return;

        if (Transform(ent.Owner).MapID == _shiftMap)
        {
            _returningToCentcomm = false;
            _departure = _timing.CurTime + BoardingTime;
            Log.Info("Silly Island evacuation shuttle arrived at the station.");
            if (_shiftStation is { } station && _stations.GetLargestGrid(station) is { } grid)
                _chat.DispatchStationAnnouncement(grid, Loc.GetString("uneon-station-shift-evacuation-board"));
        }
        else if (_returningToCentcomm && _centcomm is { } centcomm && !Deleted(centcomm) &&
                 Transform(centcomm).MapUid == args.MapUid)
        {
            _evacuationArrived = true;
        }
        else
            _evacuationCalled = false;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateRetiredMaps();

        if (_ticker.RunLevel != GameRunLevel.InRound)
            return;

        if (_evacuationArrived)
        {
            Log.Info("Silly Island evacuation shuttle reached Central Command. Closing the station shift.");
            EndShift();
            return;
        }

        if (_departure is not { } departure || _timing.CurTime < departure ||
            _evacuationShuttle is not { } shuttle || HasComp<FTLComponent>(shuttle) ||
            !TryComp<ShuttleComponent>(shuttle, out var shuttleComponent) ||
            _centcomm is not { } centcomm || Deleted(centcomm))
        {
            return;
        }

        _departure = null;
        _returningToCentcomm = true;
        _map.SetPaused(Transform(centcomm).MapID, false);
        _shuttles.FTLToDock(shuttle, shuttleComponent, centcomm);
    }
}
