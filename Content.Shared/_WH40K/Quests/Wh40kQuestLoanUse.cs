using Robust.Shared.GameStates;

namespace Content.Shared._WH40K.Quests;

[RegisterComponent, NetworkedComponent]
public sealed partial class Wh40kQuestLoanMarkerComponent : Component
{
}

[RegisterComponent, NetworkedComponent]
public sealed partial class Wh40kQuestLatheMarkerComponent : Component
{
}

public enum Wh40kQuestLoanUse
{
    Interact,
    Cuff,
    Heal,
    Mop,
    DeliverParcel,
    Utility,
    CollectTrash,
    Melee,
}

[ByRefEvent]
public record struct Wh40kQuestLoanUseAttemptEvent(EntityUid User, EntityUid Target, Wh40kQuestLoanUse Use)
{
    public bool Allowed = false;

    public static bool Check(IEntityManager entityManager, EntityUid item, EntityUid user, EntityUid target, Wh40kQuestLoanUse use)
    {
        if (!entityManager.HasComponent<Wh40kQuestLoanMarkerComponent>(item))
            return true;

        var ev = new Wh40kQuestLoanUseAttemptEvent(user, target, use);
        entityManager.EventBus.RaiseLocalEvent(item, ref ev, true);
        return ev.Allowed;
    }
}
