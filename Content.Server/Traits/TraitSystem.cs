using Content.Server._EinsteinEngines.Language;
using Content.Shared._WH40K.Biotype;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Traits;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Content.Server._Mono.Traits; // Mono

namespace Content.Server.Traits;

public sealed partial class TraitSystem : EntitySystem
{
    private static readonly string[] PocketSlots = ["pocket1", "pocket2"];
    private static readonly string[] StorageSlots = ["back", "belt"];

    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SharedHandsSystem _sharedHandsSystem = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedWh40kBiotypeSystem _biotype = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
    }

    // When the player is spawned in, add all trait components selected during character creation
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        ApplyTraits(args.Mob, args.Profile, args.JobId, args.LoadoutMode);
    }

    public void ApplyTraits(
        EntityUid mob,
        HumanoidCharacterProfile profile,
        string? jobId,
        PlayerSpawnLoadoutMode loadoutMode = PlayerSpawnLoadoutMode.Default)
    {
        // Check if player's job allows to apply traits
        if (jobId == null ||
            !_prototypeManager.TryIndex<JobPrototype>(jobId, out var protoJob) ||
            !protoJob.ApplyTraits)
        {
            return;
        }

        var appliedTraits = EnsureComp<AppliedTraitsComponent>(mob);

        foreach (var traitId in profile.TraitPreferences)
        {
            if (!_prototypeManager.TryIndex<TraitPrototype>(traitId, out var traitPrototype))
            {
                Log.Warning($"No trait found with ID {traitId}!");
                continue;
            }

            if (traitPrototype.BiotypeBlacklist.Contains(_biotype.GetBiotype(mob)) ||
                _whitelistSystem.IsWhitelistFail(traitPrototype.Whitelist, mob) ||
                _whitelistSystem.IsBlacklistPass(traitPrototype.Blacklist, mob))
                continue;

            var newlyApplied = !appliedTraits.Traits.Contains(traitPrototype.ID); // Mono cloning trait reapply
            if (newlyApplied)
                appliedTraits.Traits.Add(traitPrototype.ID);

            // Add all components required by the prototype
            EntityManager.AddComponents(mob, traitPrototype.Components, false);

            // Einstein Engines - Language begin (remove this if trait system refactor)
            // Remove/Add Languages required by the prototype
            var language = EntityManager.System<LanguageSystem>();

            if (traitPrototype.RemoveLanguagesSpoken is not null)
                foreach (var lang in traitPrototype.RemoveLanguagesSpoken)
                    language.RemoveLanguage(mob, lang, true, false);

            if (traitPrototype.RemoveLanguagesUnderstood is not null)
                foreach (var lang in traitPrototype.RemoveLanguagesUnderstood)
                    language.RemoveLanguage(mob, lang, false, true);

            if (traitPrototype.LanguagesSpoken is not null)
                foreach (var lang in traitPrototype.LanguagesSpoken)
                    language.AddLanguage(mob, lang, true, false);

            if (traitPrototype.LanguagesUnderstood is not null)
                foreach (var lang in traitPrototype.LanguagesUnderstood)
                    language.AddLanguage(mob, lang, false, true);
            // Einstein Engines - Language end

            // Add item required by the trait
            if (!newlyApplied ||
                loadoutMode == PlayerSpawnLoadoutMode.PersistentRestore ||
                traitPrototype.TraitGear is not { } traitGear)
                continue;

            GiveTraitItem(mob, traitGear);
        }
    }

    /// <summary>
    /// Spawns a starting trait item and places it in a free hand, pocket, or carried storage before falling back to dropping near the mob.
    /// </summary>
    public EntityUid GiveTraitItem(EntityUid mob, EntProtoId itemProto)
    {
        var item = SpawnAttachedTo(itemProto, Transform(mob).Coordinates);

        if (_sharedHandsSystem.TryPickupAnyHand(mob, item, checkActionBlocker: false, animate: false))
            return item;

        foreach (var slot in PocketSlots)
        {
            if (!_inventory.TryGetSlotEntity(mob, slot, out _) &&
                _inventory.TryEquip(mob, item, slot, silent: true, force: false))
            {
                return item;
            }
        }

        foreach (var slot in StorageSlots)
        {
            if (_inventory.TryGetSlotEntity(mob, slot, out var containerUid) &&
                TryComp<StorageComponent>(containerUid.Value, out var storageComp) &&
                _storage.Insert(containerUid.Value, item, out _, storageComp: storageComp, playSound: false))
            {
                return item;
            }
        }

        _sharedHandsSystem.PickupOrDrop(mob, item, checkActionBlocker: false, animate: false, dropNear: true);
        return item;
    }
}
