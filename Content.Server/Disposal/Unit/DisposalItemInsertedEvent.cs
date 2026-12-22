namespace Content.Server.Disposal.Unit;

[ByRefEvent]
public readonly record struct DisposalItemInsertedEvent(EntityUid Unit, EntityUid? User);
