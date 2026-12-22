using Content.Server._NF.Bank;
using Content.Server._WH40K.Dialogue;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Debug command for replaying Part 2 (Maris Veyra) in both the debt and speedrun branches.
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class Wh40kStoryDebugCommand : IConsoleCommand
{
    private const string MarisMemoryKey = "footfall_maris_veyra_story";

    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "wh40kstory2";
    public string Description => "Reset Part 2 (Maris Veyra) story state and test debt/speedrun branches.";
    public string Help => "Usage: wh40kstory2 <reset|speedrun|debt <amount>>";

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

        var bank = _entityManager.System<BankSystem>();
        var dialogue = _entityManager.System<DialogueSystem>();
        var storyAccess = _entityManager.System<Wh40kStoryAccessSystem>();

        switch (args[0].ToLowerInvariant())
        {
            case "reset":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MarisMemoryKey);
                await storyAccess.ResetGlobalStoryForDebugAsync(session.UserId);
                bank.TrySetBankBalance(mob, -100_000);
                shell.WriteLine("Part 2 reset: Maris intro cleared, global story cleared, balance set to -100000.");
                break;
            case "speedrun":
                await dialogue.ResetPersistentMemoryAsync(session.UserId, MarisMemoryKey);
                await storyAccess.ResetGlobalStoryForDebugAsync(session.UserId);
                bank.TrySetBankBalance(mob, 0);
                shell.WriteLine("Part 2 speedrun ready: Maris intro cleared, global story cleared, balance set to 0.");
                break;
            case "debt":
                if (args.Length < 2 || !int.TryParse(args[1], out var amount))
                {
                    shell.WriteError("Usage: wh40kstory2 debt <integer>");
                    return;
                }

                if (!bank.TrySetBankBalance(mob, amount))
                {
                    shell.WriteError("Failed to update bank balance.");
                    return;
                }

                shell.WriteLine($"Bank balance set to {amount}.");
                break;
            default:
                shell.WriteLine(Help);
                break;
        }
    }
}
