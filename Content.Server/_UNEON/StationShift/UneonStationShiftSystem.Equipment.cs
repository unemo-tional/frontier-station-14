using System.Linq;
using System.Numerics;
using Content.Server.Access.Systems;
using Content.Server.DeviceLinking.Systems;
using Content.Shared._NF.Cargo.Components;
using Content.Server.Fax;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Server.Worldgen.Prototypes;
using Content.Server.Worldgen.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Fax.Components;
using Content.Shared.Roles;
using Content.Shared.Shuttles.Components;
using Content.Shared._NF.Shuttles.Components;
using Content.Shared._UNEON.StationShift;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;

namespace Content.Server._UNEON.StationShift;

public sealed partial class UneonStationShiftSystem
{
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private DeviceLinkSystem _cargoLinker = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private FaxSystem _fax = default!;
    [Dependency] private StationJobsSystem _jobs = default!;
    [Dependency] private IdCardConsoleSystem _idConsole = default!;
    [Dependency] private WorldControllerSystem _world = default!;
    [Dependency] private SharedTransformSystem _shiftTransform = default!;
    [Dependency] private MetaDataSystem _shiftMetadata = default!;

    private static readonly ResPath SalvageShuttlePath = new("/Maps/Shuttles/mining.yml");
    private static readonly ProtoId<WorldgenConfigPrototype> DebrisConfig = "NFDefault";
    private static readonly EntProtoId CargoTelepad = "UneonSillyCargoTelepad";
    private static readonly EntProtoId CaptainFax = "UneonSillyCaptainFax";
    private static readonly EntProtoId RouteBeacon = "FTLPoint";
    private static readonly LocId[] ShiftGoals =
    [
        "uneon-station-shift-goal-solar",
        "uneon-station-shift-goal-artifacts",
        "uneon-station-shift-goal-botany",
        "uneon-station-shift-goal-theatre",
    ];

    private EntityUid? _salvageShuttle;
    private EntityUid? _frontierRouteBeacon;

    private void EquipShift(EntityUid station, MapId map)
    {
        _prototypes.Index(DebrisConfig).Apply(_map.GetMap(map), _serialization, EntityManager);

        if (_stations.GetLargestGrid(station) is { } stationGrid &&
            _loader.TryLoadGrid(map, SalvageShuttlePath, out var grid, offset: new Vector2(192, 0)))
        {
            var shuttle = grid.Value.Owner;
            if (TryComp<ShuttleComponent>(shuttle, out var shuttleComponent))
            {
                _salvageShuttle = shuttle;
                EnsureComp<ShuttleFTLComponent>(shuttle);
                var route = AddComp<UneonShiftSalvageShuttleComponent>(shuttle);
                route.SillyMap = map;
                route.FrontierMap = _ticker.DefaultMap;
                Dirty(shuttle, route);
                _stations.AddGridToStation(station, shuttle);
                var docked = _shuttles.TryFTLDock(shuttle, shuttleComponent, stationGrid);
                OpenSalvageRoute(stationGrid, map);
                Log.Info($"Silly Island salvage shuttle {ToPrettyString(shuttle)} docked: {docked}.");
            }
            else
                QueueDel(shuttle);
        }

        // The station's request consoles all order from the same budget and deliver to its telepad.
        EntityUid? telepad = null;
        var pads = AllEntityQuery<MetaDataComponent, TransformComponent>();
        while (pads.MoveNext(out var padUid, out var padMeta, out var padTransform))
        {
            if (padTransform.MapID == map && padMeta.EntityPrototype?.ID == CargoTelepad.Id)
            {
                telepad = padUid;
                break;
            }
        }

        if (telepad is { } sink)
        {
            var orderConsoles = AllEntityQuery<NFCargoOrderConsoleComponent, TransformComponent>();
            while (orderConsoles.MoveNext(out var orderUid, out _, out var orderTransform))
            {
                if (orderTransform.MapID == map)
                    _cargoLinker.LinkDefaults(null, orderUid, sink);
            }
        }

        var goal = Loc.GetString(_random.Pick(ShiftGoals));
        var faxes = AllEntityQuery<FaxMachineComponent, MetaDataComponent, TransformComponent>();
        while (faxes.MoveNext(out var uid, out var fax, out var meta, out var xform))
        {
            if (xform.MapID == map && meta.EntityPrototype?.ID == CaptainFax.Id)
                _fax.Receive(uid, new FaxPrintout(goal, Loc.GetString("uneon-station-shift-goal-title"), locked: true), component: fax);
        }

        if (!TryComp<UneonStationShiftAccessComponent>(station, out var stationAccess))
            return;

        var presets = new Dictionary<ProtoId<JobPrototype>, List<ProtoId<AccessLevelPrototype>>>();
        foreach (var jobId in _jobs.GetJobs(station).Keys)
        {
            var job = _prototypes.Index(jobId);
            var tags = job.Access.ToHashSet();
            foreach (var group in job.AccessGroups)
                tags.UnionWith(_prototypes.Index(group).Tags);
            if (stationAccess.JobAccess.TryGetValue(jobId, out var extra))
                tags.UnionWith(extra);

            presets.Add(jobId, tags.ToList());
        }

        var consoles = AllEntityQuery<IdCardConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out var uid, out var console, out var xform))
        {
            if (xform.MapID == map)
                _idConsole.SetStationPresets(uid, console, presets);
        }
    }

    private void OpenSalvageRoute(EntityUid stationGrid, MapId shiftMap)
    {
        var shiftMapUid = _map.GetMap(shiftMap);
        if (_shuttles.TryAddFTLDestination(shiftMap, true, false, false, out var destination))
        {
            _shuttles.SetFTLWhitelist((shiftMapUid, destination), new EntityWhitelist
            {
                Components = ["UneonShiftSalvageShuttle"],
            });
        }

        var sillyPosition = _shiftTransform.GetWorldPosition(stationGrid) + new Vector2(192, 0);
        var sillyBeacon = Spawn(RouteBeacon, new MapCoordinates(sillyPosition, shiftMap));
        _shiftMetadata.SetEntityName(sillyBeacon, Loc.GetString("uneon-station-shift-route-silly"));

        var frontier = _ticker.DefaultMap;
        var frontierBeacon = Spawn(RouteBeacon, new MapCoordinates(new Vector2(192, 0), frontier));
        _shiftMetadata.SetEntityName(frontierBeacon, Loc.GetString("uneon-station-shift-route-frontier"));
        _frontierRouteBeacon = frontierBeacon;
    }

    private void CloseSalvageRoute(MapId shiftMap)
    {
        if (_salvageShuttle is { } shuttle && TryComp<TransformComponent>(shuttle, out var xform) &&
            xform.MapID != shiftMap)
        {
            // A crew already away from the station keeps its shuttle and cargo.
            if (TryComp<FTLComponent>(shuttle, out var flight) &&
                _shiftTransform.GetMapId(flight.TargetCoordinates) == shiftMap &&
                TryComp<TransformComponent>(_frontierRouteBeacon, out var beacon))
            {
                flight.TargetCoordinates = beacon.Coordinates;
                Dirty(shuttle, flight);
            }

            if (_shiftStation is { } station && !Deleted(station))
                _stations.RemoveGridFromStation(station, shuttle);
            RemComp<UneonShiftSalvageShuttleComponent>(shuttle);
        }

        _salvageShuttle = null;
        QueueDel(_frontierRouteBeacon);
        _frontierRouteBeacon = null;
    }
}
