using System.Linq;
using Content.Server.Wagging;
using Content.Shared.Body.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._UNEON;

[TestFixture]
public sealed class ArkanaTest
{
    private static readonly ProtoId<MarkingPrototype> HiveTattoo = "TattooHiveChest";
    private static readonly ProtoId<MarkingPrototype> MaleBodyHair = "BodyhairHumanMale";

    [Test]
    public async Task ArkanaProfileKeepsThreeColoredHairLayersAndHumanMarkings()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies("Arkana").WithSex(Sex.Male);
            var legacy = profile.Appearance.WithHairStyleName("HumanHairAfro").WithHairColor(Color.Red);
            var existingMob = server.EntMan.SpawnEntity("MobArkana", map.GridCoords);
            var appearanceSystem = server.EntMan.System<SharedHumanoidAppearanceSystem>();
            appearanceSystem.LoadProfile(existingMob, profile.WithCharacterAppearance(
                HumanoidCharacterAppearance.EnsureValid(legacy, profile.Species, profile.Sex)));
            var existingAppearance = server.EntMan.GetComponent<HumanoidAppearanceComponent>(existingMob);
            Assert.That(existingAppearance.MarkingSet.Markings[MarkingCategories.Hair].Single(),
                Is.EqualTo(new Marking("HumanHairAfro", new[] { Color.Red })));
            server.EntMan.DeleteEntity(existingMob);

            var hair = new[]
            {
                new Marking("HumanHairAfro", new[] { Color.Red }),
                new Marking("HumanHairAfro2", new[] { Color.Blue }),
                new Marking("HumanHairBaby", new[] { Color.Green }),
                new Marking("HumanHairBigafro", new[] { Color.White }),
            };
            var markings = hair.ToList();
            markings.Insert(1, new Marking("HumanHairAfro", new[] { Color.White }));
            markings.Add(server.ProtoMan.Index(HiveTattoo).AsMarking());
            markings.Add(server.ProtoMan.Index(MaleBodyHair).AsMarking());
            var validated = HumanoidCharacterAppearance.EnsureValid(legacy.WithMarkings(markings), profile.Species, profile.Sex);
            var reloaded = validated.WithMarkings(validated.Markings.Select(marking =>
                Marking.ParseFromDbString(marking.ToString())!).ToList());

            var mob = server.EntMan.SpawnEntity("MobArkana", map.GridCoords);
            appearanceSystem.LoadProfile(mob, profile.WithCharacterAppearance(reloaded));
            var appearance = server.EntMan.GetComponent<HumanoidAppearanceComponent>(mob);
            Assert.That(appearance.MarkingSet.Markings[MarkingCategories.Hair], Is.EqualTo(hair.Take(3)));
            Assert.That(appearance.MarkingSet.Markings[MarkingCategories.Chest].Select(marking => marking.MarkingId),
                Is.EquivalentTo(new[] { "TattooHiveChest", "BodyhairHumanMale" }));
            Assert.That(appearance.MarkingSet.Markings[MarkingCategories.Tail].Single().MarkingId, Is.EqualTo("ArkanaTail"));
            server.EntMan.DeleteEntity(mob);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ArkanaKeepsHumanOrgansAndCanWearStandardEquipment()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var species = server.ProtoMan.Index<SpeciesPrototype>("Arkana");
            Assert.That(species.RoundStart, Is.True);
            var human = server.ProtoMan.Index<BodyPrototype>("Human");
            var arkana = server.ProtoMan.Index<BodyPrototype>("Arkana");
            foreach (var (slot, humanSlot) in human.Slots)
                Assert.That(arkana.Slots[slot].Organs, Is.EquivalentTo(humanSlot.Organs));

            var inventory = entities.System<InventorySystem>();
            var appearance = entities.System<SharedHumanoidAppearanceSystem>();
            foreach (var sex in new[] { Sex.Male, Sex.Female })
            {
                var mob = entities.SpawnEntity("MobArkana", map.GridCoords);
                appearance.SetSex(mob, sex);
                var humanoid = entities.GetComponent<HumanoidAppearanceComponent>(mob);
                Assert.That(humanoid.Species.ToString(), Is.EqualTo("Arkana"));
                Assert.That(humanoid.MarkingSet.Markings[MarkingCategories.Tail].Single().MarkingId,
                    Is.EqualTo("ArkanaTail"));
                var wagging = entities.System<WaggingSystem>();
                Assert.That(wagging.TryToggleWagging(mob), Is.True);
                Assert.That(humanoid.MarkingSet.Markings[MarkingCategories.Tail].Single().MarkingId,
                    Is.EqualTo("ArkanaTailAnimated"));
                Assert.That(wagging.TryToggleWagging(mob), Is.True);

                var uniform = entities.SpawnEntity("ClothingUniformJumpsuitColorGrey", map.GridCoords);
                var suit = entities.SpawnEntity("ClothingOuterHardsuitSyndie", map.GridCoords);
                var helmet = entities.SpawnEntity("ClothingHeadHelmetHardsuitSyndie", map.GridCoords);
                Assert.That(inventory.TryEquip(mob, uniform, "jumpsuit", silent: true), Is.True);
                Assert.That(inventory.TryEquip(mob, suit, "outerClothing", silent: true), Is.True);
                Assert.That(inventory.TryEquip(mob, helmet, "head", silent: true), Is.True);
                entities.DeleteEntity(mob);
            }
            var dummy = entities.SpawnEntity(species.DollPrototype, map.GridCoords);
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(dummy).Species.ToString(), Is.EqualTo("Arkana"));
            entities.DeleteEntity(dummy);
        });
        await pair.CleanReturnAsync();
    }
}
