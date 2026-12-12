using Robust.Shared.Configuration;

namespace Content.Shared._Mono.CCVar;

/// <summary>
/// Contains CVars used by Mono.
/// </summary>
[CVarDefs]
public sealed partial class MonoCVars
{
    #region Cleanup

    /// <summary>
    ///     Whether to enable cleanup debug mode, making it run much more often.
    /// </summary>
    public static readonly CVarDef<bool> CleanupDebug =
        CVarDef.Create("mono.cleanup.debug", false, CVar.SERVERONLY);

    /// <summary>
    ///     Whether to log every single entity cleanup deletes.
    /// </summary>
    public static readonly CVarDef<bool> CleanupLog =
        CVarDef.Create("mono.cleanup.log", true, CVar.SERVERONLY);

    /// <summary>
    ///     Don't delete non-grids at most this close to a grid.
    /// </summary>
    public static readonly CVarDef<float> CleanupMaxGridDistance =
        CVarDef.Create("mono.cleanup.max_grid_distance", 30.0f, CVar.SERVERONLY);

    /// <summary>
    ///     How far away from any players can a mob be until it gets cleaned up.
    /// </summary>
    public static readonly CVarDef<float> MobCleanupDistance =
        CVarDef.Create("mono.cleanup.mob.distance", 1280.0f, CVar.SERVERONLY);

    /// <summary>
    ///     How far away from any players can a grid be until it gets cleaned up.
    /// </summary>
    public static readonly CVarDef<float> GridCleanupDistance =
        CVarDef.Create("mono.cleanup.grid.distance", 628.0f, CVar.SERVERONLY);

    /// <summary>
    ///     How much can a grid at most be worth for it to be cleaned up.
    /// </summary>
    public static readonly CVarDef<float> GridCleanupMaxValue =
        CVarDef.Create("mono.cleanup.grid.max_value", 30000.0f, CVar.SERVERONLY);

    /// <summary>
    ///     At most how many tiles for a grid to have for it to be cleaned up more aggressively.
    /// </summary>
    public static readonly CVarDef<int> GridCleanupAggressiveTiles =
        CVarDef.Create("mono.grid_cleanup_aggressive_tiles", 10, CVar.SERVERONLY);

    /// <summary>
    ///     Duration, in seconds, for how long a grid has to fulfill cleanup conditions to get cleaned up.
    /// </summary>
    public static readonly CVarDef<float> GridCleanupDuration =
        CVarDef.Create("mono.grid_cleanup_duration", 60f * 30f, CVar.SERVERONLY);

    /// <summary>
    ///     How far away from any players does a spaced entity have to be in order to get cleaned up.
    /// </summary>
    public static readonly CVarDef<float> SpaceCleanupDistance =
        CVarDef.Create("mono.cleanup.space.distance", 628f, CVar.SERVERONLY);

    /// <summary>
    ///     How much can a spaced entity at most be worth for it to be cleaned up.
    /// </summary>
    public static readonly CVarDef<float> SpaceCleanupMaxValue =
        CVarDef.Create("mono.cleanup.space.max_value", 3000.0f, CVar.SERVERONLY);

    /// <summary>
    ///     After a shuttle impact, how aggressively to sweep. Makes sweep more willing to delete items close to grids or players.
    /// </summary>
    public static readonly CVarDef<float> ImpactSweepAggression =
        CVarDef.Create("mono.cleanup.impact.aggression", 0.1f, CVar.SERVERONLY);

    /// <summary>
    ///     After a shuttle impact, in how much after the impact to perform the sweep.
    /// </summary>
    public static readonly CVarDef<float> ImpactSweepDelay =
        CVarDef.Create("mono.cleanup.impact.delay", 5.0f, CVar.SERVERONLY);

    /// <summary>
    ///     After a shuttle impact, in how much of a radius to immediately sweep for loose items.
    /// </summary>
    public static readonly CVarDef<float> ImpactSweepRadius =
        CVarDef.Create("mono.cleanup.impact.radius", 60.0f, CVar.SERVERONLY);

    #endregion
}
