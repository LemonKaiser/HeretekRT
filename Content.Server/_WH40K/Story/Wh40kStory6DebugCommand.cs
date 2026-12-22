using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 6 (Maris medbay report + Omicron-7 Khepra engineering quests).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory6DebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";
    private const string KhepraMemoryKey = "footfall_omicron_khepra_story";
    private const string ReportMedicalId = "Wh40kAct1ReportMedicalToMaris";
    private const string MeetEngId = "Wh40kAct1MeetEngineering";
    private const string Q1Id = "Wh40kAct1EngQ1";
    private const string Q2Id = "Wh40kAct1EngQ2";
    private const string Q3Id = "Wh40kAct1EngQ3";
    private const string MedicalPaperProto = "Wh40kQuestMedicalReferencePaper";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory6";
    public string Description => "Test Part 6 (Maris medbay report, Omicron-7 Khepra engineering quests).";
    public string Help => "Usage: wh40kstory6 <maris|reset|q1|q2|q3>";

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
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(ReportMedicalId));
                papers.GiveStoryPaper(session.UserId, mob, new EntProtoId(MedicalPaperProto), ReportMedicalId,
                    "wh40k-act1-sera-paper-content", "stamp-component-stamped-name-cmo", "#33ccff", "paper_stamp-cmo");
                shell.WriteLine($"Part 6: granted {ReportMedicalId} and Sera Holt's CMO-stamped paper.");
                break;
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhepraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Engineering", "Atmospherics"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(MeetEngId));
                shell.WriteLine("Part 6 reset: Khepra memory cleared, Engineering/Atmospherics access ensured, MeetEngineering granted.");
                break;
            case "q1":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhepraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Engineering", "Atmospherics"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q1Id));
                shell.WriteLine($"Part 6: granted {Q1Id}.");
                break;
            case "q2":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhepraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Engineering", "Atmospherics"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q2Id));
                shell.WriteLine($"Part 6: granted {Q2Id}.");
                break;
            case "q3":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhepraMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Engineering", "Atmospherics"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q3Id));
                shell.WriteLine($"Part 6: granted {Q3Id}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
