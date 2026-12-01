using System.Numerics;
using Content.Server.Shuttles.Systems;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.PDA;
using Content.Shared.Power.Components;
using Content.Shared.UserInterface;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._UNEON;

[TestFixture]
public sealed class ShuttleOwnerLockTest
{
    [Test]
    public async Task ShuttleDeedUnlocksEveryConsoleAndCanRelockThroughPda()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var entities = pair.Server.ResolveDependency<IEntityManager>();

        await pair.Server.WaitAssertion(() =>
        {
            var coordinates = map.GridCoords.Offset(new Vector2(0.5f, 0.5f));
            var grid = coordinates.EntityId;
            var helm = entities.SpawnEntity("ComputerShuttle", coordinates);
            var secondHelm = entities.SpawnEntity("ComputerShuttle", coordinates);
            entities.RemoveComponent<ActivatableUIRequiresPowerComponent>(helm);
            entities.RemoveComponent<ActivatableUIRequiresPowerComponent>(secondHelm);
            var user = entities.SpawnEntity("MobHuman", coordinates);
            var otherCard = entities.SpawnEntity("PassengerIDCard", coordinates);
            var pda = entities.SpawnEntity("PassengerPDA", coordinates);
            var slots = entities.System<ItemSlotsSystem>();
            Assert.That(slots.TryEject(pda, PdaComponent.PdaIdSlotId, null, out var ejectedCard), Is.True);
            var deedCard = ejectedCard!.Value;

#pragma warning disable RA0002 // Assign the shipyard deeds directly to set up the purchase.
            entities.AddComponent<ShuttleDeedComponent>(grid).ShuttleUid = grid;
            entities.AddComponent<ShuttleDeedComponent>(deedCard).ShuttleUid = grid;
#pragma warning restore RA0002

            entities.System<ShuttleConsoleSystem>().LockPurchasedShuttle(grid);
            Assert.That(IsLocked(helm), Is.True);

            Swipe(helm, otherCard);
            Assert.That(IsLocked(helm), Is.True);
            Assert.That(IsLocked(secondHelm), Is.True);

            Swipe(helm, deedCard);
            Assert.That(IsLocked(helm), Is.False);
            Assert.That(IsLocked(secondHelm), Is.False);

            Assert.That(slots.TryInsert(pda, PdaComponent.PdaIdSlotId, deedCard, null), Is.True);
            Swipe(secondHelm, pda);
            Assert.That(IsLocked(helm), Is.True);
            Assert.That(IsLocked(secondHelm), Is.True);

            bool IsLocked(EntityUid console)
            {
                var attempt = new ActivatableUIOpenAttemptEvent(user, silent: true);
                entities.EventBus.RaiseLocalEvent(console, attempt);
                return attempt.Cancelled;
            }

            void Swipe(EntityUid console, EntityUid item)
            {
                var attempt = new AfterInteractUsingEvent(user, item, console, coordinates, canReach: true);
                entities.EventBus.RaiseLocalEvent(console, attempt);
                Assert.That(attempt.Handled, Is.True);
            }
        });

        await pair.CleanReturnAsync();
    }
}
