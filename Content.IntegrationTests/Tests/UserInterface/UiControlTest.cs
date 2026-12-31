using System.Linq;
using Content.Client.Chat.UI;
using Content.Client.LateJoin;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.ContentPack;
using Robust.Shared.IoC;
using Robust.Shared.Reflection;
using Content.Client._NF.CryoSleep; // Frontier

namespace Content.IntegrationTests.Tests.UserInterface;

[TestFixture]
public sealed class UiControlTest
{
    // You should not be adding to this.
    private Type[] _ignored = new Type[]
    {
        typeof(EmotesMenu),
        typeof(LateJoinGui),
        typeof(CryosleepWakeupWindow), // Frontier: FIXME - refactor this window into EUI(?) pattern, this thing subscribes to events
    };

    /// <summary>
    /// Tests that all windows can be instantiated successfully.
    /// </summary>
    [Test]
    public async Task TestWindows()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings()
        {
            Connected = true,
        });
        var activator = pair.Client.ResolveDependency<IDynamicTypeFactory>();
        var refManager = pair.Client.ResolveDependency<IReflectionManager>();
        var loader = pair.Client.ResolveDependency<IModLoader>();

        Type[][] groups = [];
        await pair.Client.WaitPost(() =>
        {
            groups = refManager.GetAllChildren(typeof(BaseWindow))
                .Where(type => !type.IsAbstract && !_ignored.Contains(type) && loader.IsContentType(type) &&
                    type.GetConstructor(Type.EmptyTypes) != null)
                .Chunk(16).ToArray();
        });

        // Give the client time to drain the style queue between groups of windows.
        foreach (var group in groups)
        {
            await pair.Client.WaitAssertion(() =>
            {
                foreach (var type in group)
                    activator.CreateInstance(type, oneOff: true, inject: false);
            });
            await pair.RunTicksSync(1);
        }

        await pair.CleanReturnAsync();
    }
}
