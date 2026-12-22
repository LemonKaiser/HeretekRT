using System.Linq;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests.Commands;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kQuestStatusCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;
    [Dependency] private ILogManager _logs = default!;

    public string Command => "wh40kquest_status";
    public string Description => "Shows persisted quest attempts and active runtime state for a player.";
    public string Help => "Usage: wh40kquest_status <playerNameOrUserId> [questId]";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(args[0]);
            if (player == null)
            {
                shell.WriteError("Unable to find a player with that name or user ID.");
                return;
            }

            if (await _authorization.TryDenyTargetAsync(shell.Player, player.UserId,
                    AdminOperation.GenericTarget, player.Username, shell.WriteError))
                return;

            var filter = args.Length == 2 ? args[1] : null;
            var snapshot = await _systems.GetEntitySystem<Wh40kQuestSystem>().GetAdminStatusAsync(player.UserId, filter);
            shell.WriteLine($"Quest status for {player.Username} ({player.UserId}):");
            shell.WriteLine($"  Revision={snapshot.Revision} Online={snapshot.Online} Scenes={snapshot.ActiveScenes} Loans={snapshot.ActiveLoans} Attempts={snapshot.Attempts.Count}");
            foreach (var attempt in snapshot.Attempts)
            {
                var progress = attempt.Progress.Count == 0
                    ? "<none>"
                    : string.Join(", ", attempt.Progress.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
                var outcome = attempt.Outcome ?? "<none>";
                var pacified = attempt.PacifiedStage ?? "<none>";
                var deadline = attempt.Deadline?.ToString("O") ?? "<none>";
                var disconnect = attempt.DisconnectDeadline?.ToString("O") ?? "<none>";
                var closed = attempt.ClosedAt?.ToString("O") ?? "<none>";
                var retry = attempt.RetryAt?.ToString("O") ?? "<none>";
                shell.WriteLine($"  - {attempt.QuestId} v{attempt.Version} [{attempt.Status}] id={attempt.Id:N} stage={attempt.StageId} outcome={outcome} pacified={pacified}");
                shell.WriteLine($"    progress: {progress} | pendingAwards={attempt.PendingAwards.Count}");
                shell.WriteLine($"    deadline={deadline} disconnect={disconnect} closed={closed} retry={retry}");
            }
        }
        catch (Exception error)
        {
            _logs.GetSawmill("wh40k.quests").Error($"wh40kquest_status failed: {error}");
            shell.WriteError(error.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => Wh40kQuestCommandHelpers.CompletePlayerAndQuest(_prototypes, args, includeAll: false);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kQuestGrantCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;
    [Dependency] private ILogManager _logs = default!;

    public string Command => "wh40kquest_grant";
    public string Description => "Grants a quest attempt to a player with an audit reason.";
    public string Help => "Usage: wh40kquest_grant <playerNameOrUserId> <questId> <reason>";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!Wh40kQuestCommandHelpers.TryParseMutationArgs(shell, args, Help, out var playerId, out var questId, out var reason))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(playerId);
            if (player == null)
            {
                shell.WriteError("Unable to find a player with that name or user ID.");
                return;
            }

            if (await _authorization.TryDenyTargetAsync(shell.Player, player.UserId,
                    AdminOperation.GenericTarget, player.Username, shell.WriteError))
                return;

            var result = await _systems.GetEntitySystem<Wh40kQuestSystem>()
                .AdminGrantQuestAsync(player.UserId, questId, shell.Player, reason);
            Wh40kQuestCommandHelpers.WriteResult(shell, result);
        }
        catch (Exception error)
        {
            _logs.GetSawmill("wh40k.quests").Error($"wh40kquest_grant failed: {error}");
            shell.WriteError(error.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => Wh40kQuestCommandHelpers.CompletePlayerAndQuest(_prototypes, args, includeAll: false);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kQuestCompleteCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;
    [Dependency] private ILogManager _logs = default!;

    public string Command => "wh40kquest_complete";
    public string Description => "Completes an open quest attempt for a player and enqueues its rewards.";
    public string Help => "Usage: wh40kquest_complete <playerNameOrUserId> <questId> <reason>";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!Wh40kQuestCommandHelpers.TryParseMutationArgs(shell, args, Help, out var playerId, out var questId, out var reason))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(playerId);
            if (player == null)
            {
                shell.WriteError("Unable to find a player with that name or user ID.");
                return;
            }

            if (await _authorization.TryDenyTargetAsync(shell.Player, player.UserId,
                    AdminOperation.GenericTarget, player.Username, shell.WriteError))
                return;

            var result = await _systems.GetEntitySystem<Wh40kQuestSystem>()
                .AdminCompleteQuestAsync(player.UserId, questId, shell.Player, reason);
            Wh40kQuestCommandHelpers.WriteResult(shell, result);
        }
        catch (Exception error)
        {
            _logs.GetSawmill("wh40k.quests").Error($"wh40kquest_complete failed: {error}");
            shell.WriteError(error.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => Wh40kQuestCommandHelpers.CompletePlayerAndQuest(_prototypes, args, includeAll: false);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kQuestResetCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;
    [Dependency] private ILogManager _logs = default!;

    public string Command => "wh40kquest_reset";
    public string Description => "Resets one quest or all quests for a player and cleans up active scenes/loans.";
    public string Help => "Usage: wh40kquest_reset <playerNameOrUserId> <questId|all> <reason>";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!Wh40kQuestCommandHelpers.TryParseMutationArgs(shell, args, Help, out var playerId, out var questId, out var reason))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(playerId);
            if (player == null)
            {
                shell.WriteError("Unable to find a player with that name or user ID.");
                return;
            }

            if (await _authorization.TryDenyTargetAsync(shell.Player, player.UserId,
                    AdminOperation.GenericTarget, player.Username, shell.WriteError))
                return;

            var targetQuest = string.Equals(questId, "all", StringComparison.OrdinalIgnoreCase) ? null : questId;
            var result = await _systems.GetEntitySystem<Wh40kQuestSystem>()
                .AdminResetQuestsAsync(player.UserId, targetQuest, shell.Player, reason);
            Wh40kQuestCommandHelpers.WriteResult(shell, result);
        }
        catch (Exception error)
        {
            _logs.GetSawmill("wh40k.quests").Error($"wh40kquest_reset failed: {error}");
            shell.WriteError(error.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => Wh40kQuestCommandHelpers.CompletePlayerAndQuest(_prototypes, args, includeAll: true);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kQuestRestartCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;
    [Dependency] private ILogManager _logs = default!;

    public string Command => "wh40kquest_restart";
    public string Description => "Atomically replaces current-period attempts for a quest with a fresh active attempt.";
    public string Help => "Usage: wh40kquest_restart <playerNameOrUserId> <questId> <reason>";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!Wh40kQuestCommandHelpers.TryParseMutationArgs(shell, args, Help, out var playerId, out var questId, out var reason))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(playerId);
            if (player == null)
            {
                shell.WriteError("Unable to find a player with that name or user ID.");
                return;
            }

            if (await _authorization.TryDenyTargetAsync(shell.Player, player.UserId,
                    AdminOperation.GenericTarget, player.Username, shell.WriteError))
                return;

            var result = await _systems.GetEntitySystem<Wh40kQuestSystem>()
                .AdminRestartQuestAsync(player.UserId, questId, shell.Player, reason);
            Wh40kQuestCommandHelpers.WriteResult(shell, result);
        }
        catch (Exception error)
        {
            _logs.GetSawmill("wh40k.quests").Error($"wh40kquest_restart failed: {error}");
            shell.WriteError(error.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => Wh40kQuestCommandHelpers.CompletePlayerAndQuest(_prototypes, args, includeAll: false);
}

internal static class Wh40kQuestCommandHelpers
{
    public static bool TryParseMutationArgs(
        IConsoleShell shell,
        string[] args,
        string help,
        out string playerId,
        out string questId,
        out string reason)
    {
        playerId = string.Empty;
        questId = string.Empty;
        reason = string.Empty;

        if (args.Length < 3)
        {
            shell.WriteError(help);
            return false;
        }

        playerId = args[0];
        questId = args[1];
        reason = string.Join(' ', args.Skip(2)).Trim();
        if (string.IsNullOrWhiteSpace(questId) || string.IsNullOrWhiteSpace(reason))
        {
            shell.WriteError(help);
            return false;
        }

        return true;
    }

    public static void WriteResult(IConsoleShell shell, Wh40kQuestAdminResult result)
    {
        if (result.Success)
            shell.WriteLine(result.Message);
        else
            shell.WriteError(result.Message);
    }

    public static CompletionResult CompletePlayerAndQuest(IPrototypeManager prototypes, string[] args, bool includeAll)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), "<playerNameOrUserId>");

        if (args.Length == 2)
        {
            var options = prototypes.EnumeratePrototypes<Wh40kQuestPrototype>()
                .Select(proto => proto.ID)
                .OrderBy(id => id, StringComparer.Ordinal);
            if (includeAll)
                options = options.Prepend("all").OrderBy(id => id, StringComparer.Ordinal);
            return CompletionResult.FromHintOptions(options, includeAll ? "<questId|all>" : "<questId>");
        }

        return CompletionResult.Empty;
    }
}
