namespace Content.Shared.Disposal.Unit.Events;

[ByRefEvent]
public record struct DisposalInsertAttemptEvent(EntityUid Disposal, EntityUid? User, bool Cancelled = false);
