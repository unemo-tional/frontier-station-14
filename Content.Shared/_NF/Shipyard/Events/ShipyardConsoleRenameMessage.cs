using Robust.Shared.Serialization;

namespace Content.Shared._NF.Shipyard.Events;

[Serializable, NetSerializable]
public sealed class ShipyardConsoleRenameMessage(string name) : BoundUserInterfaceMessage
{
    public const int Price = 10_000;
    public readonly string Name = name;
}
