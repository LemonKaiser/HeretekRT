using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 7 (Maris engineering report + Murochka Hawkins security quests).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory7DebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";
    private const string MurochkaMemoryKey = "footfall_murochka_story";
    private const string ReportEngId = "Wh40kAct1ReportEngineeringToMaris";
    private const string MeetSecId = "Wh40kAct1MeetSecurity";
    private const string Q1Id = "Wh40kAct1SecQ1";
    private const string Q2Id = "Wh40kAct1SecQ2";
    private const string Q3Id = "Wh40kAct1SecQ3";
    private const string EngPaperProto = "Wh40kQuestEngineeringReferencePaper";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory7";
    public string Description => "Test Part 7 (Maris engineering report, Murochka Hawkins security quests).";
    public string Help => "Usage: wh40kstory7 <maris|reset|q1|q2|q3>";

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
        var papers = _entityManager.System<Wh40kStoryPaperSystem>();

        switch (args[0].ToLowerInvariant())
        {
            case "maris":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MarisMemoryKey);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(ReportEngId));
                papers.GiveStoryPaper(session.UserId, mob, new EntProtoId(EngPaperProto), ReportEngId,
                    "wh40k-act1-khepra-paper-content", "stamp-component-stamped-name-ce", "#c69b17", "paper_stamp-ce");
                shell.WriteLine($"Part 7: granted {ReportEngId} and Khepra's CE-stamped paper.");
                break;
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MurochkaMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Security"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(MeetSecId));
                shell.WriteLine("Part 7 reset: Murochka memory cleared, Security access ensured, MeetSecurity granted.");
                break;
            case "q1":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MurochkaMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Security"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q1Id));
                shell.WriteLine($"Part 7: granted {Q1Id}.");
                break;
            case "q2":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MurochkaMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Security"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q2Id));
                shell.WriteLine($"Part 7: granted {Q2Id}.");
                break;
            case "q3":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MurochkaMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Security"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q3Id));
                shell.WriteLine($"Part 7: granted {Q3Id}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
