using System.Linq;
using Content.Shared._WH40K.Merchant;
using Content.Shared._WH40K.Npcs;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Npcs;

/// <summary>Startup/hot-reload diagnostics. Invalid content is not exposed as an available NPC identity.</summary>
public sealed partial class Wh40kNpcContentSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private ILocalizationManager _localization = default!;
    private readonly Dictionary<string, IReadOnlyList<Wh40kContentDiagnostic>> _diagnostics = new();
    public IReadOnlyDictionary<string, IReadOnlyList<Wh40kContentDiagnostic>> Diagnostics => _diagnostics;

    public override void Initialize()
    {
        base.Initialize();
        _prototypes.PrototypesReloaded += OnReload;
        ValidateContent();
    }

    public override void Shutdown()
    {
        _prototypes.PrototypesReloaded -= OnReload;
        base.Shutdown();
    }

    private void OnReload(PrototypesReloadedEventArgs args) => ValidateContent();

    public bool IsValidAnchor(ProtoId<Wh40kNpcAnchorPrototype> id)
        => _diagnostics.TryGetValue($"anchor:{id}", out var errors) && errors.Count == 0;

    public void ValidateContent()
    {
        _diagnostics.Clear();
        foreach (var faction in _prototypes.EnumeratePrototypes<Wh40kNpcFactionPrototype>())
        {
            var errors = new List<Wh40kContentDiagnostic>();
            Wh40kNpcPrototypeValidator.Localization(faction.Name, "name", _localization.HasString, errors);
            Record($"faction:{faction.ID}", errors);
        }
        foreach (var profile in _prototypes.EnumeratePrototypes<Wh40kNpcProfilePrototype>())
        {
            var errors = Wh40kNpcPrototypeValidator.Validate(profile, _prototypes, _localization.HasString);
            if (profile.Faction is {} faction && _diagnostics.TryGetValue($"faction:{faction}", out var factionErrors) && factionErrors.Count > 0)
                errors.Add(new("invalid-faction", "faction", "NPC references invalid faction content."));
            Record($"profile:{profile.ID}", errors);
        }
        var anchors = _prototypes.EnumeratePrototypes<Wh40kNpcAnchorPrototype>().ToArray();
        foreach (var anchor in anchors)
        {
            var errors = Wh40kNpcPrototypeValidator.ValidateAnchor(anchor, anchors, _prototypes);
            if (_diagnostics.TryGetValue($"profile:{anchor.Profile}", out var profileErrors) && profileErrors.Count > 0)
                errors.Add(new("invalid-profile", "profile", "Anchor references invalid NPC content."));
            Record($"anchor:{anchor.ID}", errors);
        }
        foreach (var merchant in _prototypes.EnumeratePrototypes<EntityPrototype>().Where(entity => !entity.Abstract &&
                     (entity.ID.StartsWith("MobWH40KFootfall", StringComparison.Ordinal) || entity.ID == "MobQueenChrysalisImperiumDialogueFizzo")))
            if (merchant.Components.TryGetComponent("Merchant", out var component) && component is MerchantComponent stock)
                Record("merchant:" + merchant.ID, Wh40kNpcPrototypeValidator.ValidateMerchant(stock, _prototypes, _localization.HasString));
    }

    private void Record(string key, List<Wh40kContentDiagnostic> errors)
    {
        _diagnostics[key] = errors.AsReadOnly();
        foreach (var error in errors) Log.Warning($"{key}: {error.Code} at {error.Path}: {error.Message}");
    }
}
