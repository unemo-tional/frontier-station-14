using Content.Shared._NF.Shipyard.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NF.Shipyard.Events;

/// <summary>
///     Purchase a Vessel from the console
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsolePurchaseMessage : BoundUserInterfaceMessage
{
    public readonly ProtoId<VesselPrototype> Vessel;
    public readonly ProtoId<ShuttleAtmospherePrototype>? Atmosphere;

    public readonly string? CustomName;
    public readonly NetEntity? Dock;

    public ShipyardConsolePurchaseMessage(ProtoId<VesselPrototype> vessel, ProtoId<ShuttleAtmospherePrototype>? atmosphere,
        string? customName = null, NetEntity? dock = null)
    {
        Vessel = vessel;
        Atmosphere = atmosphere;
        CustomName = customName;
        Dock = dock;
    }
}
