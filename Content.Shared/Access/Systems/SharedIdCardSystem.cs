using System.Globalization;
using Content.Shared._Mono.Company;
using Content.Shared.Access.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Hands.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;

namespace Content.Shared.Access.Systems;

public abstract partial class SharedIdCardSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private InventorySystem _inventorySystem = default!;
    [Dependency] private MetaDataSystem _metaSystem = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private Content.Shared._WH40K.Cyborgs.Wh40kBorgIdCardSystem _wh40kBorgCards = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IdCardComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<TryGetIdentityShortInfoEvent>(OnTryGetIdentityShortInfo);
        SubscribeLocalEvent<EntityRenamedEvent>(OnRename);
    }

    private void OnRename(ref EntityRenamedEvent ev)
    {
        // When a player gets renamed their id card is renamed as well to match.
        // Unfortunately since TryFindIdCard will succeed if the entity is also a card this means that the card will
        // keep renaming itself unless we return early.
        // We also do not include the PDA itself being renamed, as that triggers the same event (e.g. for chameleon PDAs).
        if (HasComp<IdCardComponent>(ev.Uid) || HasComp<PdaComponent>(ev.Uid))
            return;

        if (TryFindIdCard(ev.Uid, out var idCard))
            TryChangeFullName(idCard, ev.NewName, idCard);
    }

    private void OnMapInit(EntityUid uid, IdCardComponent id, MapInitEvent args)
    {
        UpdateEntityName(uid, id);
    }

    private void OnTryGetIdentityShortInfo(TryGetIdentityShortInfoEvent ev)
    {
        if (ev.Handled)
        {
            return;
        }

        string? title = null;
        if (TryFindIdCard(ev.ForActor, out var idCard) && !(ev.RequestForAccessLogging && idCard.Comp.BypassLogging))
        {
            title = ExtractFullTitle(idCard);
        }

        ev.Title = title;
        ev.Handled = true;
    }

    /// <summary>
    ///     Attempt to find an ID card on an entity. This will look in the entity itself, in the entity's hands, and
    ///     in the entity's inventory.
    /// </summary>
    public bool TryFindIdCard(EntityUid uid, out Entity<IdCardComponent> idCard)
    {
        // check held item?
        if (TryComp(uid, out HandsComponent? hands) &&
            hands.ActiveHandEntity is EntityUid heldItem &&
            TryGetIdCard(heldItem, out idCard))
        {
            return true;
        }

        // check entity itself
        if (TryGetIdCard(uid, out idCard))
            return true;

        // check inventory slot?
        if (_inventorySystem.TryGetSlotEntity(uid, "id", out var idUid) && TryGetIdCard(idUid.Value, out idCard))
            return true;

        return false;
    }

    /// <summary>
    ///     Attempt to get an id card component from an entity, either by getting it directly from the entity, or by
    ///     getting the contained id from a <see cref="PdaComponent"/>.
    /// </summary>
    public bool TryGetIdCard(EntityUid uid, out Entity<IdCardComponent> idCard)
    {
        if (TryComp(uid, out IdCardComponent? idCardComp))
        {
            idCard = (uid, idCardComp);
            return true;
        }

        if (TryComp(uid, out PdaComponent? pda)
        && TryComp(pda.ContainedId, out idCardComp))
        {
            idCard = (pda.ContainedId.Value, idCardComp);
            return true;
        }

        if (_wh40kBorgCards.TryGetCard(uid, out var borgCard)
            && TryComp(borgCard, out idCardComp))
        {
            idCard = (borgCard, idCardComp);
            return true;
        }

        idCard = default;
        return false;
    }

    /// <summary>
    /// Attempts to change the job title of a card.
    /// Returns true/false.
    /// </summary>
    /// <remarks>
    /// If provided with a player's EntityUid to the player parameter, adds the change to the admin logs.
    /// Actually works with the LocalizedJobTitle DataField and not with JobTitle.
    /// </remarks>
    public bool TryChangeJobTitle(EntityUid uid, string? jobTitle, IdCardComponent? id = null, EntityUid? player = null)
    {
        if (!Resolve(uid, ref id))
            return false;

        if (!string.IsNullOrWhiteSpace(jobTitle))
        {
            jobTitle = jobTitle.Trim();

            if (jobTitle.Length > IdCardConsoleComponent.MaxJobTitleLength)
                jobTitle = jobTitle[..IdCardConsoleComponent.MaxJobTitleLength];
        }
        else
        {
            jobTitle = null;
        }

        if (id.LocalizedJobTitle == jobTitle && id.LocalizedJobTitleKey == null)
            return true;
        id.JobTitle = null;
        id.LocalizedJobTitle = jobTitle;
        UpdateEntityName(uid, id);

        if (player != null)
        {
            _adminLogger.Add(LogType.Identity, LogImpact.Low,
                $"{ToPrettyString(player.Value):player} has changed the job title of {ToPrettyString(uid):entity} to {jobTitle} ");
        }
        return true;
    }

    public bool TryChangeJobIcon(EntityUid uid, JobIconPrototype jobIcon, IdCardComponent? id = null, EntityUid? player = null)
    {
        if (!Resolve(uid, ref id))
        {
            return false;
        }

        if (id.JobIcon == jobIcon.ID)
        {
            return true;
        }

        id.JobIcon = jobIcon.ID;
        Dirty(uid, id);

        if (player != null)
        {
            _adminLogger.Add(LogType.Identity, LogImpact.Low,
                $"{ToPrettyString(player.Value):player} has changed the job icon of {ToPrettyString(uid):entity} to {jobIcon} ");
        }

        return true;
    }

    public void SetJobTitleKey(Entity<IdCardComponent> card, LocId key)
    {
        card.Comp.LocalizedJobTitle = null;
        card.Comp.JobTitle = key;
        UpdateEntityName(card, card.Comp);
    }

    public bool TryChangeJobDepartment(EntityUid uid, JobPrototype job, IdCardComponent? id = null)
    {
        if (!Resolve(uid, ref id))
            return false;

        id.JobDepartments.Clear();
        foreach (var department in _prototypeManager.EnumeratePrototypes<DepartmentPrototype>())
        {
            if (department.Roles.Contains(job.ID))
                id.JobDepartments.Add(department.ID);
        }

        Dirty(uid, id);

        return true;
    }

    public IReadOnlyList<ProtoId<DepartmentPrototype>> GetJobDepartments(
        EntityUid uid,
        IdCardComponent? id = null)
    {
        return Resolve(uid, ref id, false)
            ? id.JobDepartments.ToArray()
            : Array.Empty<ProtoId<DepartmentPrototype>>();
    }

    public bool TryChangePersistentMetadata(
        EntityUid uid,
        IReadOnlyList<ProtoId<DepartmentPrototype>> departments,
        bool bypassLogging,
        IdCardComponent? id = null)
    {
        if (!Resolve(uid, ref id, false))
            return false;

        id.JobDepartments.Clear();
        id.JobDepartments.AddRange(departments);
        id.BypassLogging = bypassLogging;
        Dirty(uid, id);
        return true;
    }

    /// <summary>
    /// Mono
    /// Attempts to change the full name of a card.
    /// Returns true/false.
    /// </summary>
    /// <remarks>
    /// If provided with a player's EntityUid to the player parameter, adds the change to the admin logs.
    /// </remarks>
    public bool TryChangeFullName(EntityUid uid, string? fullName, IdCardComponent? id = null,
        EntityUid? player = null, LocId? ownerNameKey = null)
    {
        if (!Resolve(uid, ref id))
            return false;

        if (!string.IsNullOrWhiteSpace(fullName))
        {
            fullName = fullName.Trim();
            if (fullName.Length > IdCardConsoleComponent.MaxFullNameLength)
                fullName = fullName[..IdCardConsoleComponent.MaxFullNameLength];
        }
        else
        {
            fullName = null;
        }

        if (id.FullName == fullName && id.OwnerNameKey == ownerNameKey)
            return true;
        id.FullName = fullName;
        id.OwnerNameKey = ownerNameKey;
        UpdateEntityName(uid, id);

        if (player != null)
        {
            _adminLogger.Add(LogType.Identity, LogImpact.Low,
                $"{ToPrettyString(player.Value):player} has changed the name of {ToPrettyString(uid):entity} to {fullName} ");
        }
        return true;
    }

    /// <summary>
    /// Mono
    /// Attempts to change the company name of a card.
    /// Returns true/false.
    /// </summary>
    /// <remarks>
    /// If provided with a player's EntityUid to the player parameter, adds the change to the admin logs.
    /// </remarks>
    public bool TryChangeCompanyName(EntityUid uid, string? companyName, IdCardComponent? id = null, EntityUid? player = null)
    {
        if (!Resolve(uid, ref id))
            return false;

        if (!string.IsNullOrWhiteSpace(companyName))
        {
            companyName = companyName.Trim();
        }
        else
        {
            companyName = null;
        }

        if (id.CompanyName.Id == companyName)
            return true;

        id.CompanyName = _prototypeManager.Index<CompanyPrototype>(companyName ?? "None");
        Dirty(uid, id);

        if (player != null)
        {
            _adminLogger.Add(LogType.Identity, LogImpact.Low,
                $"{ToPrettyString(player.Value):player} has changed the company name of {ToPrettyString(uid):entity} to {companyName} ");
        }
        return true;
    }

    /// <summary>
    /// Changes the name of the id's owner.
    /// </summary>
    /// <remarks>
    /// If either <see cref="FullName"/> or <see cref="JobTitle"/> is empty, it's replaced by placeholders.
    /// If both are empty, the original entity's name is restored.
    /// </remarks>
    private void UpdateEntityName(EntityUid uid, IdCardComponent? id = null)
    {
        if (!Resolve(uid, ref id))
            return;

        var value = FormatCardName(id);
        id.GeneratedEntityName = value;
        _metaSystem.SetEntityName(uid, value);
        Dirty(uid, id);
    }

    public string? GetLocalizedEntityName(EntityUid entity, MetaDataComponent metadata) =>
        TryComp<IdCardComponent>(entity, out var card) && card.GeneratedEntityName == metadata.EntityName
            ? FormatCardName(card)
            : null;

    public string? GetOwnerName(IdCardComponent card) =>
        card.OwnerNameKey is { } key && Loc.TryGetString(key, out var name) ? name : card.FullName;

    public string FormatCardName(IdCardComponent id, string companySuffix = "")
    {
        var jobTitle = id.LocalizedJobTitle;
        var jobSuffix = string.IsNullOrWhiteSpace(jobTitle) ? string.Empty : $" ({jobTitle})";
        var ownerName = GetOwnerName(id);
        return string.IsNullOrWhiteSpace(ownerName)
            ? Loc.GetString(id.NameLocId,
                ("jobSuffix", jobSuffix),
                ("companySuffix", companySuffix))
            : Loc.GetString(id.FullNameLocId,
                ("fullName", ownerName),
                ("jobSuffix", jobSuffix),
                ("companySuffix", companySuffix));
    }

    private static string ExtractFullTitle(IdCardComponent idCardComponent)
    {
        return $"{idCardComponent.FullName} ({CultureInfo.CurrentCulture.TextInfo.ToTitleCase(idCardComponent.LocalizedJobTitle ?? string.Empty)})"
            .Trim();
    }

    // Frontier: rename IDs & shuttles
    [Serializable, NetSerializable]
    public sealed class WriteToTargetIdMessage : BoundUserInterfaceMessage
    {
        public readonly string FullName;
        public readonly string JobTitle;
        public readonly List<ProtoId<AccessLevelPrototype>> AccessList;
        public readonly string JobPrototype;

        public WriteToTargetIdMessage(string fullName, string jobTitle, List<ProtoId<AccessLevelPrototype>> accessList, string jobPrototype)
        {
            FullName = fullName;
            JobTitle = jobTitle;
            AccessList = accessList;
            JobPrototype = jobPrototype;
        }
    }

    [Serializable, NetSerializable]
    public sealed class WriteToShuttleDeedMessage : BoundUserInterfaceMessage
    {
        public readonly string ShuttleName;
        public readonly string ShuttleSuffix;

        public WriteToShuttleDeedMessage(string shuttleName, string shuttleSuffix)
        {
            ShuttleName = shuttleName;
            ShuttleSuffix = shuttleSuffix;
        }
    }
    // End Frontier: rename IDs & shuttles
}
