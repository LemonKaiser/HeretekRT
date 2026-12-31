using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Server;
using Robust.Shared.Console;

namespace Content.Server._WH40K.PersistentInventory.Commands;

[AdminCommand(AdminFlags.Host)]
public sealed partial class PersistentInventoryShutdownCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IBaseServer _server = default!;

    public string Command => "persistentinv_shutdown";
    public string Description => Loc.GetString("cmd-persistentinv_shutdown-desc");
    public string Help => Loc.GetString("cmd-persistentinv_shutdown-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!TryParseReason(argStr, out var reason, out var error))
        {
            shell.WriteError(error);
            return;
        }

        var result = await _entities.System<PersistentInventoryShutdownSystem>()
            .PrepareAsync($"host-command:{reason}");
        shell.WriteLine(
            $"Shutdown barrier: eligible={result.Eligible}, saved={result.Saved}, " +
            $"failed={result.Failed}, timeout={result.TimedOut}, " +
            $"remainingBound={result.RemainingBound}, epochClean={result.EpochMarkedClean}.");
        _server.Shutdown(reason);
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return CompletionResult.FromHint(Loc.GetString("persistentinv-cmd-hint-reason"));
    }

    internal static bool TryParseReason(string argumentText, out string reason, out string error)
    {
        reason = argumentText.Trim();
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
            reason = PersistentInventoryCommandHelpers.DefaultReason;
        else if (reason.Length > 512)
        {
            error = Loc.GetString("persistentinv-cmd-reason-too-long");
            return false;
        }

        return true;
    }
}
