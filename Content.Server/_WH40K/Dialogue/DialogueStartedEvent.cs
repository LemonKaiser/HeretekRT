using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.Server._WH40K.Dialogue;

/// <summary>
/// Raised when a player successfully opens a dialogue session with an interactable NPC or object.
/// </summary>
public sealed class DialogueStartedEvent(NetUserId userId, EntityUid initiator, EntityUid target, string dialogueId) : EntityEventArgs
{
    public NetUserId UserId { get; } = userId;
    public EntityUid Initiator { get; } = initiator;
    public EntityUid Target { get; } = target;
    public string DialogueId { get; } = dialogueId;
}
