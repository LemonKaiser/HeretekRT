namespace Content.Server._WH40K.Act1;

/// <summary>
/// Identifies the one temporal echo belonging to a private Act I instance.
/// </summary>
[RegisterComponent, Access(typeof(Act1PrologueSystem))]
public sealed partial class Act1EchoComponent : Component;

/// <summary>
/// Identifies Father Declan inside a private Act I cryo awakening room.
/// </summary>
[RegisterComponent, Access(typeof(Act1PrologueSystem))]
public sealed partial class Act1CryoPriestComponent : Component;
