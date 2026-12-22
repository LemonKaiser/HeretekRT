using System.Linq;
using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Dialogue.Components;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.Quests;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    private const float QuestNpcMarkerRange = 12f;

    [Dependency] private EntityLookupSystem _questNpcLookup = default!;
    [Dependency] private DialogueSystem _questDialogue = default!;

    private HashSet<string>? _questNpcRoles;

    private void UpdateNpcMarkers(NetUserId user, ICommonSession session, EntityUid actor, QuestAccount account)
    {
        _questNpcRoles ??= _prototypes.EnumeratePrototypes<Wh40kQuestPrototype>()
            .SelectMany(quest => quest.TurnIn.Receivers
                .Prepend(quest.Issuer)
                .Concat(quest.Stages.SelectMany(stage => stage.Objectives)
                    .Where(goal => goal.Type == Wh40kQuestObjectiveType.TalkTo && !string.IsNullOrWhiteSpace(goal.Target))
                    .Select(goal => goal.Target!)))
            .ToHashSet(StringComparer.Ordinal);

        var markers = new List<Wh40kQuestNpcMarker>();
        var origin = _transform.GetMapCoordinates(actor);
        foreach (var (npc, dialogue) in _questNpcLookup.GetEntitiesInRange<DialogueInteractableComponent>(origin, QuestNpcMarkerRange))
        {
            if (npc == actor || TerminatingOrDeleted(npc) ||
                !(TryComp(npc, out Wh40kNpcIdentityComponent? identity) && _questNpcRoles.Contains(identity.Anchor.Id) ||
                  TryComp(npc, out Wh40kQuestAnchorComponent? anchor) && _questNpcRoles.Contains(anchor.Id)))
                continue;

            var kind = HasActiveTalkObjective(account, npc)
                ? Wh40kQuestNpcMarkerKind.TurnIn
                : _questDialogue.GetQuestNpcMarker(actor, user, npc, dialogue, this);
            if (kind is { } resolved)
                markers.Add(new Wh40kQuestNpcMarker(GetNetEntity(npc), resolved));
        }

        markers.Sort(static (left, right) => left.Npc.CompareTo(right.Npc));
        if (account.LastNpcMarkers != null && markers.SequenceEqual(account.LastNpcMarkers))
            return;

        account.LastNpcMarkers = markers;
        RaiseNetworkEvent(new Wh40kQuestNpcMarkersEvent(GetNetEntity(actor), markers), session);
    }

    private bool HasActiveTalkObjective(QuestAccount account, EntityUid npc)
    {
        if (account.State is not { } state)
            return false;

        foreach (var attempt in state.Attempts)
        {
            if (attempt.Status != Wh40kQuestStatus.Active || IsExpired(attempt) || !TryStage(attempt, out _, out var stage))
                continue;

            if (stage.Objectives.Any(goal =>
                goal.Type == Wh40kQuestObjectiveType.TalkTo &&
                !string.IsNullOrWhiteSpace(goal.Target) &&
                attempt.Progress.GetValueOrDefault(goal.Id) < goal.Count &&
                MatchesNpc(npc, goal.Target)))
                return true;
        }

        return false;
    }

    internal bool CanShowTurnInMarker(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> quest)
    {
        if (_operations.IsStopping || !CanTurnIn(user, npc, quest))
            return false;

        var attempt = _accounts[user].State!.Attempts.Last(value => value.QuestId == quest.Id && value.IsOpen);
        return TryStage(attempt, out _, out var stage) && GetDeliveryPayments(actor, attempt, stage) != null;
    }
}
