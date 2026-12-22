using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Quests;

[Serializable, NetSerializable]
public sealed partial class Wh40kQuestWorkEvent : DoAfterEvent
{
    public Guid WorkId { get; set; }
    public override DoAfterEvent Clone() => this;
}

[Serializable, NetSerializable]
public sealed partial class Wh40kQuestConduitStepDoAfterEvent : SimpleDoAfterEvent
{
    public int ExpectedStage;
}
