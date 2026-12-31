namespace Content.Shared._WH40K.Activities;

public enum Wh40kDungeonPoiTheme : byte
{
    VoidRaiders,
    ChaosHeretics,
    CorruptedAutomata,
    Corsairs,
    HeretekLab,
    ForgeGuard,
}

/// <summary>
/// Curated expedition payloads. The director selects a scenario; its layout is selected once
/// from this catalogue, independently of YAML weights and of subsequent executor updates.
/// </summary>
public static class KoronusExpeditionCatalog
{
    public static readonly IReadOnlyList<KoronusExpeditionProfile> Profiles =
    [
        new(KoronusActivityExecutionKind.ExpeditionMonolith, "KoronusExpeditionRelicCasket",
            "MobKoronusExpeditionEcho", KoronusActivitySalvageProfile.Archeotech,
            KoronusActivityTrophyConsumer.AstropathicRelay, Array.Empty<string>(), "WH40KChaosDungeon"),
        new(KoronusActivityExecutionKind.ExpeditionMachineSalvage, "KoronusExpeditionDataCore",
            "MobWH40KNecronSpirit", KoronusActivitySalvageProfile.Archeotech,
            KoronusActivityTrophyConsumer.AivoriusArchive, Array.Empty<string>(), "WH40KNecronTomb"),
        new(KoronusActivityExecutionKind.ExpeditionPromethiumTanker, "KoronusExpeditionOreCore",
            "MobKoronusExpeditionRaider", KoronusActivitySalvageProfile.Engineering,
            KoronusActivityTrophyConsumer.MinersGuild,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_promethium_tanker.yml"],
            LayoutRadius: 160f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.VoidRaiders),
        new(KoronusActivityExecutionKind.ExpeditionAutomatonGunship, "KoronusExpeditionDataCore",
            "MobKoronusGunServitor", KoronusActivitySalvageProfile.Archeotech,
            KoronusActivityTrophyConsumer.AivoriusArchive,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_automaton_corvette.yml"],
            LayoutRadius: 150f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.CorruptedAutomata),
        new(KoronusActivityExecutionKind.ExpeditionImperialHauler, "KoronusExpeditionSealedBonds",
            "MobKoronusCorsair", KoronusActivitySalvageProfile.Medical,
            KoronusActivityTrophyConsumer.CargoOfficio,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_imperial_hauler.yml"],
            LayoutRadius: 200f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.Corsairs),
        new(KoronusActivityExecutionKind.ExpeditionHeretekBiolab, "KoronusExpeditionXenoSample",
            "MobKoronusExpeditionHeretic", KoronusActivitySalvageProfile.Xenology,
            KoronusActivityTrophyConsumer.AstropathicRelay,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_heretek_biolab.yml"],
            LayoutRadius: 210f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.HeretekLab),
        new(KoronusActivityExecutionKind.ExpeditionRuinedCruiser, "KoronusExpeditionContrabandLedger",
            "MobKoronusExpeditionHeretic", KoronusActivitySalvageProfile.Engineering,
            KoronusActivityTrophyConsumer.CargoOfficio,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_ruined_cruiser.yml"],
            LayoutRadius: 270f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.ChaosHeretics),
        new(KoronusActivityExecutionKind.ExpeditionCorruptedForge, "KoronusExpeditionRelicCasket",
            "MobKoronusForgeServitor", KoronusActivitySalvageProfile.Archeotech,
            KoronusActivityTrophyConsumer.AstropathicRelay,
            ["/Maps/_WH40K/POI/Dungeons/wh40k_corrupted_forge.yml"],
            LayoutRadius: 260f, AllowsDocking: true, DungeonTheme: Wh40kDungeonPoiTheme.ForgeGuard),
    ];

    public static bool TryGet(KoronusActivityExecutionKind execution, out KoronusExpeditionProfile profile)
    {
        foreach (var candidate in Profiles)
        {
            if (candidate.Execution != execution)
                continue;

            profile = candidate;
            return true;
        }

        profile = default!;
        return false;
    }

    public static bool IsExpedition(KoronusActivityExecutionKind execution) => TryGet(execution, out _);

    public static bool IsUnconfigured(KoronusActivityExecutionKind execution) =>
        execution.ToString().StartsWith("Expedition", StringComparison.Ordinal) && !IsExpedition(execution);
}

public sealed record KoronusExpeditionProfile(
    KoronusActivityExecutionKind Execution,
    string Objective,
    string? Guardian,
    KoronusActivitySalvageProfile Salvage,
    KoronusActivityTrophyConsumer Consumer,
    IReadOnlyList<string> MapPaths,
    string? DungeonConfig = null,
    float LayoutRadius = 180f,
    bool AllowsDocking = false,
    Wh40kDungeonPoiTheme? DungeonTheme = null)
{
    public string? SelectMap(uint seed) => MapPaths.Count == 0 ? null : MapPaths[(int) (seed % (uint) MapPaths.Count)];
}
