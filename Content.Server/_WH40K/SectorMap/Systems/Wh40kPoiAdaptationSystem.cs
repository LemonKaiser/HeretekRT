using System.Numerics;
using Content.Shared._WH40K.Activities;
using Robust.Shared.Map;

namespace Content.Server._WH40K.SectorMap.Systems;

public sealed record Wh40kDungeonAdaptationPlan(
    List<Vector2> HostilePoints,
    List<Vector2> LootPoints,
    Vector2 Dock,
    Vector2 Objective);

/// <summary>
/// Collects authored boarding, objective, defender and loot positions before map initialization
/// and populates themed WH40K encounters &amp; salvage crates for Koronus expedition hulks.
/// </summary>
public sealed partial class Wh40kPoiAdaptationSystem : EntitySystem
{
    private const string HostileMarkerProto = "MarkerKoronusDungeonHostile";
    private const string LootMarkerProto = "MarkerKoronusDungeonLoot";
    private const int MaxDungeonLootPoints = 6;
    private const string DockMarkerProto = "MarkerKoronusDungeonDock";
    private const string ObjectiveMarkerProto = "MarkerKoronusDungeonObjective";

    // Keep an encounter within one faction so its defenders do not fight each other.
    private static readonly Dictionary<Wh40kDungeonPoiTheme, (string[] Guards, string Cache, string Supplies)> Encounters = new()
    {
        [Wh40kDungeonPoiTheme.VoidRaiders] = (
            ["MobWH40KActivityRaiderDeckhand", "MobKoronusExpeditionRaider"],
            "KoronusBoardingCache", "KoronusSalvageEngineering"),
        [Wh40kDungeonPoiTheme.Corsairs] = (
            ["MobKoronusCorsair", "MobKoronusExpeditionRaider", "MobWH40KActivityRaiderDeckhand"],
            "KoronusBoardingCache", "KoronusSalvageMedical"),
        [Wh40kDungeonPoiTheme.CorruptedAutomata] = (
            ["MobKoronusGunServitor", "MobKoronusForgeServitor", "MobKoronusGunServitor"],
            "KoronusForgeCache", "KoronusBoardingCache"),
        [Wh40kDungeonPoiTheme.ForgeGuard] = (
            ["MobKoronusForgeServitor", "MobKoronusGunServitor", "MobKoronusForgeServitor"],
            "KoronusForgeCache", "KoronusSalvageEngineering"),
        [Wh40kDungeonPoiTheme.HeretekLab] = (
            ["MobKoronusExpeditionHeretic", "MobKoronusLabThrall", "MobKoronusLabThrall"],
            "KoronusHeretekCache", "KoronusSalvageMedical"),
        [Wh40kDungeonPoiTheme.ChaosHeretics] = (
            ["MobKoronusExpeditionHeretic", "MobWH40KChaosShotgunner", "MobWH40KChaosGunner", "MobWH40KChaosMauler"],
            "KoronusBoardingCache", "KoronusHeretekCache"),
    };

    public Wh40kDungeonAdaptationPlan CollectDungeonMarkers(EntityUid grid)
    {
        var hostilePoints = new List<Vector2>();
        var lootPoints = new List<Vector2>();
        var markers = new List<EntityUid>();
        Vector2? dock = null;
        Vector2? objective = null;

        var query = AllEntityQuery<TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var xform, out var meta))
        {
            if (uid == grid || xform.ParentUid != grid)
                continue;

            var protoId = meta.EntityPrototype?.ID;
            switch (protoId)
            {
                case HostileMarkerProto:
                    hostilePoints.Add(xform.LocalPosition);
                    break;
                case LootMarkerProto:
                    lootPoints.Add(xform.LocalPosition);
                    break;
                case DockMarkerProto:
                    if (dock != null)
                        throw new InvalidOperationException("Duplicate expedition docking marker.");
                    dock = xform.LocalPosition;
                    break;
                case ObjectiveMarkerProto:
                    if (objective != null)
                        throw new InvalidOperationException("Duplicate expedition objective marker.");
                    objective = xform.LocalPosition;
                    break;
                default:
                    continue;
            }

            markers.Add(uid);
        }

        if (dock == null || objective == null)
            throw new InvalidOperationException("An expedition grid needs a docking and an objective marker.");

        foreach (var uid in markers)
        {
            if (Exists(uid))
                Del(uid);
        }

        return new Wh40kDungeonAdaptationPlan(hostilePoints, lootPoints, dock.Value, objective.Value);
    }

    // Loot must remain unowned so the party can carry it off the grid.
    public void PopulateDungeonPoiLoot(EntityUid grid, Wh40kDungeonPoiTheme theme, IReadOnlyList<Vector2> lootPoints, uint seed)
    {
        if (lootPoints.Count == 0 || !Exists(grid))
            return;

        var encounter = Encounters[theme];
        var count = Math.Min(MaxDungeonLootPoints, lootPoints.Count);
        var start = (int) (seed % (uint) lootPoints.Count);
        for (var i = 0; i < count; i++)
        {
            var position = lootPoints[(start + i) % lootPoints.Count];
            var prototype = i % 3 == 2 ? encounter.Supplies : encounter.Cache;
            SpawnAttachedTo(prototype, new EntityCoordinates(grid, position));
        }
    }

    public string SelectDungeonHostile(Wh40kDungeonPoiTheme theme, uint seed, int index)
    {
        var guards = Encounters[theme].Guards;
        return guards[(seed + (uint) index) % (uint) guards.Length];
    }
}
