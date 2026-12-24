using Content.Client.Gameplay;
using Content.Client.Mapping;
using Content.Server.Administration.Managers;
using Content.Server.Sandbox;
using Robust.Client.State;
using Robust.Shared.GameObjects;
using Robust.Shared.Placement;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MappingEditorTest
{
    [Test]
    public async Task StopHardCodingWidgetsJesusChristTest()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true
        });
        var client = pair.Client;
        var state = client.ResolveDependency<IStateManager>();

        await client.WaitPost(() =>
        {
            Assert.DoesNotThrow(() =>
            {
                state.RequestStateChange<MappingState>();
            });
        });

        // arbitrary short time
        await client.WaitRunTicks(30);

        await client.WaitPost(() =>
        {
            Assert.DoesNotThrow(() =>
            {
                state.RequestStateChange<GameplayState>();
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlacementPermissionsFollowSandboxState()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var entities = server.ResolveDependency<IEntityManager>();
        var session = pair.Player!;

        await server.WaitPost(() =>
        {
            var sandbox = entities.System<SandboxSystem>();
            var admins = server.ResolveDependency<IAdminManager>();
            var wasEnabled = sandbox.IsSandboxEnabled;
            Assert.That(admins.IsAdmin(session), Is.True);

            try
            {
                sandbox.IsSandboxEnabled = false;
                AssertPlacementCancelled(false);
                admins.DeAdmin(session);
                AssertPlacementCancelled(true);
                sandbox.IsSandboxEnabled = true;
                AssertPlacementCancelled(false);
            }
            finally
            {
                sandbox.IsSandboxEnabled = wasEnabled;
                if (!admins.IsAdmin(session))
                    admins.ReAdmin(session);
            }

            void AssertPlacementCancelled(bool cancelled)
            {
                foreach (var type in Enum.GetValues<PlacementRequestType>())
                {
                    var attempt = new PlacementRequestAttemptEvent(session, type);
                    entities.EventBus.RaiseEvent(EventSource.Local, ref attempt);
                    Assert.That(attempt.Cancelled, Is.EqualTo(cancelled), $"Placement request {type}");
                }
            }
        });

        await pair.CleanReturnAsync();
    }
}
