using System.Linq;
using System.Numerics;
using Content.Client._WH40K.UserInterface;
using Content.Client.UserInterface.Controls;
using Content.Shared._WH40K.Quests;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._WH40K.Quests;

internal sealed partial class Wh40kQuestJournalWindow : DefaultWindow
{
    [Dependency] private ILocalizationManager _loc = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const int ArchiveBatch = 24;
    private static readonly Color CompleteColor = Color.FromHex("#99D5A9");
    private static readonly Color UrgentColor = Color.FromHex("#FF927D");
    private static readonly StyleBox SelectedRow = Wh40kInterfaceTheme.Surface("#2A2116", "#C6A466", 8, 5);
    private readonly ScrollContainer _listScroll = new() { MinWidth = 235, HScrollEnabled = false, VerticalExpand = true };
    private readonly ScrollContainer _detailScroll = new() { HScrollEnabled = false, HorizontalExpand = true, VerticalExpand = true };
    private readonly Button _activeTab = new();
    private readonly Button _archiveTab = new();
    private readonly BoxContainer _entries = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5 };
    private readonly BoxContainer _details = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
    private readonly BoxContainer _footer = new() { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
    private readonly IReadOnlyDictionary<Wh40kQuestCategory, OwnedTexture> _glyphs;
    private readonly Wh40kQuestClientView _view;
    private Guid? _selected;
    private bool _archive;
    private int _archiveLimit = ArchiveBatch;
    private RichTextLabel? _deadlineLabel;
    private DateTime? _selectedDeadline;
    private long _displayedSeconds = -1;
    private (Guid? Attempt, bool CanTrack, bool CanAbandon, bool IsTracked) _footerKey;

    public event Action<Guid>? TrackPressed;
    public event Action<Guid>? AbandonPressed;

    public Wh40kQuestJournalWindow(
        Wh40kQuestClientView view,
        IReadOnlyDictionary<Wh40kQuestCategory, OwnedTexture> glyphs)
    {
        IoCManager.InjectDependencies(this);
        _glyphs = glyphs;
        _view = view;
        Title = _loc.GetString("wh40k-quest-journal");
        MinSize = new(650, 400);
        var tabs = new BoxContainer { SeparationOverride = 6 };
        _activeTab.OnPressed += _ => ShowArchive(false);
        _archiveTab.OnPressed += _ => ShowArchive(true);
        tabs.AddChild(_activeTab);
        tabs.AddChild(_archiveTab);

        _listScroll.AddChild(_entries);
        _detailScroll.AddChild(_details);
        var rightColumn = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        rightColumn.AddChild(_detailScroll);
        rightColumn.AddChild(_footer);

        var columns = new BoxContainer { SeparationOverride = 14, VerticalExpand = true };
        columns.AddChild(_listScroll);
        columns.AddChild(rightColumn);
        var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 10 };
        content.AddChild(tabs);
        content.AddChild(columns);
        Contents.AddChild(content);
        // Never carry a partially confirmed abandonment across window closes.
        OnClose += () => _footerKey = default;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        UpdateDeadlineLabel();
    }

    private void ShowArchive(bool archive)
    {
        _archive = archive;
        _archiveLimit = ArchiveBatch;
        _listScroll.VScroll = _listScroll.VScrollTarget = 0;
        _selected = null;
        Refresh();
    }

    public void Refresh()
    {
        var visible = _view.GetRows(_archive, _archiveLimit, out var activeCount);
        var archiveCount = _view.Count - activeCount;
        _activeTab.Text = $"{_loc.GetString("wh40k-quest-active-tab")} ({activeCount})";
        _archiveTab.Text = $"{_loc.GetString("wh40k-quest-archive-tab")} ({archiveCount})";
        _activeTab.Disabled = !_archive;
        _archiveTab.Disabled = _archive;
        _entries.RemoveAllChildren();
        var selected = visible.FirstOrDefault(entry => entry.Attempt == _selected)
            ?? visible.FirstOrDefault(entry => entry.Attempt == _view.Tracked)
            ?? visible.FirstOrDefault();
        if (_selected != selected?.Attempt)
            _detailScroll.VScroll = _detailScroll.VScrollTarget = 0;
        _selected = selected?.Attempt;
        foreach (var entry in visible)
        {
            var button = new ContainerButton { Disabled = entry.Attempt == _selected };
            button.AddStyleClass(ContainerButton.StyleClassButton);
            if (button.Disabled)
                button.StyleBoxOverride = SelectedRow;
            var row = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                MouseFilter = MouseFilterMode.Ignore,
            };
            var title = new RichTextLabel { MouseFilter = MouseFilterMode.Ignore };
            title.SetMessage(TitleFor(entry));
            row.AddChild(title);
            if (_archive || entry.Attempt == _view.Tracked || entry.Status == Wh40kQuestStatus.ReadyToTurnIn)
            {
                var status = new RichTextLabel { MouseFilter = MouseFilterMode.Ignore };
                status.SetMessage(StatusFor(entry), Wh40kInterfaceTheme.Gold);
                row.AddChild(status);
            }
            button.AddChild(row);
            button.OnPressed += _ =>
            {
                _selected = entry.Attempt;
                _detailScroll.VScroll = _detailScroll.VScrollTarget = 0;
                Refresh();
            };
            _entries.AddChild(button);
        }
        if (_archive && archiveCount > _archiveLimit)
        {
            var more = new Button { Text = _loc.GetString("wh40k-quest-older") };
            more.OnPressed += _ =>
            {
                _archiveLimit += ArchiveBatch;
                Refresh();
            };
            _entries.AddChild(more);
        }
        RefreshDetails(selected);
    }

    private string TitleFor(Wh40kQuestJournalEntry entry)
        => _loc.TryGetString(entry.Title, out var title) ? title : entry.Title;

    private string StatusFor(Wh40kQuestJournalEntry entry)
    {
        var status = _loc.GetString($"wh40k-quest-status-{entry.Status.ToString().ToLowerInvariant()}");
        return _view.Tracked == entry.Attempt ? $"{status} · {_loc.GetString("wh40k-quest-tracked")}" : status;
    }

    private void RefreshDetails(Wh40kQuestJournalEntry? entry)
    {
        _details.RemoveAllChildren();
        _deadlineLabel = null;
        _selectedDeadline = null;
        _displayedSeconds = -1;

        if (entry == null)
        {
            _footer.RemoveAllChildren();
            _footerKey = default;
            AddText(_loc.GetString("wh40k-quest-empty"));
            return;
        }

        var header = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
        };
        if (_glyphs.TryGetValue(entry.Category, out var glyph))
        {
            header.AddChild(new TextureRect
            {
                Texture = glyph,
                TextureScale = Vector2.One,
                VerticalAlignment = VAlignment.Center,
            });
        }
        var titleLabel = new RichTextLabel { VerticalAlignment = VAlignment.Center, HorizontalExpand = true };
        titleLabel.SetMessage(TitleFor(entry), Wh40kInterfaceTheme.Gold);
        header.AddChild(titleLabel);
        _details.AddChild(header);

        AddText(StatusFor(entry), entry.Status == Wh40kQuestStatus.ReadyToTurnIn ? CompleteColor : null);
        if (entry.Outcome is { } outcome && _loc.TryGetString($"wh40k-quest-outcome-{outcome}", out var explanation))
            AddText(explanation);
        if (entry.Status == Wh40kQuestStatus.ReadyToTurnIn)
        {
            foreach (var receiver in entry.Receivers)
                AddText(_loc.GetString("wh40k-quest-report-to", ("receiver", _loc.GetString(receiver))), Wh40kInterfaceTheme.Gold);
        }
        if (entry.Deadline is { } deadline && Wh40kQuestClientView.IsActive(entry))
        {
            _selectedDeadline = deadline;
            _deadlineLabel = new RichTextLabel();
            _details.AddChild(_deadlineLabel);
            UpdateDeadlineLabel();
        }
        if (entry.Summary.Length > 0)
            AddText(_loc.GetString(entry.Summary));
        if (entry.Location is { } location)
            AddText(_loc.GetString(location));
        if (entry.Status == Wh40kQuestStatus.Active)
        {
            foreach (var receiver in entry.Receivers)
                AddText(_loc.GetString(receiver));
        }
        if (entry.Objectives.Count > 0)
            AddText(_loc.GetString("wh40k-quest-objectives"), Wh40kInterfaceTheme.Gold);
        foreach (var objective in entry.Objectives)
        {
            var text = objective.Deliver && entry.Status != Wh40kQuestStatus.Completed
                ? $"{_loc.GetString(objective.Text)} (×{objective.Count})"
                : $"{_loc.GetString(objective.Text)} ({objective.Progress}/{objective.Count})";
            var complete = objective.Progress >= objective.Count;
            AddText(text, complete ? CompleteColor : null);
            if (entry.Status == Wh40kQuestStatus.Active && !objective.Deliver && objective.Count > 1 && !complete)
            {
                _details.AddChild(new ProgressBar
                {
                    HorizontalExpand = true,
                    SetHeight = 6,
                    MaxValue = objective.Count,
                    Value = objective.Progress,
                });
            }
        }
        if (entry.Rewards.Count > 0)
            AddText(_loc.GetString("wh40k-quest-rewards"), Wh40kInterfaceTheme.Gold);
        foreach (var reward in entry.Rewards)
        {
            switch (reward.Type)
            {
                case Wh40kQuestRewardType.Item:
                    if (reward.Item is { } item && _prototypes.TryIndex<EntityPrototype>(item, out var prototype))
                        AddText($"{prototype.Name} ×{reward.Amount}");
                    break;
                case Wh40kQuestRewardType.Currency:
                    AddText(_loc.GetString("wh40k-quest-currency", ("amount", reward.Amount)));
                    break;
                case Wh40kQuestRewardType.Experience:
                    AddText(_loc.GetString("wh40k-quest-experience", ("amount", reward.Amount)));
                    break;
            }
        }
        if (entry.RewardPending)
            AddText(_loc.GetString("wh40k-quest-reward-pending"));

        var newFooterKey = (entry.Attempt, entry.CanTrack, entry.CanAbandon, _view.Tracked == entry.Attempt);
        if (newFooterKey == _footerKey)
            return;

        _footerKey = newFooterKey;
        _footer.RemoveAllChildren();
        if (entry.CanTrack)
        {
            var track = new Button { Text = _loc.GetString(_view.Tracked == entry.Attempt ? "wh40k-quest-untrack" : "wh40k-quest-track") };
            track.OnPressed += _ => TrackPressed?.Invoke(entry.Attempt);
            _footer.AddChild(track);
        }
        if (entry.CanAbandon)
        {
            var abandon = new ConfirmButton
            {
                Text = _loc.GetString("wh40k-quest-abandon"),
                ConfirmationText = _loc.GetString("wh40k-quest-abandon-confirm"),
            };
            abandon.OnPressed += _ => AbandonPressed?.Invoke(entry.Attempt);
            _footer.AddChild(abandon);
        }
    }

    private void UpdateDeadlineLabel()
    {
        if (_deadlineLabel == null || _selectedDeadline is not { } deadline)
            return;

        var seconds = (long) Math.Ceiling(_view.Remaining(deadline, _timing.RealTime).TotalSeconds);
        if (_displayedSeconds == seconds)
            return;
        _displayedSeconds = seconds;
        var remaining = TimeSpan.FromSeconds(seconds);
        var formatted = remaining.TotalHours >= 1
            ? $"{(int) remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Minutes:00}:{remaining.Seconds:00}";
        _deadlineLabel.SetMessage(_loc.GetString("wh40k-quest-deadline", ("time", formatted)),
            seconds <= 60 ? UrgentColor : Wh40kInterfaceTheme.Gold);
    }

    private void AddText(string text, Color? color = null)
    {
        var label = new RichTextLabel();
        label.SetMessage(text, color);
        _details.AddChild(label);
    }
}
