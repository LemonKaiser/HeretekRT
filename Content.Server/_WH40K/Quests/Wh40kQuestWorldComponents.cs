using Content.Shared._WH40K.Quests;
using Content.Shared.Damage;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

[RegisterComponent]
public sealed partial class Wh40kQuestAnchorComponent : Component
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField] public string? Group;
    [DataField] public string? System;
    [DataField] public float Radius = 2f;
}

[RegisterComponent]
public sealed partial class Wh40kQuestSpawnedComponent : Component
{
    public NetUserId User;
    public Guid Attempt;
    public Guid Slot;
    public string QuestId = string.Empty;
    public bool Private;
    public bool VisibleToBystanders;
}

[RegisterComponent]
public sealed partial class Wh40kQuestPrivateCombatComponent : Component
{
    [DataField] public bool StartNeutral;
    [DataField] public bool MeleeOnly;
    [DataField] public bool FailAndHealOnPlayerCrit;
    [DataField] public bool AllowSafeZone;
    [DataField] public bool ConvoyGroup;
    public bool Engaged;
    public bool Surrendered;
    public bool ShouldBeAwake => !Surrendered && (!StartNeutral || Engaged);
}

[RegisterComponent]
public sealed partial class Wh40kQuestLoanComponent : Component
{
    public EntityUid Borrower;
    public NetUserId User;
    public Guid Attempt;
    public string QuestId = string.Empty;
    public Wh40kQuestLoan Definition = default!;
    public bool AttemptWide;
    public bool VisibleToBystanders;
}

[RegisterComponent]
public sealed partial class Wh40kQuestPatientComponent : Component
{
    [DataField(required: true)] public DamageSpecifier InitialDamage = default!;
    [DataField] public float InitialBleeding;
    [DataField] public List<EntProtoId> TreatmentInjectors = [];
    public bool Initialized;
    public bool Treated;
}

[RegisterComponent]
public sealed partial class Wh40kQuestUtilityItemComponent : Component
{
    public NetUserId User;
    public Guid Attempt;
    public string QuestId = string.Empty;
    public bool VisibleToBystanders;
}

[DataDefinition]
public sealed partial class Wh40kQuestConduitStep
{
    [DataField(required: true)] public string Quality = "Screwing";
    [DataField(required: true)] public string NeedLoc = "wh40k-act1-conduit-need-screwdriver";
    [DataField(required: true)] public string DoneLoc = "wh40k-act1-conduit-step-1";
    [DataField] public float Duration = 1.5f;
    [DataField] public bool Sparks;
}

[RegisterComponent]
public sealed partial class Wh40kQuestSurgeryPatientComponent : Component
{
    [DataField] public string BurnedLungsPrototype = "Wh40kQuestBurnedLungs";
    [DataField] public string HealthyLungsPrototype = "Wh40kQuestHealthyLungs";
    [DataField] public string AssistantAnchor = "FootfallOperatingSurgeon";
    public bool Initialized;
    public bool PendingFailure;
    public int LastHintPhase = -1;
    public int InitialBodyPartCount;
    public readonly HashSet<string> RequiredOtherOrgans = new(StringComparer.Ordinal);
}

[RegisterComponent]
public sealed partial class Wh40kQuestFaultyConduitComponent : Component
{
    /// <summary>Current repair step index.</summary>
    public int Stage;
    [DataField] public List<Wh40kQuestConduitStep> Steps = [];
}
