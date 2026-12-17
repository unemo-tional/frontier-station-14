using Robust.Shared.Serialization;

namespace Content.Shared._NF.Shipyard.Events;

[Serializable, NetSerializable]
public sealed class ShipyardConsoleParkingMessage(bool recall) : BoundUserInterfaceMessage
{
    public readonly bool Recall = recall;
}
