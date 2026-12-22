using Content.Shared._WH40K.PersistentInventory;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Paper;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Marks a roleplay reference/recommendation paper issued during the Act I story so it is
/// automatically removed when its associated report quest is completed.
/// </summary>
[RegisterComponent]
public sealed partial class Wh40kStoryReferencePaperComponent : Component
{
    [DataField("ownerUserId")]
    public Guid OwnerUserId;

    [DataField("questId")]
    public string QuestId = string.Empty;
}

/// <summary>
/// Issues and cleans up story recommendation papers (Garren Kell's note, etc.).
/// </summary>
public sealed partial class Wh40kStoryPaperSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private Content.Server._WH40K.Localizations.WH40KPlayerCultureManager _culture = default!;

    public EntityUid? GiveStoryPaper(
        NetUserId userId,
        EntityUid mob,
        EntProtoId prototype,
        string questId,
        LocId? contentLocId = null,
        string? stampName = null,
        string? stampColor = null,
        string? stampState = null)
    {
        if (Deleted(mob))
            return null;

        var paper = SpawnAttachedTo(prototype, Transform(mob).Coordinates);
        var marker = EnsureComp<Wh40kStoryReferencePaperComponent>(paper);
        marker.OwnerUserId = userId.UserId;
        marker.QuestId = questId;
        EnsureComp<NoPersistentInventoryComponent>(paper);

        if (TryComp<PaperComponent>(paper, out var paperComp))
        {
            if (contentLocId is { } locId)
                _paper.SetContent((paper, paperComp), _culture.GetPlayerString(mob, locId));

            if (!string.IsNullOrWhiteSpace(stampName))
            {
                var color = stampColor != null && Color.TryFromHex(stampColor, out var parsed)
                    ? parsed
                    : Color.FromHex("#a23e3e");
                _paper.TryStamp((paper, paperComp), new StampDisplayInfo
                {
                    StampedName = stampName,
                    StampedColor = color,
                    Type = StampType.RubberStamp,
                }, stampState ?? "paper_stamp-qm");
            }
        }

        _hands.TryPickupAnyHand(mob, paper, checkActionBlocker: false);
        return paper;
    }

    public void ConsumePapersForQuest(NetUserId userId, string questId)
    {
        if (string.IsNullOrWhiteSpace(questId))
            return;

        var toDelete = new List<EntityUid>();
        var query = EntityQueryEnumerator<Wh40kStoryReferencePaperComponent>();
        while (query.MoveNext(out var uid, out var marker))
        {
            if (marker.OwnerUserId == userId.UserId &&
                string.Equals(marker.QuestId, questId, StringComparison.Ordinal))
            {
                toDelete.Add(uid);
            }
        }

        foreach (var uid in toDelete)
        {
            if (!TerminatingOrDeleted(uid))
                QueueDel(uid);
        }
    }
}
