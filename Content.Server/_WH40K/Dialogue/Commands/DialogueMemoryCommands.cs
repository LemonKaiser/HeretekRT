using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._WH40K.Dialogue.Commands;

/// <summary>
/// Read-only inspection of the semantic dialogue state stored for an account and dialogue-memory key.
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class DialogueMemoryCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _playerLocator = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "dialogue_memory";
    public string Description => Loc.GetString("cmd-dialogue_memory-desc");
    public string Help => Loc.GetString("cmd-dialogue_memory-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!TryParseArguments(shell, args, out var playerIdentifier, out var memoryKey))
            return;

        var player = await _playerLocator.LookupIdByNameOrIdAsync(playerIdentifier);

        if (player == null)
        {
            shell.WriteError(Loc.GetString("wh40k-dialogue-memory-player-not-found"));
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

        var memory = await _db.GetDialoguePersistentMemoryAsync(player.UserId, memoryKey);

        if (memory == null)
        {
            shell.WriteLine(Loc.GetString("wh40k-dialogue-memory-empty",
                ("player", player.Username),
                ("id", player.UserId.ToString()),
                ("key", memoryKey)));
            return;
        }

        shell.WriteLine(Loc.GetString("wh40k-dialogue-memory-header",
            ("player", player.Username),
            ("id", player.UserId.ToString()),
            ("key", memoryKey)));
        shell.WriteLine("  " + Loc.GetString("wh40k-dialogue-memory-flags", ("values", FormatValues(memory.Flags))));
        shell.WriteLine("  " + Loc.GetString("wh40k-dialogue-memory-counters", ("values", FormatCounters(memory.Counters))));
        shell.WriteLine("  " + Loc.GetString("wh40k-dialogue-memory-completed", ("values", FormatValues(memory.CompletedDialogues))));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("wh40k-ghostperm-hint-player"))
            : CompletionResult.Empty;
    }

    internal static bool TryParseArguments(
        IConsoleShell shell,
        IReadOnlyList<string> args,
        out string playerIdentifier,
        out string memoryKey)
    {
        playerIdentifier = string.Empty;
        memoryKey = string.Empty;

        if (args.Count != 2)
        {
            shell.WriteError(Loc.GetString("wh40k-dialogue-memory-bad-args"));
            return false;
        }

        if (string.IsNullOrWhiteSpace(args[1]) || args[1].Length > 128)
        {
            shell.WriteError(Loc.GetString("wh40k-dialogue-memory-bad-key"));
            return false;
        }

        playerIdentifier = args[0];
        memoryKey = args[1];
        return true;
    }

    internal static string FormatValues(IEnumerable<string> values)
    {
        var formatted = values.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        return formatted.Length == 0 ? Loc.GetString("wh40k-dialogue-memory-none") : string.Join(", ", formatted);
    }

    internal static string FormatCounters(IReadOnlyDictionary<string, int> counters)
    {
        var formatted = counters
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}={pair.Value}")
            .ToArray();
        return formatted.Length == 0 ? Loc.GetString("wh40k-dialogue-memory-none") : string.Join(", ", formatted);
    }
}

/// <summary>
/// Clears one account's dialogue memory and invalidates matching active conversations.
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class ResetDialogueMemoryCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _playerLocator = default!;
    [Dependency] private IEntitySystemManager _entitySystems = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "dialogue_memory_reset";
    public string Description => Loc.GetString("cmd-dialogue_memory_reset-desc");
    public string Help => Loc.GetString("cmd-dialogue_memory_reset-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!DialogueMemoryCommand.TryParseArguments(shell, args, out var playerIdentifier, out var memoryKey))
            return;

        var player = await _playerLocator.LookupIdByNameOrIdAsync(playerIdentifier);

        if (player == null)
        {
            shell.WriteError(Loc.GetString("wh40k-dialogue-memory-player-not-found"));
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

        var dialogue = _entitySystems.GetEntitySystem<DialogueSystem>();
        await dialogue.ResetPersistentMemoryAsync(player.UserId, memoryKey);
        shell.WriteLine(Loc.GetString("wh40k-dialogue-memory-cleared",
            ("player", player.Username),
            ("id", player.UserId.ToString()),
            ("key", memoryKey)));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("wh40k-ghostperm-hint-player"))
            : CompletionResult.Empty;
    }
}
