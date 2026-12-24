using System.Linq;
using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Quests;

[Serializable, NetSerializable]
public enum Wh40kQuestStatus : byte
{
    Active,
    ReadyToTurnIn,
    Completed,
    Failed,
    Abandoned,
}

[Serializable, NetSerializable]
public enum Wh40kQuestGuidance : byte { None, Area, Exact }

[Serializable, NetSerializable]
public enum Wh40kQuestOutline : byte { None, Hover, Always }

[Serializable, NetSerializable]
public enum Wh40kQuestConduitVisuals : byte { RepairStage }

[Serializable, NetSerializable]
public enum Wh40kQuestCategory : byte
{
    General,
    Inspection,
    Cleanup,
    Search,
    Delivery,
    Combat,
    Boss,
    Travel,
}

[Serializable, NetSerializable]
public sealed record Wh40kQuestJournalEntry(
    Guid Attempt,
    string Title,
    string Summary,
    Wh40kQuestCategory Category,
    Wh40kQuestStatus Status,
    string? Outcome,
    DateTime? Deadline,
    bool RewardPending,
    bool CanAbandon,
    bool CanTrack,
    string? Location,
    List<string> Receivers,
    List<Wh40kQuestJournalObjective> Objectives,
    List<Wh40kQuestJournalReward> Rewards);

[Serializable, NetSerializable]
public sealed record Wh40kQuestJournalObjective(string Text, int Progress, int Count, bool Deliver);

[Serializable, NetSerializable]
public sealed record Wh40kQuestJournalReward(Wh40kQuestRewardType Type, int Amount, string? Item);

[Serializable, NetSerializable]
public sealed class Wh40kQuestJournalEvent(
    List<Wh40kQuestJournalEntry> entries,
    DateTime? sentUtc = null,
    Guid? trackedAttempt = null) : EntityEventArgs
{
    public List<Wh40kQuestJournalEntry> Entries { get; } = entries;
    public DateTime SentUtc { get; } = sentUtc ?? DateTime.UtcNow;
    public Guid? TrackedAttempt { get; } = trackedAttempt;
}

[Serializable, NetSerializable]
public sealed class Wh40kQuestViewRequestEvent(Guid? trackedAttempt, bool setTracked = false, bool? useRoute = null) : EntityEventArgs
{
    public Guid? TrackedAttempt { get; } = trackedAttempt;
    public bool SetTracked { get; } = setTracked;
    public bool? UseRoute { get; } = useRoute;
}

[Serializable, NetSerializable]
public sealed class Wh40kQuestTargetViewEvent(
    Wh40kQuestGuidanceView? guidance,
    List<Wh40kQuestTargetView> personal,
    List<Wh40kQuestGuidanceView>? guidances = null) : EntityEventArgs
{
    public Wh40kQuestGuidanceView? Guidance { get; } = guidance;
    public List<Wh40kQuestTargetView> Personal { get; } = personal;
    public List<Wh40kQuestGuidanceView>? Guidances { get; } = guidances;
}

[Serializable, NetSerializable]
public enum Wh40kQuestNpcMarkerKind : byte { Available, TurnIn }

[Serializable, NetSerializable]
public readonly record struct Wh40kQuestNpcMarker(NetEntity Npc, Wh40kQuestNpcMarkerKind Kind);

[Serializable, NetSerializable]
public sealed class Wh40kQuestNpcMarkersEvent(NetEntity actor, List<Wh40kQuestNpcMarker> markers) : EntityEventArgs
{
    public NetEntity Actor { get; } = actor;
    public List<Wh40kQuestNpcMarker> Markers { get; } = markers;
}

[Serializable, NetSerializable]
public sealed record Wh40kQuestGuidanceView(
    Guid Id,
    NetCoordinates Coordinates,
    List<Wh40kQuestGuidanceMarker> Markers,
    MapCoordinates? MapPosition = null,
    Wh40kQuestRouteView? Route = null)
{
    public bool Matches(Wh40kQuestGuidanceView? other) => other != null && Id == other.Id &&
        Coordinates.Equals(other.Coordinates) && Nullable.Equals(MapPosition, other.MapPosition) &&
        Markers.SequenceEqual(other.Markers) && Equals(Route, other.Route);
}

[Serializable, NetSerializable]
public sealed record Wh40kQuestRouteView(NetEntity Grid, Vector2[] Points);

[Serializable, NetSerializable]
public readonly record struct Wh40kQuestGuidanceMarker(NetEntity? Entity, Guid? PersonalSlot);

[Serializable, NetSerializable]
public sealed record Wh40kQuestTargetView(Guid Id, NetCoordinates Coordinates, string? Prototype, Wh40kQuestOutline Outline = Wh40kQuestOutline.None);

[Serializable, NetSerializable]
public sealed class Wh40kQuestTargetClickEvent(Guid id) : EntityEventArgs
{
    public Guid Id { get; } = id;
}

[Serializable, NetSerializable]
public sealed class Wh40kQuestAbandonEvent(Guid id) : EntityEventArgs
{
    public Guid Id { get; } = id;
}
