using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 4 (Maris janitor report + Khres Van cargo quests + Fizzo delivery).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory4DebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";
    private const string KhresMemoryKey = "footfall_khres_van_story";
    private const string ReportJanitorId = "Wh40kAct1ReportJanitorToMaris";
    private const string MeetCargoId = "Wh40kAct1MeetCargo";
    private const string Q1Id = "Wh40kAct1CargoQ1";
    private const string Q2Id = "Wh40kAct1CargoQ2";
    private const string Q3Id = "Wh40kAct1CargoQ3";
    private const string JanitorPaperProto = "Wh40kQuestJanitorReferencePaper";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory4";
    public string Description => "Test Part 4 (Maris report, Khres Van cargo quests, Fizzo delivery).";
    public string Help => "Usage: wh40kstory4 <maris|reset|q1|q2|q3>";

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
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(ReportJanitorId));
                papers.GiveStoryPaper(session.UserId, mob, new EntProtoId(JanitorPaperProto), ReportJanitorId, "wh40k-act1-garren-paper-content");
                shell.WriteLine($"Part 4: granted {ReportJanitorId} and Garren's reference paper.");
                break;
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhresMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Cargo"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(MeetCargoId));
                shell.WriteLine("Part 4 reset: Khres memory cleared, Cargo access ensured, MeetCargo granted.");
                break;
            case "q1":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhresMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Cargo"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q1Id));
                shell.WriteLine($"Part 4: granted {Q1Id}.");
                break;
            case "q2":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhresMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Cargo"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q2Id));
                shell.WriteLine($"Part 4: granted {Q2Id}.");
                break;
            case "q3":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, KhresMemoryKey);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, ["Cargo"]);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(Q3Id));
                shell.WriteLine($"Part 4: granted {Q3Id}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
