using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared._WH40K.Activities;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._WH40K.Activities.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class KoronusActivityStatusCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "koronusactivity_status";
    public string Description => Loc.GetString("cmd-koronusactivity_status-desc");
    public string Help => Loc.GetString("cmd-koronusactivity_status-help");

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 0)
        {
            shell.WriteError(Help);
            return;
        }

        var director = _systems.GetEntitySystem<KoronusActivityDirectorSystem>();
        if (!director.TryGetStatus(out var status))
        {
            shell.WriteError(Loc.GetString("wh40k-koronus-no-round"));
            return;
        }

        shell.WriteLine(
            $"Koronus activity director: seed={status.RoundSeed}; day={status.DayIndex}; focus={status.DayFocus}; " +
            $"active={status.ActiveCount}; routes={status.EligibleRouteCount}; journal={status.HistoryCount}; nextSpawn={status.NextSpawnAt:hh\\:mm\\:ss}.");
        foreach (var instance in director.GetActiveInstances())
        {
            var route = instance.RouteFromSystem == null
                ? instance.SystemId
                : $"{instance.RouteFromSystem}->{instance.RouteToSystem}";
            shell.WriteLine(
                $"  #{instance.Id} {instance.TemplateId}; target={route}; state={instance.State}; " +
                $"expires={instance.ExpiresAt:hh\\:mm\\:ss}.");
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletionResult.Empty;
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class KoronusActivityResolveCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "koronusactivity_resolve";
    public string Description => Loc.GetString("cmd-koronusactivity_resolve-desc");
    public string Help => Loc.GetString("cmd-koronusactivity_resolve-help");

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2 || !long.TryParse(args[0], out var instanceId) || instanceId <= 0)
        {
            shell.WriteError(Help);
            return;
        }

        var reason = args[1].ToLowerInvariant() switch
        {
            "complete" => KoronusActivityTerminalReason.Completed,
            "abandon" => KoronusActivityTerminalReason.Abandoned,
            _ => KoronusActivityTerminalReason.RoundEnded,
        };
        if (reason == KoronusActivityTerminalReason.RoundEnded)
        {
            shell.WriteError(Help);
            return;
        }

        var director = _systems.GetEntitySystem<KoronusActivityDirectorSystem>();
        if (!director.TryResolve(instanceId, reason))
        {
            shell.WriteError(Loc.GetString("wh40k-koronus-unavailable"));
            return;
        }

        shell.WriteLine(Loc.GetString("wh40k-koronus-resolved",
            ("id", instanceId.ToString()),
            ("reason", reason.ToString())));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletionResult.Empty;
}
