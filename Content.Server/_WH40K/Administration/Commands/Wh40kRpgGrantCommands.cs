using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;
using static Content.Server._WH40K.Administration.Commands.Wh40kRpgGrantCommandHelpers;

namespace Content.Server._WH40K.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kGrantExperienceCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kgrantxp";
    public string Description => Loc.GetString("cmd-wh40kgrantxp-desc");
    public string Help => Loc.GetString("cmd-wh40kgrantxp-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3 || !long.TryParse(args[1], out var amount) || amount <= 0)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kRpgProgression))
                return;
            var result = await _admin.GrantExperienceAsync(
                target.UserId,
                target.Username,
                amount,
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-grantxp-success",
                ("player", target.Username),
                ("amount", amount),
                ("level", result.Account.Progress.Level)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kGrantLevelCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kgrantlevel";
    public string Description => Loc.GetString("cmd-wh40kgrantlevel-desc");
    public string Help => Loc.GetString("cmd-wh40kgrantlevel-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[1], out var level))
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kRpgProgression))
                return;
            var result = await _admin.GrantTargetLevelAsync(
                target.UserId,
                target.Username,
                level,
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-grantlevel-success",
                ("player", target.Username),
                ("level", result.Account.Progress.Level)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kGrantDevelopmentPointsCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kgrantpoints";
    public string Description => Loc.GetString("cmd-wh40kgrantpoints-desc");
    public string Help => Loc.GetString("cmd-wh40kgrantpoints-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[1], out var amount) || amount <= 0)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kRpgProgression))
                return;
            var result = await _admin.GrantDevelopmentPointsAsync(
                target.UserId,
                target.Username,
                amount,
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-grantpoints-success",
                ("player", target.Username),
                ("amount", amount),
                ("available", result.Account.Progress.UnspentDevelopmentPoints)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kCompensateCurrencyCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kcompensatecurrency";
    public string Description => Loc.GetString("cmd-wh40kcompensatecurrency-desc");
    public string Help => Loc.GetString("cmd-wh40kcompensatecurrency-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3 || !long.TryParse(args[1], out var amount))
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kRpgProgression))
                return;
            await _admin.CompensateCurrencyAsync(
                target.UserId,
                target.Username,
                amount,
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-compensatecurrency-success",
                ("player", target.Username),
                ("amount", amount)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kCompensateItemCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kcompensateitem";
    public string Description => Loc.GetString("cmd-wh40kcompensateitem-desc");
    public string Help => Loc.GetString("cmd-wh40kcompensateitem-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 4 || !int.TryParse(args[2], out var count))
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kRpgProgression))
                return;
            var prototype = new EntProtoId(args[1]);
            await _admin.CompensateItemAsync(
                target.UserId,
                target.Username,
                prototype,
                count,
                CreateAudit(shell, args, 3));
            shell.WriteLine(Loc.GetString("wh40k-compensateitem-success",
                ("player", target.Username),
                ("count", count),
                ("prototype", prototype)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        CompletePlayer(_players, args);
}

internal static class Wh40kRpgGrantCommandHelpers
{
    public static async Task<LocatedPlayerData> ResolveTargetAsync(IPlayerLocator locator, string value)
    {
        return await locator.LookupIdByNameOrIdAsync(value)
               ?? throw new InvalidOperationException(Loc.GetString("wh40k-account-missing", ("value", value)));
    }

    public static Wh40kAdminAudit CreateAudit(IConsoleShell shell, string[] args, int reasonStart)
    {
        var reason = string.Join(' ', args.Skip(reasonStart)).Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(Loc.GetString("wh40k-reason-required"));

        return shell.Player is { } player
            ? new Wh40kAdminAudit(player.UserId.UserId.ToString("N"), player.Name, reason)
            : new Wh40kAdminAudit("server-console", "server-console", reason);
    }

    public static async Task<bool> TryAuthorizeTargetAsync(
        IConsoleShell shell,
        IAdminAuthorizationManager authorization,
        Robust.Shared.Network.NetUserId targetUserId,
        string targetName,
        AdminOperation operation)
    {
        return !await authorization.TryDenyTargetAsync(
            shell.Player,
            targetUserId,
            operation,
            targetName,
            shell.WriteError);
    }

    public static CompletionResult CompletePlayer(IPlayerManager players, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        return CompletionResult.FromHintOptions(
            players.Sessions.Select(player => player.Name).OrderBy(name => name),
            Loc.GetString("wh40k-account-hint"));
    }
}
