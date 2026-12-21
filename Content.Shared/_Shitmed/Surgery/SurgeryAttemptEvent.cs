namespace Content.Shared._Shitmed.Medical.Surgery;

[ByRefEvent]
public record struct SurgeryAttemptEvent(EntityUid User, EntityUid Target, bool Cancelled = false);
