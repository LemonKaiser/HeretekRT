using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Asynchronous;
using Robust.Shared.Console;
using Robust.Shared.Network;

namespace Content.Server._WH40K.ShuttleStorage;

[AdminCommand(AdminFlags.Server)]
public sealed partial class ShuttleStorageCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ITaskManager _tasks = default!;
    public string Command => "shuttlestorage";
    public string Description => Loc.GetString("cmd-shuttlestorage-desc");
    public string Help => Loc.GetString("cmd-shuttlestorage-help");

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 2 || !Guid.TryParse(args[1], out var account))
        { shell.WriteError(Help); return; }
        EntityUid? console = null;
        if (args[0] == "return")
        {
            if (args.Length < 4 || !EntityUid.TryParse(args[2], out var uid))
            { shell.WriteError(Help); return; }
            console = uid;
        }
        if (args[0] != "inspect" && (args[0] is not ("return" or "recover" or "restore" or "discard") || args.Length < 3))
        { shell.WriteError(Help); return; }
        _ = RunAsync(shell, args[0], account, console, string.Join(" ", args.Skip(console == null ? 2 : 3)));
    }

    private async Task RunAsync(IConsoleShell shell, string mode, Guid account, EntityUid? console, string reason)
    {
        try
        {
            var system = _entities.System<ShuttleStorageSystem>();
            if (mode == "inspect")
            {
                var row = await system.InspectAccountAsync(account);
                var text = row == null
                    ? Loc.GetString("wh40k-shuttle-storage-cmd-none")
                    : Loc.GetString("wh40k-shuttle-storage-cmd-inspect",
                        ("owner", row.Owner.ToString()),
                        ("state", row.State.ToString()),
                        ("revision", row.Revision),
                        ("operation", row.Operation.ToString()),
                        ("authorized", row.Authorized),
                        ("ship", row.Ship),
                        ("width", row.Width),
                        ("height", row.Height),
                        ("bytes", row.Bytes));
                _tasks.RunOnMainThread(() => shell.WriteLine(text));
            }
            else
            {
                var result = await system.ResolveAsync(new NetUserId(account), mode, reason,
                    shell.Player?.UserId.ToString() ?? "server console", console);
                _tasks.RunOnMainThread(() => shell.WriteLine(result.ToString()));
            }
        }
        catch (Exception error) { _tasks.RunOnMainThread(() => shell.WriteError(error.Message)); }
    }
}
