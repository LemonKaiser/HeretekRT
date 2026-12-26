using Content.Shared._WH40K.Dialogue;
using Robust.Shared.Audio;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Quests;

[Prototype]
public sealed partial class Wh40kQuestPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField] public int Version = 1;
    [DataField(required: true)] public LocId Title;
    [DataField(required: true)] public LocId Summary;
    [DataField] public Wh40kQuestCategory? Category;
    [DataField] public LocId? Location;
    [DataField(required: true)] public string Issuer = string.Empty;
    [DataField] public Wh40kQuestTurnIn TurnIn = new();
    [DataField] public List<ProtoId<Wh40kQuestPrototype>> RequiresCompleted = new();
    [DataField] public Wh40kQuestRepeat Repeat;
    [DataField] public bool AllowAbandon = true;
    [DataField] public bool RetryAfterAbandon = true;
    [DataField] public bool AutoComplete;
    [DataField] public bool AutoTrack;
    [DataField] public bool MultiTargetGuidance;
    [DataField] public Wh40kQuestTeam? Team;
    [DataField] public Wh40kQuestTimer? Timer;
    [DataField] public Wh40kQuestFailure? Timeout;
    [DataField] public List<Wh40kQuestFailure> FailOn = new();
    [DataField(required: true)] public List<Wh40kQuestStage> Stages = new();
    [DataField] public List<Wh40kQuestLoan> Loans = new();
    [DataField] public List<Wh40kQuestReward> Rewards = new();
}

[DataDefinition]
public sealed partial class Wh40kQuestTurnIn
{
    [DataField] public List<string> Receivers = new();
    [DataField] public LocId? ReceiverText;
    [DataField] public Wh40kQuestGuidance Guidance;
}

[DataDefinition]
public sealed partial class Wh40kQuestTeam
{
    [DataField] public int MinimumMembers = 2;
}

[DataDefinition]
public sealed partial class Wh40kQuestTimer
{
    [DataField] public string? StartAtStage;
    [DataField(required: true)] public int DurationSeconds;
    [DataField] public int? DisconnectTimeoutSeconds;
    [DataField] public Wh40kQuestTimerUntil Until;
}

[DataDefinition]
public sealed partial class Wh40kQuestFailure
{
    [DataField] public Wh40kQuestFailureType Type;
    [DataField] public string? Target;
    [DataField] public int ReplacementLimit;
    [DataField(required: true)] public string Outcome = string.Empty;
    [DataField] public int? RetryAfterSeconds;
}

[DataDefinition]
public sealed partial class Wh40kQuestStage
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField(required: true)] public List<Wh40kQuestObjective> Objectives = new();
    [DataField] public List<Wh40kQuestSpawn> Spawns = new();
    [DataField] public List<Wh40kQuestLoan> Loans = new();
}

[DataDefinition]
public sealed partial class Wh40kQuestObjective
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField(required: true)] public Wh40kQuestObjectiveType Type;
    [DataField(required: true)] public LocId Text;
    [DataField] public string? Target;
    [DataField] public string? CaptureDestination;
    /// <summary>A quest anchor to show while the player is on the anchor's grid.</summary>
    [DataField] public string? OffGridWaypoint;
    [DataField] public EntProtoId? Prototype;
    [DataField] public List<EntProtoId> AcceptedPrototypes = new();
    [DataField] public string? Dungeon;
    [DataField] public string? RequiredLoan;
    [DataField] public int Count = 1;
    [DataField] public int? MinCount;
    [DataField] public int? MaxCount;
    [DataField] public int CountStep = 1;
    [DataField] public List<Wh40kQuestDynamicPoolEntry> DynamicPool = new();
    [DataField] public int DynamicPickCount;
    [DataField] public string? Reagent;
    [DataField] public int ReagentAmount = 30;
    [DataField] public float DurationSeconds;
    [DataField] public SoundSpecifier? InteractionSound;
    [DataField] public Wh40kQuestGuidance Guidance;
    [DataField] public Wh40kQuestCredit Credit;
}

[DataDefinition]
public sealed partial class Wh40kQuestSpawn
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField(required: true)] public string Target = string.Empty;
    [DataField(required: true)] public EntProtoId Prototype;
    [DataField] public List<EntProtoId> Prototypes = new();
    [DataField(required: true)] public string AnchorGroup = string.Empty;
    [DataField] public int Count = 1;
    [DataField] public int? MinCount;
    [DataField] public int? MaxCount;
    [DataField] public int CountStep = 1;
    [DataField] public List<Wh40kQuestDynamicPoolEntry> DynamicPool = new();
    [DataField] public int DynamicPickCount;
    [DataField] public Wh40kQuestVisibility Visibility;
    [DataField] public bool VisibleToBystanders;
    [DataField] public bool ServerEntity;
    [DataField] public bool ScatterOnFloor;
    [DataField] public EntProtoId? HideRealPrototype;
    [DataField] public List<EntProtoId> HideRealPrototypes = new();
    [DataField] public bool SupportSpawn;
    [DataField] public EntProtoId? CompanionFurniture;
    [DataField] public Wh40kQuestOutline Outline;
}

[DataDefinition]
public sealed partial class Wh40kQuestLoan
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField(required: true)] public EntProtoId Prototype;
    [DataField] public string? UseArea;
    [DataField] public Wh40kQuestLoanUse Use;
    [DataField] public string? Target;
    [DataField] public bool AllowStorage;
    [DataField] public bool VisibleToBystanders;
    [DataField] public bool OneShot;
    [DataField] public LocId? StickerNameFormat;
    [DataField] public LocId? DeliveryThanks;
    [DataField] public ProtoId<DialoguePrototype>? DeliveryDialogue;
}

[DataDefinition]
public sealed partial class Wh40kQuestReward
{
    [DataField(required: true)] public string Id = string.Empty;
    [DataField(required: true)] public Wh40kQuestRewardType Type;
    [DataField(required: true)] public int Amount;
    [DataField] public EntProtoId? Prototype;
}

[DataDefinition]
public sealed partial class Wh40kQuestDynamicPoolEntry
{
    [DataField(required: true)] public EntProtoId Prototype;
    [DataField(required: true)] public LocId Text;
    [DataField] public int MinCount = 1;
    [DataField] public int MaxCount = 2;
}

public enum Wh40kQuestRepeat : byte { Once, Weekly, Daily }
public enum Wh40kQuestTimerUntil : byte { ObjectivesComplete, TurnIn }
public enum Wh40kQuestFailureType : byte { TargetLost }
public enum Wh40kQuestVisibility : byte { Shared, OwnerOnly }
public enum Wh40kQuestObjectiveType : byte { Interact, ReachArea, Defeat, Deliver, DungeonBossDefeated, Dispose, Mop, Capture, Heal, TalkTo, HaulToPallet, Surgery, DeliverReagent, CraftDeliver, RepairConduit, StoryObjective, ForensicScan, SellCargoValue, HealDamageTotal, DefeatHostileMonsters, DeliverDynamicItems, CollectTrash }
public enum Wh40kQuestCredit : byte { OwnerKillOrAssist, PartyParticipants }
[Serializable, NetSerializable]
public enum Wh40kQuestRewardType : byte { Experience, Item, Currency }
