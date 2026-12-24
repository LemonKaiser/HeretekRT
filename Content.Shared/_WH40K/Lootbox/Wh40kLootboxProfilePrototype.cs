using Robust.Shared.Prototypes;

namespace Content.Shared._WH40K.Lootbox;

/// <summary>
/// Data for one lootbox tier: how many items are rolled, how the item categories are weighted
/// and which rarity bias is applied to rolled weapons and equipment.
/// </summary>
[Prototype]
public sealed partial class Wh40kLootboxProfilePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Display tier (1-4) shown when the lootbox is examined.
    /// </summary>
    [DataField(required: true)]
    public int Tier;

    /// <summary>
    /// Inclusive range of loot slots rolled on every opening.
    /// </summary>
    [DataField]
    public int MinRolls = 3;

    [DataField]
    public int MaxRolls = 5;

    /// <summary>
    /// Relative chance of a slot becoming a firearm.
    /// </summary>
    [DataField]
    public float WeaponWeight = 15;

    /// <summary>
    /// Relative chance of a slot becoming armour or other equipment. Kept below the weapon weight.
    /// </summary>
    [DataField]
    public float GearWeight = 6;

    [DataField]
    public float MaterialWeight = 35;

    /// <summary>
    /// Relative chance of a slot becoming a utility item. Falls with the tier.
    /// </summary>
    [DataField]
    public float JunkWeight = 45;

    /// <summary>
    /// Highest item rarity tier a weapon from this box can receive.
    /// </summary>
    [DataField]
    public byte WeaponMaxRarityTier = 3;

    /// <summary>
    /// Multiplier applied per rarity step (up to Relic) to the global rarity weights of weapons.
    /// 1 keeps the global odds, larger values make better rarities more likely.
    /// </summary>
    [DataField]
    public float WeaponRarityLuck = 1f;

    [DataField]
    public byte GearMaxRarityTier = 2;

    [DataField]
    public float GearRarityLuck = 0.6f;

    [DataField]
    public List<Wh40kLootboxEntry> Weapons = new();

    [DataField]
    public List<Wh40kLootboxEntry> Gear = new();

    [DataField]
    public List<Wh40kLootboxEntry> Materials = new();

    [DataField]
    public List<Wh40kLootboxEntry> Junk = new();
}

/// <summary>
/// One weighted candidate of a lootbox category.
/// </summary>
[DataDefinition]
public sealed partial class Wh40kLootboxEntry
{
    [DataField(required: true)]
    public EntProtoId Id;

    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// Inclusive amount range. Stackable prototypes spawn as one stack of this size.
    /// </summary>
    [DataField]
    public int MinAmount = 1;

    [DataField]
    public int MaxAmount = 1;
}
