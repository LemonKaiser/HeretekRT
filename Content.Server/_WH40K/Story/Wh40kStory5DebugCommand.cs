using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 5 (Maris cargo report + Sera Holt medical quests).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory5DebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";
    private const string SeraMemoryKey = "footfall_sera_holt_story";
    private const string ReportCargoId = "Wh40kAct1ReportCargoToMaris";
    private const string MeetMedicalId = "Wh40kAct1MeetMedical";
    private const string Q1Id = "Wh40kAct1MedQ1";
    private const string Q2Id = "Wh40kAct1MedQ2";
    private const string Q3Id = "Wh40kAct1MedQ3";
    private const string CargoPaperProto = "Wh40kQuestCargoReferencePaper";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory5";
    public string Description => "Test Part 5 (Maris cargo report, Sera Holt medbay quests).";
    public string Help => "Usage: wh40kstory5 <maris|reset|q1|q2|q3>";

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
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(ReportCargoId));
                papers.GiveStoryPaper(session.UserId, mob, new EntProtoId(CargoPaperProto), ReportCargoId, "wh40k-act1-khres-paper-content");
                shell.WriteLine($"Part 5: granted {ReportCargoId} and Khres Van's reference paper.");
                break;
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, SeraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Medical", "Chemistry"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(MeetMedicalId));
                shell.WriteLine("Part 5 reset: Sera memory cleared, Medical/Chemistry access ensured, MeetMedical granted.");
                break;
            case "q1":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, SeraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Medical", "Chemistry"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q1Id));
                shell.WriteLine($"Part 5: granted {Q1Id}.");
                break;
            case "q2":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, SeraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Medical", "Chemistry"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q2Id));
                shell.WriteLine($"Part 5: granted {Q2Id}.");
                break;
            case "q3":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, SeraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Medical", "Chemistry"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q3Id));
                shell.WriteLine($"Part 5: granted {Q3Id}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
