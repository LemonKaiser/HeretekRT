using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Quests;
using Content.Server.Administration;
using Content.Shared._WH40K.Quests;
using Content.Shared._WH40K.Story;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for testing Part 8 (Maris Veyra finale, 100% debt wipe, Aquila voucher, and daily quests).
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStory8DebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";
    private const string ReportSecId = "Wh40kAct1ReportSecurityToMaris";
    private const string SecPaperProto = "Wh40kQuestSecurityReferencePaper";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory8";
    public string Description => "Test Part 8 (Maris Veyra finale, daily unlock, daily cooldown reset).";
    public string Help => "Usage: wh40kstory8 <finale|unlock|clearcd>";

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
            case "finale":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MarisMemoryKey);
                await dialogue.SetPersistentFlagAsync(session.UserId, MarisMemoryKey, "wh40k_act1_maris_intro_done", true);
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, Wh40kStoryProgression.AllDepartmentAccesses);
                await quests.GrantSystemQuestAsync(session.UserId, new ProtoId<Wh40kQuestPrototype>(ReportSecId));
                papers.GiveStoryPaper(session.UserId, mob, new EntProtoId(SecPaperProto), ReportSecId,
                    "wh40k-act1-murochka-paper-content", "stamp-component-stamped-name-hos", "#cc0000", "paper_stamp-hos");
                shell.WriteLine($"Part 8: granted {ReportSecId} and Murochka's HoS-stamped paper.");
                break;
            case "unlock":
                await storyAccess.GrantPersistentAccessesAsync(session.UserId, mob, Wh40kStoryProgression.AllDepartmentAccesses);
                await storyAccess.SetGlobalFlagAsync(session.UserId, Wh40kStoryProgression.StoryCompletedFlag, true);
                shell.WriteLine("Part 8: granted all 7 persistent accesses and set wh40k_act1_story_completed.");
                break;
            case "clearcd":
                await quests.ClearDailyCooldownsForDebugAsync(session.UserId);
                shell.WriteLine("Part 8: cleared daily quest cooldowns.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
