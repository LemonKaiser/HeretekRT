using System;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared._WH40K.DeathTransition;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._WH40K.DeathTransition.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class GhostPermissionGrantCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _playerLocator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "ghostpermgrant";
    public string Description => Loc.GetString("cmd-ghostpermgrant-desc");
    public string Help => Loc.GetString("cmd-ghostpermgrant-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!TryParseGrantArguments(shell, args, out var playerIdentifier, out var uses, out var duration))
            return;

        var player = await _playerLocator.LookupIdByNameOrIdAsync(playerIdentifier);
        if (player == null)
        {
            shell.WriteError(Loc.GetString("wh40k-ghostperm-player-not-found"));
            return;
        }

        if (await _authorization.TryDenyTargetAsync(
                shell.Player,
                player.UserId,
                AdminOperation.GhostPermission,
                player.Username,
                shell.WriteError))
        {
            return;
        }

        DateTime? expiresAt = duration == null ? null : DateTime.UtcNow + duration.Value;
        var permission = new GhostPermissionData(uses, expiresAt);
        await _systems.GetEntitySystem<GhostPermissionSystem>().SetPermissionAsync(player.UserId, permission);
        var durationText = expiresAt == null
            ? Loc.GetString("wh40k-ghostperm-permanent")
            : Loc.GetString("wh40k-ghostperm-until", ("time", expiresAt.Value.ToString("O")));
        shell.WriteLine(Loc.GetString("wh40k-ghostperm-granted",
            ("player", player.Username),
            ("uses", uses),
            ("duration", durationText)));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("wh40k-ghostperm-hint-player"))
            : CompletionResult.Empty;
    }

    internal static bool TryParseGrantArguments(
        IConsoleShell shell,
        string[] args,
        out string playerIdentifier,
        out int uses,
        out TimeSpan? duration)
    {
        playerIdentifier = string.Empty;
        uses = 0;
        duration = null;

        if (args.Length is < 2 or > 3)
        {
            shell.WriteError(Loc.GetString("wh40k-ghostperm-bad-args"));
            return false;
        }

        if (!int.TryParse(args[1], out uses) || uses <= 0)
        {
            shell.WriteError(Loc.GetString("wh40k-ghostperm-bad-uses"));
            return false;
        }

        if (args.Length == 3
            && !args[2].Equals("permanent", StringComparison.OrdinalIgnoreCase))
        {
            if (!TimeSpan.TryParse(args[2], out var parsedDuration) || parsedDuration <= TimeSpan.Zero)
            {
                shell.WriteError(Loc.GetString("wh40k-ghostperm-bad-duration"));
                return false;
            }

            duration = parsedDuration;
        }

        playerIdentifier = args[0];
        return true;
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class GhostPermissionRevokeCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _playerLocator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "ghostpermrevoke";
    public string Description => Loc.GetString("cmd-ghostpermrevoke-desc");
    public string Help => Loc.GetString("cmd-ghostpermrevoke-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        var player = await _playerLocator.LookupIdByNameOrIdAsync(args[0]);
        if (player == null)
        {
            shell.WriteError(Loc.GetString("wh40k-ghostperm-player-not-found"));
            return;
        }

        if (await _authorization.TryDenyTargetAsync(
                shell.Player,
                player.UserId,
                AdminOperation.GhostPermission,
                player.Username,
                shell.WriteError))
        {
            return;
        }

        await _systems.GetEntitySystem<GhostPermissionSystem>().RemovePermissionAsync(player.UserId);
        shell.WriteLine(Loc.GetString("wh40k-ghostperm-revoked", ("player", player.Username)));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("wh40k-ghostperm-hint-player"))
            : CompletionResult.Empty;
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class GhostPermissionGetCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _playerLocator = default!;
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "ghostpermget";
    public string Description => Loc.GetString("cmd-ghostpermget-desc");
    public string Help => Loc.GetString("cmd-ghostpermget-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        var player = await _playerLocator.LookupIdByNameOrIdAsync(args[0]);
        if (player == null)
        {
            shell.WriteError(Loc.GetString("wh40k-ghostperm-player-not-found"));
            return;
        }

        if (await _authorization.TryDenyTargetAsync(
                shell.Player,
                player.UserId,
                AdminOperation.GhostPermission,
                player.Username,
                shell.WriteError))
        {
            return;
        }

        var permission = await _systems.GetEntitySystem<GhostPermissionSystem>()
            .GetStoredPermissionAsync(player.UserId);
        if (permission == null)
        {
            shell.WriteLine(Loc.GetString("wh40k-ghostperm-none", ("player", player.Username)));
            return;
        }

        var durationText = permission.ExpiresAt == null
            ? Loc.GetString("wh40k-ghostperm-permanent")
            : Loc.GetString("wh40k-ghostperm-until", ("time", permission.ExpiresAt.Value.ToString("O")));
        shell.WriteLine(Loc.GetString("wh40k-ghostperm-status",
            ("player", player.Username),
            ("uses", permission.RemainingUses),
            ("duration", durationText)));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("wh40k-ghostperm-hint-player"))
            : CompletionResult.Empty;
    }
}
