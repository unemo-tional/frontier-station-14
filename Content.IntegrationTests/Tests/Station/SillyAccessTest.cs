using System.Linq;
using Content.Server._NF.CryoSleep;
using Content.Server._UNEON.StationShift;
using Content.Server.Maps;
using Content.Server.Station.Systems;
using Content.Shared.Access.Systems;
using Content.Shared._NF.Bank.Components;
using Content.Shared._NF.Roles.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.PDA;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Station;

[TestFixture]
public sealed class SillyAccessTest
{
    [Test]
    public async Task CaptainSlotOnlyReopensAfterCryoOnSilly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var stations = server.System<StationSystem>();
        var jobs = server.System<StationJobsSystem>();

        await server.WaitAssertion(() =>
        {
            var config = prototypes.Index<GameMapPrototype>("UneonStationShiftSilly").Stations["Silly"];
            var station = stations.InitializeNewStation(config, [map.Grid.Owner], "Silly slots test");
            var captain = new NetUserId(Guid.NewGuid());
            var replacement = new NetUserId(Guid.NewGuid());
            Assert.That(jobs.TryAssignJob(station, "Captain", captain), Is.True);
            Assert.That(jobs.TryAssignJob(station, "Captain", replacement), Is.False);

            var body = entities.SpawnEntity(null, map.GridCoords);
            var tracking = entities.AddComponent<JobTrackingComponent>(body);
            // Set up the same tracked body as GameTicker does after a successful spawn.
#pragma warning disable RA0002
            tracking.Job = "Captain";
            tracking.SpawnStation = station;
            tracking.Active = true;
#pragma warning restore RA0002

            entities.EventBus.RaiseLocalEvent(body, new MindRemovedMessage(default, default));
            entities.EventBus.RaiseLocalEvent(body, new CryosleepBeforeMindRemovedEvent(map.MapUid, captain));
            Assert.That(jobs.TryAssignJob(station, "Captain", replacement), Is.False);

            var pod = entities.SpawnEntity(null, map.GridCoords);
            entities.EventBus.RaiseLocalEvent(body, new CryosleepBeforeMindRemovedEvent(pod, captain));
            entities.EventBus.RaiseLocalEvent(body, new CryosleepBeforeMindRemovedEvent(pod, captain));
            Assert.That(jobs.TryAssignJob(station, "Captain", replacement), Is.True);
            Assert.That(jobs.TryAssignJob(station, "Captain", captain), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("Captain")]
    [TestCase("ChiefEngineer")]
    [TestCase("MedicalDoctor")]
    public async Task SpawnedCrewReceivesStationAccess(string jobId)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var spawning = server.System<StationSpawningSystem>();
        var stations = server.System<StationSystem>();
        var inventory = server.System<InventorySystem>();
        var access = server.System<SharedAccessSystem>();

        await server.WaitAssertion(() =>
        {
            var config = prototypes.Index<GameMapPrototype>("UneonStationShiftSilly").Stations["Silly"];
            var station = stations.InitializeNewStation(config, [map.Grid.Owner], "Silly access test");
            var extras = entities.GetComponent<UneonStationShiftAccessComponent>(station).JobAccess[jobId];
            var job = prototypes.Index<JobPrototype>(jobId);
            var mob = spawning.SpawnPlayerMob(map.GridCoords, jobId, new HumanoidCharacterProfile(), station);
            Assert.That(entities.HasComponent<BankAccountComponent>(mob), Is.False);
            Assert.That(inventory.TryGetSlotEntity(mob, "id", out var id), Is.True);
            var card = entities.GetComponent<PdaComponent>(id!.Value).ContainedId!.Value;
            var sillyAccess = access.TryGetTags(card)!.ToHashSet();
            Assert.That(sillyAccess, Is.SupersetOf(extras));

            // Reissuing the same job outside Silly must not keep station-specific permissions.
            spawning.SetPdaAndIdCardData(mob, "Access test", job, null);
            var normalAccess = access.TryGetTags(card)!.ToHashSet();
            var expected = job.Access.Concat(job.AccessGroups.SelectMany(group => prototypes.Index(group).Tags)).ToHashSet();
            Assert.That(normalAccess, Is.EquivalentTo(expected));
        });

        await pair.CleanReturnAsync();
    }
}
