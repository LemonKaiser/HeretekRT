using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;
using static Content.Server._WH40K.Administration.Commands.Wh40kRpgGrantCommandHelpers;

namespace Content.Server._WH40K.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kSetClassCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40ksetclass";
    public string Description => Loc.GetString("cmd-wh40ksetclass-desc");
    public string Help => Loc.GetString("cmd-wh40ksetclass-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kClassProgression))
                return;
            var result = await _admin.SetClassAsync(
                target.UserId,
                target.Username,
                args[1],
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-setclass-success",
                ("player", target.Username),
                ("class", result.Account!.Foundation.ClassId)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kReplaceSkillsCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kreplaceskills";
    public string Description => Loc.GetString("cmd-wh40kreplaceskills-desc");
    public string Help => Loc.GetString("cmd-wh40kreplaceskills-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var skillIds = args[1] == "-"
                ? Array.Empty<string>()
                : args[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kClassProgression))
                return;
            var result = await _admin.ReplaceSkillsAsync(
                target.UserId,
                target.Username,
                skillIds,
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-replaceskills-success",
                ("player", target.Username),
                ("count", result.ClassProgress!.Skills.Count)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kGrantSkillCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kgrantskill";
    public string Description => Loc.GetString("cmd-wh40kgrantskill-desc");
    public string Help => Loc.GetString("cmd-wh40kgrantskill-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kClassProgression))
                return;
            var result = await _admin.GrantSkillAsync(
                target.UserId,
                target.Username,
                args[1],
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-grantskill-success",
                ("player", target.Username),
                ("skill", args[1]),
                ("revision", result.ClassProgress!.Revision)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletePlayer(_players, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kRevokeSkillCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private Wh40kRpgAdminService _admin = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40krevokeskill";
    public string Description => Loc.GetString("cmd-wh40krevokeskill-desc");
    public string Help => Loc.GetString("cmd-wh40krevokeskill-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 3)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var target = await ResolveTargetAsync(_locator, args[0]);
            if (!await TryAuthorizeTargetAsync(shell, _authorization, target.UserId, target.Username, AdminOperation.Wh40kClassProgression))
                return;
            var result = await _admin.RevokeSkillAsync(
                target.UserId,
                target.Username,
                args[1],
                CreateAudit(shell, args, 2));
            shell.WriteLine(Loc.GetString("wh40k-revokeskill-success",
                ("player", target.Username),
                ("skill", args[1]),
                ("revision", result.ClassProgress!.Revision)));
        }
        catch (Exception exception)
        {
            shell.WriteError(exception.Message);
        }
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args) => CompletePlayer(_players, args);
}
