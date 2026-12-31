using System.Numerics;
using Content.Server._WH40K.ItemRarity;
using Content.Shared._WH40K.Lootbox;
using Content.Shared.Examine;
using Content.Shared.Random.Helpers;
using Content.Shared.Stacks;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Lootbox;

/// <summary>
/// Generates loot on opening. Renewable boxes close and clear leftover loot after their reset delay.
/// </summary>
public sealed class Wh40kLootboxSystem : EntitySystem
{
    private const float ScatterRadius = 0.3f;

    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEntityStorageSystem _entityStorage = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ItemRarityRandomizationSystem _rarity = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<Wh40kLootboxComponent, StorageAfterOpenEvent>(OnAfterOpen);
        SubscribeLocalEvent<Wh40kLootboxComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<Wh40kLootboxComponent>();
        while (query.MoveNext(out var uid, out var lootbox))
        {
            if (!lootbox.AutoReset || lootbox.NextResetTime is not { } resetTime || resetTime > _timing.CurTime)
                continue;

            Reset((uid, lootbox));
        }
    }

    private void OnExamined(Entity<Wh40kLootboxComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !_prototype.TryIndex(ent.Comp.Profile, out var profile))
            return;

        args.PushMarkup(Loc.GetString("wh40k-lootbox-examine-tier", ("tier", profile.Tier)));
    }

    private void OnAfterOpen(Entity<Wh40kLootboxComponent> ent, ref StorageAfterOpenEvent args)
    {
        // The loot of the current cycle has already been generated, reopening only shows what is left.
        if (ent.Comp.Depleted || ent.Comp.NextResetTime != null)
            return;

        if (!_prototype.TryIndex(ent.Comp.Profile, out var profile))
        {
            Log.Error($"Lootbox {ToPrettyString(ent)} uses unknown profile {ent.Comp.Profile}.");
            return;
        }

        if (ent.Comp.AutoReset)
            ent.Comp.NextResetTime = _timing.CurTime + ent.Comp.ResetDelay;
        else
            ent.Comp.Depleted = true;

        GenerateLoot(ent, profile);
    }

    private void GenerateLoot(Entity<Wh40kLootboxComponent> ent, Wh40kLootboxProfilePrototype profile)
    {
        var slots = _random.Next(profile.MinRolls, Math.Max(profile.MinRolls, profile.MaxRolls) + 1);
        var totalWeight = profile.WeaponWeight + profile.GearWeight + profile.MaterialWeight + profile.JunkWeight;
        if (totalWeight <= 0f)
            return;

        for (var i = 0; i < slots; i++)
        {
            var roll = _random.NextFloat(totalWeight);

            if ((roll -= profile.WeaponWeight) < 0f)
                SpawnFrom(ent, profile.Weapons, profile.WeaponMaxRarityTier, profile.WeaponRarityLuck, true);
            else if ((roll -= profile.GearWeight) < 0f)
                SpawnFrom(ent, profile.Gear, profile.GearMaxRarityTier, profile.GearRarityLuck, true);
            else if ((roll -= profile.MaterialWeight) < 0f)
                SpawnFrom(ent, profile.Materials, 0, 1f, false);
            else
                SpawnFrom(ent, profile.Junk, 0, 1f, false);
        }
    }

    private void SpawnFrom(
        Entity<Wh40kLootboxComponent> ent,
        List<Wh40kLootboxEntry> entries,
        byte rarityCap,
        float rarityLuck,
        bool rollRarity)
    {
        if (entries.Count == 0)
            return;

        var weights = new Dictionary<Wh40kLootboxEntry, float>(entries.Count);
        foreach (var candidate in entries)
        {
            if (float.IsFinite(candidate.Weight) && candidate.Weight > 0f)
                weights.Add(candidate, candidate.Weight);
        }

        if (weights.Count == 0)
            return;

        var entry = _random.Pick(weights);
        if (!_prototype.TryIndex(entry.Id, out var proto))
        {
            Log.Error($"Lootbox profile {ent.Comp.Profile} references unknown entity {entry.Id}.");
            return;
        }

        var amount = _random.Next(entry.MinAmount, Math.Max(entry.MinAmount, entry.MaxAmount) + 1);
        var isStack = proto.TryGetComponent<StackComponent>(out _, EntityManager.ComponentFactory);
        var spawnCount = isStack ? 1 : Math.Max(1, amount);

        for (var i = 0; i < spawnCount; i++)
        {
            var offset = new Vector2(
                _random.NextFloat(-ScatterRadius, ScatterRadius),
                _random.NextFloat(-ScatterRadius, ScatterRadius));
            var coordinates = Transform(ent).Coordinates.Offset(offset);
            var spawned = SpawnAtPosition(entry.Id, coordinates);

            if (isStack)
                _stack.SetCount(spawned, Math.Max(1, amount));

            if (rollRarity)
                _rarity.TryRollRarity(spawned, rarityCap, rarityLuck);

            if (ent.Comp.AutoReset)
                ent.Comp.SpawnedLoot.Add(spawned);
        }
    }

    private void Reset(Entity<Wh40kLootboxComponent> ent)
    {
        ent.Comp.NextResetTime = null;

        foreach (var loot in ent.Comp.SpawnedLoot)
        {
            if (TerminatingOrDeleted(loot))
                continue;

            if (IsLeftover(ent.Owner, loot))
                QueueDel(loot);
        }

        ent.Comp.SpawnedLoot.Clear();

        _entityStorage.CloseStorage(ent.Owner);
    }

    /// <summary>
    /// Loot counts as left over while it still lies on the lootbox's tile or was put back into the box.
    /// Anything a player took away is kept.
    /// </summary>
    private bool IsLeftover(EntityUid box, EntityUid loot)
    {
        if (_container.TryGetContainingContainer((loot, null, null), out var container))
            return container.Owner == box;

        var boxXform = Transform(box);
        var lootXform = Transform(loot);

        if (boxXform.GridUid is { } grid && lootXform.GridUid == grid && TryComp<MapGridComponent>(grid, out var gridComp))
        {
            return _map.TileIndicesFor(grid, gridComp, boxXform.Coordinates) ==
                   _map.TileIndicesFor(grid, gridComp, lootXform.Coordinates);
        }

        return lootXform.ParentUid == boxXform.ParentUid &&
               (lootXform.LocalPosition - boxXform.LocalPosition).LengthSquared() <= 0.5f * 0.5f;
    }
}
