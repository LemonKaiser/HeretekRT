namespace Content.Server._WH40K.Fauna;

/// <summary>Lets a melee NPC fire its innate weapon while pursuing its target.</summary>
[RegisterComponent]
public sealed partial class Wh40kNpcOpportunisticFireComponent : Component
{
    [DataField]
    public float MinimumRange = 3f;

    [DataField]
    public float Range = 8f;
}
