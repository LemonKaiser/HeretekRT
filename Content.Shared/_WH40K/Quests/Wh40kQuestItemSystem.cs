using Robust.Shared.GameStates;

namespace Content.Shared._WH40K.Quests;

[RegisterComponent, NetworkedComponent]
public sealed partial class Wh40kQuestItemComponent : Component
{
}

[RegisterComponent, NetworkedComponent]
public sealed partial class Wh40kQuestCollectableTrashComponent : Component
{
}

public sealed partial class Wh40kQuestItemSystem : EntitySystem
{
    public bool ContainsQuestItem(EntityUid uid)
    {
        if (HasComp<Wh40kQuestItemComponent>(uid))
            return true;

        if (!TryComp<TransformComponent>(uid, out var xform))
            return false;

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (ContainsQuestItem(child))
                return true;
        }

        return false;
    }
}
