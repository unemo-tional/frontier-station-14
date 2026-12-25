using Content.Server.Cargo.Systems;
using Content.Shared.Stacks;
using Content.Shared._UNEON.Compatibility.PrototypeSerialization;

namespace Content.Server.Cargo.Components;

[RegisterComponent]
[Access(typeof(CargoSystem))]
public sealed partial class CargoPalletConsoleComponent : Component;
