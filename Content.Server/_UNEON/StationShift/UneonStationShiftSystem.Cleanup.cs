using Content.Shared.DeviceNetwork.Components;
using Robust.Shared.Map.Components;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Content.Server._UNEON.StationShift;

public sealed partial class UneonStationShiftSystem
{
    // Adapted from Monolith-DS's GradualMapDeletionSystem. Share the budget between retired shifts.
    private static readonly TimeSpan MapCleanupBudget = TimeSpan.FromMilliseconds(4);
    private readonly Queue<(EntityUid Map, Stack<EntityUid> Entities)> _retiredMaps = new();

    private void RetireShiftMap(EntityUid map)
    {
        _map.SetPaused(map, true);
        var entities = new Stack<EntityUid>();
        var deviceLists = new List<EntityUid>();
        var children = Transform(map).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            AddEntity(child);
            if (!HasComp<MapGridComponent>(child))
                continue;

            var gridChildren = Transform(child).ChildEnumerator;
            while (gridChildren.MoveNext(out var gridChild))
                AddEntity(gridChild);
        }

        // Retire lists before their devices so clients cannot receive stale entity references.
        foreach (var list in deviceLists)
            entities.Push(list);

        _retiredMaps.Enqueue((map, entities));

        void AddEntity(EntityUid entity)
        {
            if (HasComp<DeviceListComponent>(entity) && !HasComp<MapGridComponent>(entity))
                deviceLists.Add(entity);
            else
                entities.Push(entity);
        }
    }

    private void UpdateRetiredMaps()
    {
        if (_retiredMaps.Count == 0)
            return;

        var started = Stopwatch.GetTimestamp();
        while (_retiredMaps.TryPeek(out var retired))
        {
            if (TerminatingOrDeleted(retired.Map))
            {
                _retiredMaps.Dequeue();
                continue;
            }

            while (retired.Entities.TryPop(out var entity))
            {
                if (!TerminatingOrDeleted(entity) && Transform(entity).MapUid == retired.Map)
                    Del(entity);

                if (Stopwatch.GetElapsedTime(started) >= MapCleanupBudget)
                    return;
            }

            Del(retired.Map);
            _retiredMaps.Dequeue();
            if (Stopwatch.GetElapsedTime(started) >= MapCleanupBudget)
                return;
        }
    }
}
