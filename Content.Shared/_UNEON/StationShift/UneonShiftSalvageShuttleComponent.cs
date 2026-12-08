using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._UNEON.StationShift;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UneonShiftSalvageShuttleComponent : Component
{
    [AutoNetworkedField] public MapId SillyMap;
    [AutoNetworkedField] public MapId FrontierMap;
}
