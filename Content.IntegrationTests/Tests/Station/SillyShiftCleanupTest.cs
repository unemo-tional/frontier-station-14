using System.Linq;
using Content.Server._UNEON.StationShift;
using Content.Server.GameTicking;
using Content.Shared._UNEON.StationShift;
using Content.Shared.CCVar;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests.Station;

[TestFixture]
public sealed class SillyShiftCleanupTest
{
    [Test]
    public async Task ClosingShiftRetiresOnlySillyMap()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true });
        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var shift = server.System<UneonStationShiftSystem>();
        var maps = server.System<SharedMapSystem>();
        EntityUid oldMap = default;
        EntityUid newMap = default;
        MapId[] otherMaps = [];

        var clientNetwork = pair.Client.ResolveDependency<IClientNetManager>();
        await pair.Client.WaitPost(() => clientNetwork.ClientDisconnect("Testing server-side shift cleanup"));
        await pair.RunTicksSync(3);
        server.CfgMan.SetCVar(CCVars.GameMap, "Frontier");
        await server.WaitPost(() => ticker.StartRound());

        await server.WaitAssertion(() =>
        {
            oldMap = server.EntMan.EntityQuery<UneonSillyEconomyComponent>().Single().Owner;
            Assert.That(shift.EndShift().Id, Is.EqualTo("uneon-station-shift-ended"));
            Assert.That(server.EntMan.EntityExists(oldMap), Is.True);
            otherMaps = maps.GetAllMapIds().Where(id => maps.GetMap(id) != oldMap).ToArray();

            Assert.That(shift.StartShift().Id, Is.EqualTo("uneon-station-shift-started"));
            newMap = server.EntMan.EntityQuery<UneonSillyEconomyComponent>().Single().Owner;
            Assert.That(newMap, Is.Not.EqualTo(oldMap));
        });

        await server.WaitRunTicks(180);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(oldMap), Is.False);
            Assert.That(server.EntMan.EntityExists(newMap), Is.True);
            Assert.That(otherMaps.All(id => maps.MapExists(id)), Is.True);
        });
        await server.WaitPost(() => ticker.RestartRound());
        await pair.CleanReturnAsync();
    }
}
