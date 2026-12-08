using Content.Shared.Access;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._UNEON.StationShift;

/// <summary>
/// Additional ID card access issued to crew spawning on this station.
/// </summary>
[RegisterComponent]
public sealed partial class UneonStationShiftAccessComponent : Component
{
    [DataField(required: true)]
    public Dictionary<ProtoId<JobPrototype>, HashSet<ProtoId<AccessLevelPrototype>>> JobAccess = new();
}
