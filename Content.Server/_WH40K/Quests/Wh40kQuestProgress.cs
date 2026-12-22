using Content.Shared._WH40K.Quests;

namespace Content.Server._WH40K.Quests;

public sealed record Wh40kQuestProgress(long Revision, List<Wh40kQuestAttempt> Attempts);

public enum Wh40kQuestExpiryKind : byte
{
    None,
    Deadline,
    Disconnect,
}

public sealed record Wh40kQuestAttempt(Guid Id, string QuestId, int Version, long Period, DateTime AcceptedAt, string StageId)
{
    public Wh40kQuestStatus Status { get; init; }
    public Dictionary<string, int> Progress { get; init; } = new();
    public HashSet<string> Credits { get; init; } = new();
    public Dictionary<string, string> Anchors { get; init; } = new();
    public Dictionary<string, int> Replacements { get; init; } = new();
    public DateTime? Deadline { get; init; }
    public DateTime? DisconnectDeadline { get; init; }
    public Guid? LastServerEpoch { get; init; }
    public DateTime? ClosedAt { get; init; }
    public DateTime? RetryAt { get; init; }
    public string? Outcome { get; init; }
    public string? PacifiedStage { get; init; }
    public List<Wh40kQuestAward> PendingAwards { get; init; } = new();
    public Dictionary<string, int> ObjectiveCounts { get; init; } = new();
    public List<Wh40kQuestRolledDelivery> RolledDeliveries { get; init; } = new();

    public bool IsOpen => Status is Wh40kQuestStatus.Active or Wh40kQuestStatus.ReadyToTurnIn;
}

public sealed record Wh40kQuestRolledDelivery(string GoalId, string PrototypeId, int Count, string TextKey);

public sealed record Wh40kQuestAward(string Id, Wh40kQuestRewardType Type, int Amount, string? Prototype);
