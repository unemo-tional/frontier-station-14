using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Stacks;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.Construction.Interaction;

public sealed class AtmosFanConstruction : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [TestCase("AtmosDeviceFanTiny", 15)]
    [TestCase("AtmosDeviceFanDirectional", 5)]
    public async Task BuildsWithGoldInHandAndSteelInBackpack(string fan, int cost)
    {
        var gold = await PlaceInHands("IngotGold", cost + 1);
        var coordinates = SEntMan.GetCoordinates(PlayerCoords);
        var steel = await SpawnEntity(("SheetSteel", cost + 1), coordinates);

        await Server.WaitPost(() =>
        {
            var backpack = SEntMan.SpawnEntity("ClothingBackpack", coordinates);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, backpack, "back", silent: true), Is.True);
            Assert.That(SEntMan.System<SharedStorageSystem>().Insert(backpack, steel, out _, playSound: false), Is.True);
        });

        await StartConstruction(fan);
        await Interact();
        ClientAssertPrototype(fan, Target);

        await Server.WaitPost(() =>
        {
            Assert.That(SEntMan.GetComponent<StackComponent>(ToServer(gold)).Count, Is.EqualTo(1));
            Assert.That(SEntMan.GetComponent<StackComponent>(steel).Count, Is.EqualTo(1));
        });
    }
}
