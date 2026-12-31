using System;
using System.Linq;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared.Administration;
using Content.Shared.Preferences;
using Content.Shared._WH40K.CharacterCreation;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Administration.Commands;

/// <summary>
/// Displays the persisted introductory profile without requiring the player to be online.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kProfileCommand : IConsoleCommand
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminAuthorizationManager _authorization = default!;

    public string Command => "wh40kprofile";
    public string Description => Loc.GetString("cmd-wh40kprofile-desc");
    public string Help => Loc.GetString("cmd-wh40kprofile-help");

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null)
        {
            shell.WriteError(Loc.GetString("wh40k-profile-missing", ("player", args[0])));
            return;
        }

        if (await _authorization.TryDenyTargetAsync(
                shell.Player,
                located.UserId,
                AdminOperation.Wh40kProfileRead,
                located.Username,
                shell.WriteError))
        {
            return;
        }

        PlayerPreferences? preferences;
        if (!_preferences.TryGetCachedPreferences(located.UserId, out preferences))
            preferences = await _db.GetPlayerPreferencesAsync(located.UserId, default);

        if (preferences == null ||
            !preferences.Characters.TryGetValue(preferences.SelectedCharacterIndex, out var profile) ||
            profile is not HumanoidCharacterProfile humanoid)
        {
            shell.WriteError(Loc.GetString("wh40k-profile-no-humanoid", ("player", located.Username)));
            return;
        }

        var progress = await _db.GetWh40kPlayerProgressAsync(located.UserId);
        var build = humanoid.Wh40kBuild.Validated();
        Wh40kHomeworldPrototype? homeworld = null;
        Wh40kOriginPrototype? origin = null;
        Wh40kCharacterClassPrototype? characterClass = null;
        if (build.HomeworldId is { } homeworldId)
            _prototypes.TryIndex(homeworldId, out homeworld);
        if (build.OriginId is { } originId)
            _prototypes.TryIndex(originId, out origin);
        if (build.ClassId is { } classId)
            _prototypes.TryIndex(classId, out characterClass);

        shell.WriteLine(Loc.GetString("wh40k-profile-title", ("player", located.Username), ("id", located.UserId.ToString())));
        shell.WriteLine(Loc.GetString("wh40k-profile-character",
            ("slot", preferences.SelectedCharacterIndex),
            ("name", humanoid.Name),
            ("species", humanoid.Species.ToString()),
            ("age", humanoid.Age),
            ("sex", humanoid.Sex.ToString()),
            ("gender", humanoid.Gender.ToString())));
        shell.WriteLine(progress is null
            ? Loc.GetString("wh40k-profile-legacy")
            : Loc.GetString("wh40k-profile-progress",
                ("act", progress.Value.ActStage.ToString()),
                ("status", progress.Value.OnboardingStatus.ToString()),
                ("slot", progress.Value.OnboardingProfileSlot)));
        shell.WriteLine(Loc.GetString("wh40k-profile-homeworld", ("value", FormatSelection(build.HomeworldId, homeworld?.Name))));
        shell.WriteLine(Loc.GetString("wh40k-profile-origin", ("value", FormatSelection(build.OriginId, origin?.Name))));
        shell.WriteLine(Loc.GetString("wh40k-profile-class", ("value", FormatSelection(build.ClassId, characterClass?.Name))));
        shell.WriteLine(Loc.GetString("wh40k-profile-portrait", ("value", build.PortraitId ?? Loc.GetString("wh40k-profile-none"))));
        var traits = humanoid.TraitPreferences.Count == 0
            ? Loc.GetString("wh40k-profile-none")
            : string.Join(", ", humanoid.TraitPreferences.OrderBy(id => id));
        shell.WriteLine(Loc.GetString("wh40k-profile-traits", ("value", traits)));

        shell.WriteLine(Loc.GetString("wh40k-profile-stats"));
        foreach (var characteristic in Enum.GetValues<Wh40kCharacteristic>())
        {
            var allocated = build.CharacteristicPoints.GetValueOrDefault(characteristic);
            var total = build.GetCharacteristicTotal(characteristic, homeworld, origin, characterClass);
            shell.WriteLine($"  {CharacteristicName(characteristic)}: {allocated} / {total}.");
        }

        if (!string.IsNullOrWhiteSpace(humanoid.FlavorText))
            shell.WriteLine(Loc.GetString("wh40k-profile-description", ("text", humanoid.FlavorText)));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        return CompletionResult.FromHintOptions(
            _players.Sessions.Select(player => player.Name).OrderBy(name => name),
            Loc.GetString("wh40k-account-hint"));
    }

    private static string FormatSelection(string? id, string? name)
    {
        if (id == null)
            return Loc.GetString("wh40k-profile-none");

        return name == null
            ? Loc.GetString("wh40k-profile-missing-prototype", ("id", id))
            : $"{Loc.GetString(name)} ({id})";
    }

    private static string CharacteristicName(Wh40kCharacteristic characteristic)
    {
        return characteristic switch
        {
            Wh40kCharacteristic.Melee => Loc.GetString("heretek-characteristic-melee-name"),
            Wh40kCharacteristic.Ranged => Loc.GetString("heretek-characteristic-ranged-name"),
            Wh40kCharacteristic.Endurance => Loc.GetString("heretek-characteristic-endurance-name"),
            Wh40kCharacteristic.Intelligence => Loc.GetString("heretek-characteristic-intelligence-name"),
            Wh40kCharacteristic.Agility => Loc.GetString("heretek-characteristic-agility-name"),
            _ => characteristic.ToString(),
        };
    }
}
