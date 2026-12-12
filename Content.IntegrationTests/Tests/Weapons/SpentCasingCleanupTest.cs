using Content.Server._LuaM.Weapons;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.IntegrationTests.Tests.Weapons;

[TestFixture]
public sealed class SpentCasingCleanupTest
{
    private static readonly EntProtoId SpentCasing = "CartridgePistolSpent";

    [Test]
    public async Task LifetimeStopsInAmmoContainerAndResumesWhenRemoved()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var containers = server.System<SharedContainerSystem>();
        var cleanup = server.System<SpentCasingDespawnSystem>();

        await server.WaitAssertion(() =>
        {
            var casing = entities.SpawnEntity(SpentCasing, map.GridCoords);
            var cartridge = entities.GetComponent<CartridgeAmmoComponent>(casing);
            var holder = entities.SpawnEntity(null, map.GridCoords);
            entities.AddComponent<GunComponent>(holder);
            var chamber = containers.EnsureContainer<Container>(holder, "test-chamber");

            cleanup.UpdateTimer((casing, cartridge));
            Assert.That(entities.GetComponent<TimedDespawnComponent>(casing).Lifetime, Is.EqualTo(30f));
            Assert.That(containers.Insert(casing, chamber), Is.True);
            Assert.That(entities.HasComponent<TimedDespawnComponent>(casing), Is.False);
            Assert.That(containers.Remove(casing, chamber), Is.True);
            Assert.That(entities.GetComponent<TimedDespawnComponent>(casing).Lifetime, Is.EqualTo(30f));
        });

        await pair.CleanReturnAsync();
    }
}
