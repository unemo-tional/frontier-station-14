using System.Linq;
using Content.Server._UNEON.StationShift;
using Content.Server.Cargo.Systems;
using Content.Server.Maps;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Server.VendingMachines;
using Content.Shared._NF.Bank.Components;
using Content.Shared._UNEON.StationShift;
using Content.Shared.Cargo.Components;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.Preferences;
using Content.Shared.VendingMachines;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Station;

[TestFixture]
public sealed class SillyEconomyTest
{
    [Test]
    public async Task StationIncomeUsesOnlySharedBudget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var stations = server.System<StationSystem>();
        var cargo = server.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var config = prototypes.Index<GameMapPrototype>("UneonStationShiftSilly").Stations["Silly"];
            var station = stations.InitializeNewStation(config, [map.Grid.Owner], "Silly economy test");
            var bank = entities.GetComponent<StationBankAccountComponent>(station);
            Assert.That(bank.Accounts.Keys.Select(x => x.Id), Is.EquivalentTo(new[] { "Cargo" }));
            var initial = cargo.GetBalanceFromAccount((station, bank), "Cargo");
            Assert.That(initial, Is.EqualTo(7000));
            cargo.UpdateBankAccount((station, bank), 100, "Engineering");
            Assert.That(cargo.GetBalanceFromAccount((station, bank), "Cargo"), Is.EqualTo(initial + 100));
            cargo.UpdateBankAccount((station, bank), -40, "Cargo");
            Assert.That(cargo.GetBalanceFromAccount((station, bank), "Cargo"), Is.EqualTo(initial + 60));

            var standardPlayer = server.System<StationSpawningSystem>().SpawnPlayerMob(
                map.GridCoords, "Captain", new HumanoidCharacterProfile(), null);
            Assert.That(entities.HasComponent<BankAccountComponent>(standardPlayer), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DepositedCreditsGoToStationOnly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var cargo = server.System<CargoSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        EntityUid station = default;
        EntityUid console = default;
        EntityUid crew = default;
        EntityUid cash = default;

        await server.WaitAssertion(() =>
        {
            var config = prototypes.Index<GameMapPrototype>("UneonStationShiftSilly").Stations["Silly"];
            station = server.System<StationSystem>().InitializeNewStation(config, [map.Grid.Owner], "Silly deposit test");
            crew = server.System<StationSpawningSystem>().SpawnPlayerMob(map.GridCoords, "Captain", new HumanoidCharacterProfile(), station);
            console = entities.SpawnEntity("UneonSillyBudgetConsole", map.GridCoords);
            entities.GetComponent<ApcPowerReceiverComponent>(console).NeedsPower = false;
            cash = entities.SpawnEntity("SpaceCash100", map.GridCoords);
        });

        await server.WaitRunTicks(5);
        await server.WaitAssertion(() =>
        {
            var before = cargo.GetBalanceFromAccount(station, "Cargo");
            var deposit = new InteractUsingEvent(crew, cash, console, map.GridCoords);
            entities.EventBus.RaiseLocalEvent(console, deposit);
            Assert.That(deposit.Handled, Is.True);
            Assert.That(cargo.GetBalanceFromAccount(station, "Cargo"), Is.EqualTo(before + 100));
            Assert.That(entities.GetComponent<StackComponent>(cash).Count, Is.Zero);
            Assert.That(entities.HasComponent<BankAccountComponent>(crew), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FreeVendorDispensesWithoutBank()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var vending = server.System<VendingMachineSystem>();
        var pricing = server.System<PricingSystem>();
        EntityUid vendor = default;
        EntityUid user = default;

        await server.WaitAssertion(() =>
        {
            entities.AddComponent<UneonSillyEconomyComponent>(map.MapUid);
            vendor = entities.SpawnEntity("VendingMachineSnack", map.GridCoords);
            entities.GetComponent<ApcPowerReceiverComponent>(vendor).NeedsPower = false;
            user = entities.SpawnEntity("MobHuman", map.GridCoords);
            Assert.That(entities.HasComponent<BankAccountComponent>(user), Is.False);
        });

        await server.WaitRunTicks(5);
        await server.WaitAssertion(() =>
        {
            var component = entities.GetComponent<VendingMachineComponent>(vendor);
            var entry = component.Inventory.Values.First(x => x.Amount > 0);
            vending.AuthorizedVend(vendor, user, InventoryType.Regular, entry.ID, component);
            Assert.That(component.Ejecting, Is.True);
        });

        await server.WaitRunTicks(90);
        await server.WaitAssertion(() =>
        {
            var supplies = entities.EntityQuery<UneonFreeSupplyComponent, TransformComponent>(true).ToList();
            Assert.That(supplies, Is.Not.Empty);
            // Also exercise the price guard directly, including cargo appraisal of nested supplies.
            var item = entities.SpawnEntity("SheetSteel1", map.GridCoords);
            Assert.That(pricing.GetPrice(item), Is.GreaterThan(0));
            entities.AddComponent<UneonFreeSupplyComponent>(item);
            Assert.That(pricing.GetPrice(item), Is.Zero);
        });

        await pair.CleanReturnAsync();
    }
}
