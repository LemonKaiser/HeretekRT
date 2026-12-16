using System.Diagnostics.CodeAnalysis;

namespace Content.Shared.Localizations;

public sealed partial class LocalizedEntityNameSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _metadata = default!;

    /// <summary>
    /// Gives an entity an authored name. Older maps can still provide literal names.
    /// </summary>
    public void SetName(EntityUid entity, string name, string? designation = null)
    {
        if (!TryFormatName(name, designation, out var rendered))
        {
            _metadata.SetEntityName(entity, designation ?? name);
            RemComp<LocalizedEntityNameComponent>(entity);
            return;
        }

        _metadata.SetEntityName(entity, rendered);
        var component = EnsureComp<LocalizedEntityNameComponent>(entity);
        component.NameKey = name;
        component.MetadataName = rendered;
        component.Designation = designation;
        Dirty(entity, component);
    }

    public void CopyName(EntityUid source, EntityUid target, string name)
    {
        if (TryComp<LocalizedEntityNameComponent>(source, out var component) && component.MetadataName == name)
            SetName(target, component.NameKey, component.Designation);
    }

    public string GetName(EntityUid entity)
    {
        return TryComp<MetaDataComponent>(entity, out var metadata)
            ? GetLocalizedName(entity, metadata) ?? metadata.EntityName
            : string.Empty;
    }

    public string? GetLocalizedName(EntityUid entity, MetaDataComponent metadata)
    {
        return TryComp<LocalizedEntityNameComponent>(entity, out var component) &&
               metadata.EntityName == component.MetadataName &&
               TryFormatName(component.NameKey, component.Designation, out var name)
            ? name
            : null;
    }

    public string? GetNameKey(EntityUid entity, MetaDataComponent metadata) =>
        TryComp<LocalizedEntityNameComponent>(entity, out var component) &&
        component.Designation == null && metadata.EntityName == component.MetadataName
            ? component.NameKey
            : null;

    private bool TryFormatName(string key, string? designation, [NotNullWhen(true)] out string? name) =>
        designation == null
            ? Loc.TryGetString(key, out name)
            : Loc.TryGetString(key, out name, ("designation", designation));
}
