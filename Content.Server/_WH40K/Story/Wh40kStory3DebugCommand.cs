using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 3 (Garren Kell janitor quests).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory3DebugCommand : IConsoleCommand
{
    private const string GarrenMemoryKey = "footfall_garren_kell_story";
    private const string Q1Id = "Wh40kAct1JanitorQ1";
    private const string Q2Id = "Wh40kAct1JanitorQ2";
    private const string Q3Id = "Wh40kAct1JanitorQ3";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory3";
    public string Description => "Reset Part 3 (Garren Kell) or jump directly to Q1/Q2/Q3.";
    public string Help => "Usage: wh40kstory3 <reset|q1|q2|q3>";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { AttachedEntity: { Valid: true } mob } session)
        {
            shell.WriteError("This command must be run by an attached player.");
            return;
        }

        if (args.Length == 0)
        {
            shell.WriteLine(Help);
            return;
        }

        var dialogue = _entityManager.System<DialogueSystem>();
        var quests = _entityManager.System<Wh40kQuestSystem>();
        var storyAccess = _entityManager.System<Wh40kStoryAccessSystem>();

        switch (args[0].ToLowerInvariant())
        {
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, GarrenMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Janitor"]);
                shell.WriteLine("Part 3 reset: Garren Kell memory cleared and Janitor access ensured.");
                break;
            case "q1":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, GarrenMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Janitor"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q1Id));
                shell.WriteLine($"Part 3: granted {Q1Id}.");
                break;
            case "q2":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, GarrenMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Janitor"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q2Id));
                shell.WriteLine($"Part 3: granted {Q2Id}.");
                break;
            case "q3":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, GarrenMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Janitor"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q3Id));
                shell.WriteLine($"Part 3: granted {Q3Id}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
