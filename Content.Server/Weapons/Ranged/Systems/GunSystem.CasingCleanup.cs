using Content.Server._LuaM.Weapons;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private SpentCasingDespawnSystem _spentCasings = default!;

    protected override void OnCartridgeSpentChanged(EntityUid uid, CartridgeAmmoComponent cartridge)
    {
        _spentCasings.UpdateTimer((uid, cartridge));
    }
}
