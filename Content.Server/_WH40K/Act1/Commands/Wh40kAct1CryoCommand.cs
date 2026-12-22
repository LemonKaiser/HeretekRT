using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._WH40K.Act1.Commands;

/// <summary>
/// Admin/debug shortcut to replay the Footfall cryo awakening cutscene without modifying Act I progress or inventory.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class Wh40kAct1CryoCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;

    public string Command => "wh40kact1cryo";
    public string Description => "Проигрывает сцену пробуждения в стазисе Футфола без сброса прогресса Акта I.";
    public string Help => "wh40kact1cryo";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 0)
        {
            shell.WriteError(Help);
            return;
        }

        if (shell.Player == null)
        {
            shell.WriteError("Эту команду нужно запускать от имени игрока.");
            return;
        }

        if (_entities.System<Act1PrologueSystem>().TryStartDebugCryoAwakening(shell.Player, out var message))
            shell.WriteLine(message);
        else
            shell.WriteError(message);
    }
}
