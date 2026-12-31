using System;
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._WH40K.PersistentInventory.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryStatusCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_status";
    public string Description => Loc.GetString("cmd-persistentinv_status-desc");
    public string Help => Loc.GetString("cmd-persistentinv_status-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!PersistentInventoryCommandHelpers.TryGetTarget(shell, args, out var target))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(target);
            if (player == null)
            {
                shell.WriteError(Loc.GetString("persistentinv-cmd-player-not-found"));
                return;
            }

            if (await _authorization.TryDenyTargetAsync(
                    shell.Player,
                    player.UserId,
                    AdminOperation.GenericTarget,
                    player.Username,
                    shell.WriteError))
            {
                return;
            }

            var header = await _db.GetPersistentInventoryHeaderAsync(player.UserId);
            if (header == null)
            {
                shell.WriteLine(Loc.GetString("persistentinv-cmd-no-snapshot", ("player", player.Username), ("id", player.UserId.ToString())));
                return;
            }

            var latestLostSnapshot = await _db.GetLatestPersistentInventoryLostSnapshotAsync(player.UserId);
            shell.WriteLine($"{player.Username} ({player.UserId}):");
            shell.WriteLine(
                $"  State={header.State}, VerifiedState={header.VerifiedState}, " +
                $"SavePhase={header.SavePhase}, Revision={header.Revision}, OperationId={header.OperationId}");
            shell.WriteLine($"  Current={PersistentInventoryCommandHelpers.Format(header.CurrentVerified?.SnapshotId)}");
            shell.WriteLine($"  LastKnownGood={PersistentInventoryCommandHelpers.Format(header.LastKnownGood?.SnapshotId)}");
            shell.WriteLine($"  LatestLostByDisconnect={PersistentInventoryCommandHelpers.Format(latestLostSnapshot)}");
            shell.WriteLine($"  Staging={PersistentInventoryCommandHelpers.Format(header.Staging?.SnapshotId)}");
            shell.WriteLine($"  ServerEpoch={PersistentInventoryCommandHelpers.Format(header.ServerEpoch)}");
            shell.WriteLine($"  StagingServerEpoch={PersistentInventoryCommandHelpers.Format(header.StagingServerEpoch)}");
            shell.WriteLine($"  WorldCleanupAuthorizedAt={header.WorldCleanupAuthorizedAt?.ToString("O") ?? Loc.GetString("persistentinv-cmd-none")}");
            shell.WriteLine($"  LifeId={PersistentInventoryCommandHelpers.Format(header.LifeId)}");
            shell.WriteLine($"  UpdatedAt={header.UpdatedAt:O}");
        }
        catch (Exception exception)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-read-failed", ("error", exception.GetType().Name)));
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteTarget(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryHistoryCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_history";
    public string Description => Loc.GetString("cmd-persistentinv_history-desc");
    public string Help => Loc.GetString("cmd-persistentinv_history-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            shell.WriteError(Help);
            return;
        }

        var limit = 50;
        if (args.Length == 2 && (!int.TryParse(args[1], out limit) || limit is < 1 or > 100))
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-invalid-history-limit"));
            return;
        }

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(args[0]);
            if (player == null)
            {
                shell.WriteError(Loc.GetString("persistentinv-cmd-player-not-found"));
                return;
            }

            if (await _authorization.TryDenyTargetAsync(
                    shell.Player,
                    player.UserId,
                    AdminOperation.GenericTarget,
                    player.Username,
                    shell.WriteError))
            {
                return;
            }

            var history = await _db.GetPersistentInventoryAuditAsync(player.UserId, limit);
            if (history.Count == 0)
            {
                shell.WriteLine(Loc.GetString("persistentinv-cmd-history-empty", ("player", player.Username), ("id", player.UserId.ToString())));
                return;
            }

            var noneText = Loc.GetString("persistentinv-cmd-none");
            shell.WriteLine(Loc.GetString("persistentinv-cmd-history-header", ("player", player.Username), ("id", player.UserId.ToString())));
            foreach (var entry in history)
            {
                shell.WriteLine(
                    $"  [{entry.Id}] {entry.CreatedAt:O} {entry.Action} " +
                    $"{entry.OldState}->{entry.NewState} rev={entry.Revision} " +
                    $"snapshot={PersistentInventoryCommandHelpers.Format(entry.SnapshotId)} " +
                    $"op={entry.OperationId} actor={entry.Actor} reason={entry.Reason ?? noneText}");
            }
        }
        catch (Exception exception)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-audit-read-failed", ("error", exception.GetType().Name)));
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteTarget(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryQuarantineReasonCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_quarantine_reason";
    public string Description => Loc.GetString("cmd-persistentinv_quarantine_reason-desc");
    public string Help => Loc.GetString("cmd-persistentinv_quarantine_reason-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!PersistentInventoryCommandHelpers.TryGetTarget(shell, args, out var target))
            return;

        try
        {
            var player = await _locator.LookupIdByNameOrIdAsync(target);
            if (player == null)
            {
                shell.WriteError(Loc.GetString("persistentinv-cmd-player-not-found"));
                return;
            }

            if (await _authorization.TryDenyTargetAsync(
                    shell.Player,
                    player.UserId,
                    AdminOperation.GenericTarget,
                    player.Username,
                    shell.WriteError))
            {
                return;
            }

            var header = await _db.GetPersistentInventoryHeaderAsync(player.UserId);
            if (header == null)
            {
                shell.WriteLine(Loc.GetString("persistentinv-cmd-no-snapshot", ("player", player.Username), ("id", player.UserId.ToString())));
                return;
            }

            if (header.State != PersistentInventorySnapshotState.Quarantined)
            {
                shell.WriteLine(Loc.GetString("persistentinv-cmd-not-quarantined",
                    ("player", player.Username),
                    ("id", player.UserId.ToString()),
                    ("state", header.State.ToString())));
                return;
            }

            shell.WriteLine(
                $"{player.Username} ({player.UserId}): quarantine={header.QuarantineReason}, " +
                $"details={header.ReasonDetails ?? Loc.GetString("persistentinv-cmd-none")}.");
        }
        catch (Exception exception)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-quarantine-read-failed", ("error", exception.GetType().Name)));
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteTarget(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryInvalidateCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_invalidate";
    public string Description => Loc.GetString("cmd-persistentinv_invalidate-desc");
    public string Help => Loc.GetString("cmd-persistentinv_invalidate-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        await PersistentInventoryCommandHelpers.ExecuteMutation(
            shell,
            args,
            _locator,
            _systems,
            _authorization,
            (system, userId, actor, actorUserId, reason) =>
                system.AdminInvalidateAsync(userId, actor, actorUserId, reason));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteMutation(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryQuarantineCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_quarantine";
    public string Description => Loc.GetString("cmd-persistentinv_quarantine-desc");
    public string Help => Loc.GetString("cmd-persistentinv_quarantine-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        await PersistentInventoryCommandHelpers.ExecuteMutation(
            shell,
            args,
            _locator,
            _systems,
            _authorization,
            (system, userId, actor, actorUserId, reason) =>
                system.AdminQuarantineAsync(userId, actor, actorUserId, reason));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteMutation(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryRollbackCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_rollback";
    public string Description => Loc.GetString("cmd-persistentinv_rollback-desc");
    public string Help => Loc.GetString("cmd-persistentinv_rollback-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        await PersistentInventoryCommandHelpers.ExecuteRollback(shell, args, _locator, _systems, _authorization);
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteRollback(args);
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class PersistentInventoryRecoverLostCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "persistentinv_recover_lost";
    public string Description => Loc.GetString("cmd-persistentinv_recover_lost-desc");
    public string Help => Loc.GetString("cmd-persistentinv_recover_lost-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        await PersistentInventoryCommandHelpers.ExecuteMutation(
            shell,
            args,
            _locator,
            _systems,
            _authorization,
            (system, userId, actor, actorUserId, reason) =>
                system.AdminRecoverLostAsync(userId, actor, actorUserId, reason));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return PersistentInventoryCommandHelpers.CompleteMutation(args);
    }
}

internal static class PersistentInventoryCommandHelpers
{
    internal static string DefaultReason => Loc.GetString("persistentinv-cmd-default-reason");

    public static bool TryGetTarget(IConsoleShell shell, string[] args, out string target)
    {
        target = string.Empty;
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-expected-target"));
            return false;
        }

        target = args[0];
        return true;
    }

    public static CompletionResult CompleteTarget(string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(
                CompletionHelper.SessionNames(),
                Loc.GetString("persistentinv-cmd-hint-target"))
            : CompletionResult.Empty;
    }

    public static CompletionResult CompleteMutation(string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                CompletionHelper.SessionNames(),
                Loc.GetString("persistentinv-cmd-hint-target"));
        }

        return CompletionResult.FromHint(Loc.GetString("persistentinv-cmd-hint-reason"));
    }

    public static CompletionResult CompleteRollback(string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                CompletionHelper.SessionNames(),
                Loc.GetString("persistentinv-cmd-hint-target"));
        }

        return args.Length == 2
            ? CompletionResult.FromHint(Loc.GetString("persistentinv-cmd-hint-snapshot"))
            : CompletionResult.FromHint(Loc.GetString("persistentinv-cmd-hint-reason"));
    }

    public static async Task ExecuteRollback(
        IConsoleShell shell,
        string[] args,
        IPlayerLocator locator,
        IEntitySystemManager systems,
        IAdminAuthorizationManager authorization)
    {
        if (!TryParseRollbackArguments(
                args,
                out var target,
                out var snapshotId,
                out var reason,
                out var error))
        {
            shell.WriteError(error);
            return;
        }

        try
        {
            var player = await locator.LookupIdByNameOrIdAsync(target);
            if (player == null)
            {
                shell.WriteError(Loc.GetString("persistentinv-cmd-player-not-found"));
                return;
            }

            if (await authorization.TryDenyTargetAsync(
                    shell.Player,
                    player.UserId,
                    AdminOperation.GenericTarget,
                    player.Username,
                    shell.WriteError))
            {
                return;
            }

            var actor = shell.Player?.Name ?? "server-console";
            var actorUserId = shell.Player?.UserId.UserId;
            var result = await systems
                .GetEntitySystem<PersistentInventoryLifecycleSystem>()
                .AdminRollbackAsync(
                    player.UserId,
                    snapshotId,
                    actor,
                    actorUserId,
                    reason);
            if (result.Success)
                shell.WriteLine(result.Message);
            else
                shell.WriteError(result.Message);
        }
        catch (Exception exception)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-rollback-failed", ("error", exception.GetType().Name)));
        }
    }

    public static async Task ExecuteMutation(
        IConsoleShell shell,
        string[] args,
        IPlayerLocator locator,
        IEntitySystemManager systems,
        IAdminAuthorizationManager authorization,
        Func<
            PersistentInventoryLifecycleSystem,
            Robust.Shared.Network.NetUserId,
            string,
            Guid?,
            string,
            Task<PersistentInventoryAdminMutationResult>> mutation)
    {
        if (!TryParseMutationArguments(args, out var target, out var reason, out var error))
        {
            shell.WriteError(error);
            return;
        }

        try
        {
            var player = await locator.LookupIdByNameOrIdAsync(target);
            if (player == null)
            {
                shell.WriteError(Loc.GetString("persistentinv-cmd-player-not-found"));
                return;
            }

            if (await authorization.TryDenyTargetAsync(
                    shell.Player,
                    player.UserId,
                    AdminOperation.GenericTarget,
                    player.Username,
                    shell.WriteError))
            {
                return;
            }

            var actor = shell.Player?.Name ?? "server-console";
            var actorUserId = shell.Player?.UserId.UserId;
            var result = await mutation(
                systems.GetEntitySystem<PersistentInventoryLifecycleSystem>(),
                player.UserId,
                actor,
                actorUserId,
                reason);
            if (result.Success)
                shell.WriteLine(result.Message);
            else
                shell.WriteError(result.Message);
        }
        catch (Exception exception)
        {
            shell.WriteError(Loc.GetString("persistentinv-cmd-operation-failed", ("error", exception.GetType().Name)));
        }
    }

    internal static bool TryParseMutationArguments(
        IReadOnlyList<string> args,
        out string target,
        out string reason,
        out string error)
    {
        target = string.Empty;
        reason = DefaultReason;
        error = string.Empty;
        if (args.Count < 1 || string.IsNullOrWhiteSpace(args[0]))
        {
            error = Loc.GetString("persistentinv-cmd-expected-player");
            return false;
        }

        target = args[0];
        if (args.Count == 1)
            return true;

        reason = string.Join(' ', args.Skip(1)).Trim();
        if (reason.Length == 0)
        {
            reason = DefaultReason;
            return true;
        }

        if (reason.Length > 512)
        {
            error = Loc.GetString("persistentinv-cmd-reason-too-long");
            return false;
        }

        return true;
    }

    internal static bool TryParseRollbackArguments(
        IReadOnlyList<string> args,
        out string target,
        out PersistentInventorySnapshotId snapshotId,
        out string reason,
        out string error)
    {
        target = string.Empty;
        snapshotId = default;
        reason = DefaultReason;
        error = string.Empty;
        if (args.Count < 2 || string.IsNullOrWhiteSpace(args[0]))
        {
            error = Loc.GetString("persistentinv-cmd-expected-rollback-args");
            return false;
        }

        target = args[0];
        if (!Guid.TryParse(args[1], out var parsedSnapshotId) || parsedSnapshotId == Guid.Empty)
        {
            error = Loc.GetString("persistentinv-cmd-invalid-snapshot-id");
            return false;
        }

        snapshotId = new PersistentInventorySnapshotId(parsedSnapshotId);
        if (args.Count == 2)
            return true;

        reason = string.Join(' ', args.Skip(2)).Trim();
        if (reason.Length == 0)
        {
            reason = DefaultReason;
            return true;
        }

        if (reason.Length > 512)
        {
            error = Loc.GetString("persistentinv-cmd-reason-too-long");
            return false;
        }

        return true;
    }

    public static string Format<T>(T? value) where T : struct
    {
        return value?.ToString() ?? Loc.GetString("persistentinv-cmd-none");
    }
}
