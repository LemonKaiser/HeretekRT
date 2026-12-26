using Content.Client._WH40K.UserInterface;
using Content.Client.PDA;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._WH40K.Quests;

internal sealed partial class Wh40kQuestBadge : PanelContainer
{
    private readonly Wh40kQuestClientSystem _quests;
    private readonly PdaProgramItem _program;
    private readonly Label _count = new()
    {
        HorizontalAlignment = HAlignment.Center,
        FontColorOverride = PdaTerminalPalette.Screen,
    };

    public Wh40kQuestBadge(Wh40kQuestClientSystem quests, PdaProgramItem program)
    {
        _quests = quests;
        _program = program;
        HorizontalAlignment = HAlignment.Right;
        VerticalAlignment = VAlignment.Top;
        MouseFilter = MouseFilterMode.Ignore;
        Margin = new Thickness(0, 2, 2, 0);
        MinWidth = 17;
        _count.StyleClasses.Add("PdaGadOsAppLabel");
        AddChild(_count);
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _quests.JournalChanged += Refresh;
        Refresh();
    }

    protected override void ExitedTree()
    {
        _quests.JournalChanged -= Refresh;
        base.ExitedTree();
    }

    private void Refresh()
    {
        var (active, ready) = _quests.JournalCounts;
        Visible = active > 0;
        _program.ToolTip = active == 0 ? Loc.GetString("wh40k-quest-journal") :
            Loc.GetString("wh40k-quest-journal-counts", ("active", active), ("ready", ready));
        _count.Text = ready > 0 ? $"{ready}!" : active.ToString();
        PanelOverride = ready > 0
            ? Wh40kInterfaceTheme.Surface("#E1C17E", "#56452D", 3, 0)
            : Wh40kInterfaceTheme.Surface("#88D2A5", "#4B866B", 3, 0);
    }
}
