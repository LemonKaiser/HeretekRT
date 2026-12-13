using System.Linq;
using System.Numerics;
using Content.Client._WH40K.UserInterface;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared._WH40K.SectorMap;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Client._WH40K.Administration.WorldEvents;

public sealed partial class WorldEventsAdminWindow : FancyWindow
{
    private static readonly StyleBox CardStyle = Wh40kInterfaceTheme.Card(10);
    private static readonly StyleBox WhereCardStyle = Wh40kInterfaceTheme.Surface("#231B11", "#C6A466", 10, 8, 5);
    private static readonly StyleBox RowStyle = Wh40kInterfaceTheme.Surface("#1B150F", "#56452D", 8, 6, 4);
    private static readonly StyleBox SelectedRowStyle = Wh40kInterfaceTheme.Surface("#332618", "#E1C17E", 8, 6, 4);

    private WorldEventsAdminEuiState _state = new();
    private WorldEventCatalogItem[] _catalog = [];
    private readonly Dictionary<string, WorldEventCatalogDynamicState> _dynamic = new();
    private readonly Dictionary<string, PanelContainer> _catalogPanels = new();

    private string? _selectedKey;
    private string _renderedInspectorKey = "";
    private int _renderedCatalogRevision = -1;
    private string _catalogListSignature = "";
    private string _inspectorLiveSignature = "";
    private string _liveMonitorSignature = "";
    private string _placesSignature = "";

    private string _systemChoiceSig = "";
    private string _routeChoiceSig = "";
    private string _shuttleChoiceSig = "";
    private string _surfaceChoiceSig = "";
    private string _surfaceChoiceSchedule = "";
    private string _variantChoiceSig = "";

    private bool _pending;
    private int _nextRequest;
    private int _pendingRequest;

    // Top overview
    private readonly Label _globalSummary = new() { ClipText = true, FontColorOverride = Wh40kInterfaceTheme.Gold };
    private readonly Label _directorSummary = new() { ClipText = true, StyleClasses = { StyleNano.StyleClassLabelSubText } };
    private readonly Button _toggleEventsBtn = new() { MinHeight = 28, HorizontalExpand = true };
    private readonly Button _toggleWeatherBtn = new() { MinHeight = 28, HorizontalExpand = true };
    private readonly Button _triggerSchedulerBtn = new() { MinHeight = 28, HorizontalExpand = true };
    private readonly Button _rollActivityBtn = new() { MinHeight = 28, HorizontalExpand = true };
    private readonly Button _refreshBtn = new() { MinHeight = 28 };

    // Left catalog pane
    private readonly LineEdit _search = new();
    private readonly OptionButton _categoryFilter = new() { HorizontalExpand = true };
    private readonly OptionButton _stateFilter = new() { HorizontalExpand = true };
    private readonly Label _catalogCountLabel = new() { ClipText = true, StyleClasses = { StyleNano.StyleClassLabelSubText } };
    private readonly BoxContainer _catalogRows = Vertical(4);

    // Right tabs
    private readonly TabContainer _tabs = new() { HorizontalExpand = true, VerticalExpand = true };

    // Tab 0: Inspector & Controls
    private readonly Label _inspTitle = new() { StyleClasses = { StyleBase.StyleClassLabelHeading }, ClipText = true };
    private readonly Label _inspBadges = new() { ClipText = true };
    private readonly RichTextLabel _inspSummary = new() { HorizontalExpand = true };
    private readonly RichTextLabel _inspWhereText = new() { HorizontalExpand = true };
    private readonly BoxContainer _inspWhereQuickTeleport = new() { SeparationOverride = 6, HorizontalExpand = true };
    private readonly BoxContainer _inspControlFields = Vertical(6);
    private readonly BoxContainer _inspActiveInstances = Vertical(4);
    private readonly GridContainer _inspSettingsGrid = new() { Columns = 2, HorizontalExpand = true };

    // Persistent inspector inputs (never recreated on 1s tick!)
    private readonly OptionButton _ctrlSystem = new() { HorizontalExpand = true };
    private readonly OptionButton _ctrlRoute = new() { HorizontalExpand = true };
    private readonly OptionButton _ctrlShuttle = new() { HorizontalExpand = true };
    private readonly OptionButton _ctrlSurface = new() { HorizontalExpand = true };
    private readonly OptionButton _ctrlVariant = new() { HorizontalExpand = true };
    private readonly OptionButton _ctrlWarpRisk = new() { HorizontalExpand = true };
    private readonly LineEdit _ctrlDuration = new() { HorizontalExpand = true, Text = "1800" };
    private readonly CheckBox _ctrlImmediate = new();

    private readonly List<string> _ctrlSystemIds = new();
    private readonly List<(string From, string To)> _ctrlRoutePairs = new();
    private readonly List<NetEntity> _ctrlShuttleEntities = new();
    private readonly List<(MapId MapId, string SurfaceId)> _ctrlSurfaceTargets = new();
    private readonly List<string> _ctrlVariantValues = new();

    // Tab 1 & Tab 2 containers
    private readonly BoxContainer _liveMonitorRoot = Vertical(10);
    private readonly OptionButton _directorFocusSelect = new() { HorizontalExpand = true };
    private readonly BoxContainer _liveMonitorBody = Vertical(10);
    private readonly BoxContainer _placesBody = Vertical(10);

    // Footer
    private readonly RichTextLabel _footerStatus = new() { HorizontalExpand = true };

    public event Action<WorldEventsAdminRequest>? ActionRequested;

    public WorldEventsAdminWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = T("title");
        var available = Vector2.Max(new Vector2(200), UserInterfaceManager.RootControl.Size - new Vector2(36));
        MinSize = Vector2.Min(new Vector2(1060, 660), available);
        SetSize = Vector2.Min(new Vector2(1340, 840), available);

        var root = Vertical(8);
        root.Margin = new Thickness(12);
        root.VerticalExpand = true;
        ContentsContainer.AddChild(root);

        BuildTopOverview(root);

        var split = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 12,
        };
        root.AddChild(split);

        BuildCatalogPane(split);
        split.AddChild(_tabs);

        BuildInspectorTab();
        BuildLiveMonitorTab();
        BuildPlacesTab();

        _tabs.SetTabTitle(0, T("tab-inspector"));
        _tabs.SetTabTitle(1, T("tab-live"));
        _tabs.SetTabTitle(2, T("tab-places"));
        _tabs.OnTabChanged += _ => RefreshSecondaryTabs();

        root.AddChild(new PanelContainer
        {
            StyleClasses = { "Wh40kWindowFooter" },
            Children = { _footerStatus },
        });

        WireEvents();
        Wh40kInterfaceTheme.ApplyControls(root);
    }

    private void BuildTopOverview(BoxContainer root)
    {
        var card = Card(root);
        card.SeparationOverride = 5;
        card.AddChild(_globalSummary);
        card.AddChild(_directorSummary);

        var bar = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
        _toggleEventsBtn.OnPressed += _ => Send(WorldEventsAdminAction.ToggleEventsEnabled);
        _toggleWeatherBtn.OnPressed += _ => Send(WorldEventsAdminAction.ToggleWeatherSchedule);
        _triggerSchedulerBtn.Text = T("btn-trigger-scheduler");
        _triggerSchedulerBtn.OnPressed += _ => Send(WorldEventsAdminAction.TriggerSchedulerNow);
        _rollActivityBtn.Text = T("btn-roll-activity");
        _rollActivityBtn.OnPressed += _ => Send(WorldEventsAdminAction.RollDirectorActivity);
        _refreshBtn.Text = T("btn-refresh");
        _refreshBtn.OnPressed += _ => Send(WorldEventsAdminAction.Refresh);

        bar.AddChild(_toggleEventsBtn);
        bar.AddChild(_toggleWeatherBtn);
        bar.AddChild(_triggerSchedulerBtn);
        bar.AddChild(_rollActivityBtn);
        bar.AddChild(_refreshBtn);
        card.AddChild(bar);
    }

    private void BuildCatalogPane(BoxContainer split)
    {
        var left = Vertical(6);
        left.VerticalExpand = true;
        split.AddChild(new PanelContainer
        {
            SetWidth = Math.Clamp(SetSize.X * 0.35f, 390, 460),
            VerticalExpand = true,
            PanelOverride = CardStyle,
            Children = { left },
        });

        left.AddChild(Heading(T("catalog-heading")));
        _search.PlaceHolder = T("search-placeholder");
        left.AddChild(_search);

        _categoryFilter.AddItem(T("cat-all"), -1);
        foreach (var cat in Enum.GetValues<WorldEventCategory>())
            _categoryFilter.AddItem(CategoryLabel(cat), (int) cat);
        _categoryFilter.SelectId(-1);
        left.AddChild(_categoryFilter);

        _stateFilter.AddItem(T("filter-all"), 0);
        _stateFilter.AddItem(T("filter-active"), 1);
        _stateFilter.AddItem(T("filter-natural"), 2);
        _stateFilter.AddItem(T("filter-manual"), 3);
        _stateFilter.SelectId(0);
        left.AddChild(_stateFilter);

        left.AddChild(_catalogCountLabel);
        left.AddChild(new ScrollContainer
        {
            VerticalExpand = true,
            HScrollEnabled = false,
            Children = { _catalogRows },
        });
    }

    private void BuildInspectorTab()
    {
        var page = Vertical(10);
        page.Margin = new Thickness(0, 8, 6, 4);
        _tabs.AddChild(new ScrollContainer { HScrollEnabled = false, Children = { page } });

        var headerCard = Card(page);
        headerCard.AddChild(_inspTitle);
        headerCard.AddChild(_inspBadges);
        headerCard.AddChild(_inspSummary);

        var whereCard = Vertical(6);
        page.AddChild(new PanelContainer { PanelOverride = WhereCardStyle, Children = { whereCard } });
        whereCard.AddChild(new Label
        {
            Text = T("section-where"),
            FontColorOverride = Wh40kInterfaceTheme.Gold,
            StyleClasses = { StyleBase.StyleClassLabelHeading },
        });
        whereCard.AddChild(_inspWhereText);
        whereCard.AddChild(_inspWhereQuickTeleport);

        var controlsCard = Card(page, T("section-controls"));
        controlsCard.AddChild(_inspControlFields);
        controlsCard.AddChild(_inspActiveInstances);

        var settingsCard = Card(page, T("section-settings"));
        settingsCard.AddChild(_inspSettingsGrid);

        _ctrlImmediate.Text = T("chk-immediate-arrival");
        foreach (var risk in Enum.GetValues<KoronusWarpRisk>())
            _ctrlWarpRisk.AddItem(T($"risk-{risk.ToString().ToLowerInvariant()}"), (int) risk);
        _ctrlWarpRisk.SelectId((int) KoronusWarpRisk.Dangerous);
    }

    private void WireEvents()
    {
        _search.OnTextChanged += _ => RenderCatalogList(force: true);
        _categoryFilter.OnItemSelected += args =>
        {
            _categoryFilter.SelectId(args.Id);
            RenderCatalogList(force: true);
        };
        _stateFilter.OnItemSelected += args =>
        {
            _stateFilter.SelectId(args.Id);
            RenderCatalogList(force: true);
        };
        _ctrlSystem.OnItemSelected += args => _ctrlSystem.SelectId(args.Id);
        _ctrlRoute.OnItemSelected += args => _ctrlRoute.SelectId(args.Id);
        _ctrlShuttle.OnItemSelected += args => _ctrlShuttle.SelectId(args.Id);
        _ctrlSurface.OnItemSelected += args => _ctrlSurface.SelectId(args.Id);
        _ctrlVariant.OnItemSelected += args => _ctrlVariant.SelectId(args.Id);
        _ctrlWarpRisk.OnItemSelected += args => _ctrlWarpRisk.SelectId(args.Id);
        _directorFocusSelect.OnItemSelected += args => _directorFocusSelect.SelectId(args.Id);
    }

    public void Apply(WorldEventsAdminEuiState state)
    {
        _state = state;
        _pending = _pending && state.CompletedRequest < _pendingRequest;

        if (state.Catalog != null)
        {
            _catalog = state.Catalog;
            _renderedCatalogRevision = state.CatalogRevision;
            _renderedInspectorKey = "";
            _placesSignature = "";
            if (_selectedKey == null || _catalog.All(c => c.Key != _selectedKey))
                _selectedKey = _catalog.FirstOrDefault()?.Key;
        }

        _dynamic.Clear();
        foreach (var dyn in state.DynamicStates)
            _dynamic[dyn.Key] = dyn;

        UpdateOverviewBar();
        RenderCatalogList(force: state.Catalog != null);
        RenderInspector();
        RefreshSecondaryTabs();
        UpdateFooter();
    }

    private void UpdateOverviewBar()
    {
        var totalActive = _state.ActiveActivities.Length +
                          _state.Shuttles.Count(s => s.ActiveIncident != KoronusWarpIncident.None) +
                          _state.Arrivals.Count(a => a.ActiveOrIncoming) +
                          _state.ActiveBosses.Count(boss => !boss.Dead) +
                          _state.ChaosDungeon.Instances.Length +
                          _state.SurfaceWeathers.Count(w => w.CurrentWeather != "-");

        var mode = _state.IsKoronusRound ? T("mode-koronus") : T("mode-standard");
        _globalSummary.Text = T("overview-top",
            ("mode", mode),
            ("time", _state.RoundDurationText),
            ("active", totalActive));

        if (_state.Director.Active)
        {
            _directorSummary.Text = T("overview-director-active",
                ("day", _state.Director.DayIndex + 1),
                ("focus", _state.Director.DayFocus.ToString()),
                ("active", _state.Director.ActiveCount),
                ("max", _state.Director.MaxActive),
                ("next", FormatSeconds(_state.Director.NextSpawnSeconds)),
                ("leases", _state.Director.Leases),
                ("entities", _state.Director.OwnedEntities + _state.Director.OwnedGrids + _state.Director.OwnedNpcs));
        }
        else
        {
            _directorSummary.Text = T("overview-director-inactive");
        }

        _toggleEventsBtn.Text = T(_state.EventsEnabled ? "btn-events-on" : "btn-events-off");
        _toggleWeatherBtn.Text = T(_state.WeatherScheduleEnabled ? "btn-weather-on" : "btn-weather-off");

        var busy = _pending || _state.Busy || _state.Epoch == 0;
        _toggleEventsBtn.Disabled = busy || !Can(WorldEventsAdminAction.ToggleEventsEnabled);
        _toggleWeatherBtn.Disabled = busy || !Can(WorldEventsAdminAction.ToggleWeatherSchedule);
        _triggerSchedulerBtn.Disabled = busy || !_state.EventsEnabled || !Can(WorldEventsAdminAction.TriggerSchedulerNow);
        _rollActivityBtn.Disabled = busy || !_state.Director.Active || _state.Director.ActiveCount >= _state.Director.MaxActive ||
                                    !Can(WorldEventsAdminAction.RollDirectorActivity);
        _refreshBtn.Disabled = busy;
    }

    private void RenderCatalogList(bool force)
    {
        var query = _search.Text.Trim();
        var catId = _categoryFilter.SelectedId;
        var stateFilter = _stateFilter.SelectedId;

        var filtered = _catalog.Where(item =>
        {
            if (catId >= 0 && (int) item.Category != catId)
                return false;

            _dynamic.TryGetValue(item.Key, out var dyn);
            var activeCount = dyn?.ActiveCount ?? 0;
            if (stateFilter == 1 && activeCount <= 0)
                return false;
            if (stateFilter == 2 && !item.NaturalInCurrentMode)
                return false;
            if (stateFilter == 3 && item.NaturalInCurrentMode)
                return false;

            if (query.Length == 0)
                return true;

            return item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                   item.PrototypeId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                   item.WhereShort.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                   item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        var totalLive = _dynamic.Values.Sum(d => d.ActiveCount);
        _catalogCountLabel.Text = T("catalog-count",
            ("shown", filtered.Count),
            ("total", _catalog.Length),
            ("live", totalLive));

        var sig = string.Join("|", filtered.Select(f =>
        {
            _dynamic.TryGetValue(f.Key, out var d);
            return $"{f.Key}:{d?.ActiveCount ?? 0}:{d?.EffectiveWeight ?? 0}:{d?.CooldownSecondsLeft > 0}";
        }));

        if (!force && sig == _catalogListSignature)
        {
            UpdateCatalogSelectionStyles();
            return;
        }

        _catalogListSignature = sig;
        _catalogRows.RemoveAllChildren();
        _catalogPanels.Clear();

        if (_selectedKey == null || filtered.All(f => f.Key != _selectedKey))
        {
            if (filtered.Count > 0 && _selectedKey == null)
                _selectedKey = filtered[0].Key;
        }

        foreach (var item in filtered)
        {
            _dynamic.TryGetValue(item.Key, out var dyn);
            var activeCount = dyn?.ActiveCount ?? 0;

            var cardBody = Vertical(2);
            var topRow = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
            topRow.AddChild(new Label
            {
                Text = $"[{CategoryShortBadge(item.Category)}]",
                FontColorOverride = CategoryColor(item.Category),
            });
            topRow.AddChild(new Label
            {
                Text = item.Title,
                HorizontalExpand = true,
                ClipText = true,
                FontColorOverride = Wh40kInterfaceTheme.Text,
            });
            if (activeCount > 0)
            {
                topRow.AddChild(new Label
                {
                    Text = $"● LIVE: {activeCount}",
                    FontColorOverride = Color.FromHex("#7FE0A2"),
                });
            }

            cardBody.AddChild(topRow);
            cardBody.AddChild(new Label
            {
                Text = T("row-location", ("location", item.WhereShort)),
                ClipText = true,
                FontColorOverride = Wh40kInterfaceTheme.Gold,
            });

            var metaParts = new List<string> { item.PrototypeId, item.ChanceOrWeightSummary };
            if (dyn is { EffectiveWeight: > 0 } && item.ControlKind == WorldEventControlKind.ActivityTemplate)
                metaParts.Add(T("row-weight", ("weight", dyn.EffectiveWeight)));
            if (dyn is { CooldownSecondsLeft: > 0 })
                metaParts.Add(T("row-cooldown", ("time", FormatSeconds(dyn.CooldownSecondsLeft))));
            if (!item.NaturalInCurrentMode)
                metaParts.Add(T("badge-manual"));

            cardBody.AddChild(new Label
            {
                Text = string.Join("  •  ", metaParts),
                ClipText = true,
                StyleClasses = { StyleNano.StyleClassLabelSubText },
            });

            var btn = new ContainerButton
            {
                HorizontalExpand = true,
                Children = { cardBody },
            };
            var capturedKey = item.Key;
            btn.OnPressed += _ =>
            {
                _selectedKey = capturedKey;
                UpdateCatalogSelectionStyles();
                RenderInspector(forceRebuildControls: true);
                _tabs.CurrentTab = 0;
            };

            var panel = new PanelContainer
            {
                HorizontalExpand = true,
                PanelOverride = item.Key == _selectedKey ? SelectedRowStyle : RowStyle,
                Children = { btn },
            };
            _catalogPanels[item.Key] = panel;
            _catalogRows.AddChild(panel);
        }
    }

    private void UpdateCatalogSelectionStyles()
    {
        foreach (var (key, panel) in _catalogPanels)
            panel.PanelOverride = key == _selectedKey ? SelectedRowStyle : RowStyle;
    }

    private void RenderInspector(bool forceRebuildControls = false)
    {
        var item = _catalog.FirstOrDefault(c => c.Key == _selectedKey);
        if (item == null)
        {
            _inspTitle.Text = T("select-item-prompt");
            _inspBadges.Text = "";
            _inspSummary.SetMessage("", Wh40kInterfaceTheme.Text);
            _inspWhereText.SetMessage("", Wh40kInterfaceTheme.Text);
            _inspWhereQuickTeleport.RemoveAllChildren();
            _inspControlFields.RemoveAllChildren();
            _inspActiveInstances.RemoveAllChildren();
            _inspSettingsGrid.RemoveAllChildren();
            _renderedInspectorKey = "";
            return;
        }

        _dynamic.TryGetValue(item.Key, out var dyn);
        var statusParts = new List<string>
        {
            CategoryLabel(item.Category),
            $"ID: {item.PrototypeId}",
            item.AvailabilityNote,
        };
        if (dyn is { ActiveCount: > 0 })
            statusParts.Add(T("status-active-now", ("count", dyn.ActiveCount)));
        if (dyn is { CooldownSecondsLeft: > 0 })
            statusParts.Add(T("row-cooldown", ("time", FormatSeconds(dyn.CooldownSecondsLeft))));
        if (dyn is { EffectiveWeight: > 0 } && item.ControlKind == WorldEventControlKind.ActivityTemplate)
            statusParts.Add(T("row-weight", ("weight", dyn.EffectiveWeight)));

        _inspBadges.Text = string.Join("   •   ", statusParts);
        _inspBadges.FontColorOverride = dyn is { ActiveCount: > 0 }
            ? Color.FromHex("#7FE0A2")
            : item.NaturalInCurrentMode
                ? Wh40kInterfaceTheme.MutedText
                : Color.FromHex("#E6A96B");

        SyncDynamicDropdowns(item);

        var keyChanged = forceRebuildControls || _renderedInspectorKey != $"{item.Key}:{_renderedCatalogRevision}";
        if (keyChanged)
        {
            _renderedInspectorKey = $"{item.Key}:{_renderedCatalogRevision}";
            _inspTitle.Text = item.Title;
            _inspSummary.SetMessage(item.Summary, Wh40kInterfaceTheme.Text);
            _inspWhereText.SetMessage(item.WhereDetailed, Wh40kInterfaceTheme.Text);
            if (item.DefaultDurationSeconds > 0)
                _ctrlDuration.Text = item.DefaultDurationSeconds.ToString();

            BuildQuickTeleportBar(item);
            BuildContextualControls(item);
            BuildSettingsGrid(item);
            _inspectorLiveSignature = "";
        }

        RenderInspectorActiveInstances(item);
    }

    private void SyncDynamicDropdowns(WorldEventCatalogItem item)
    {
        // 1. Eligible Systems
        var sysChoices = item.EligibleSystems.Length > 0
            ? item.EligibleSystems
            : _state.Systems.Where(s => s.Loaded && s.SystemId != "Footfall").Select(s => s.SystemId).ToArray();
        var sysSig = $"{item.Key}:" + string.Join("|", sysChoices);
        if (sysSig != _systemChoiceSig)
        {
            _systemChoiceSig = sysSig;
            var prev = SelectedSystemId();
            _ctrlSystem.Clear();
            _ctrlSystemIds.Clear();
            if (item.EligibleSystems.Length != 1 && item.ControlKind != WorldEventControlKind.SectorArrival)
            {
                _ctrlSystem.AddItem(T("opt-auto-system"), 0);
                _ctrlSystemIds.Add("");
            }

            foreach (var sysId in sysChoices)
            {
                var label = _state.Systems.FirstOrDefault(s => s.SystemId == sysId)?.Name ?? sysId;
                _ctrlSystem.AddItem(label, _ctrlSystemIds.Count);
                _ctrlSystemIds.Add(sysId);
            }

            var restoreIdx = _ctrlSystemIds.IndexOf(prev);
            if (_ctrlSystemIds.Count > 0)
                _ctrlSystem.SelectId(restoreIdx >= 0 ? restoreIdx : 0);
        }

        // 2. Routes
        var routes = _state.Routes.Where(route => route.ActivityEligible).ToArray();
        var routeSig = "routes:" + string.Join("|", routes.Select(r => $"{r.RouteId}:{r.FromName}:{r.ToName}:{r.Bidirectional}:{r.EffectiveRisk}"));
        if (routeSig != _routeChoiceSig)
        {
            _routeChoiceSig = routeSig;
            var previous = SelectedRoute();
            _ctrlRoute.Clear();
            _ctrlRoutePairs.Clear();
            _ctrlRoute.AddItem(T("opt-auto-route"), 0);
            _ctrlRoutePairs.Add(("", ""));
            foreach (var r in routes)
            {
                _ctrlRoute.AddItem($"{r.FromName} {(r.Bidirectional ? "↔" : "→")} {r.ToName} [{RiskLabel(r.EffectiveRisk)}]", _ctrlRoutePairs.Count);
                _ctrlRoutePairs.Add((r.FromId, r.ToId));
            }
            var previousIndex = _ctrlRoutePairs.IndexOf(previous);
            if (previous != ("", "") && previousIndex < 0)
            {
                _ctrlRoute.AddItem(T("opt-route-unavailable", ("from", previous.From), ("to", previous.To)), _ctrlRoutePairs.Count);
                _ctrlRoutePairs.Add(previous);
                previousIndex = _ctrlRoutePairs.Count - 1;
            }
            _ctrlRoute.SelectId(Math.Max(0, previousIndex));
        }

        // 3. Shuttles
        var shuttleSig = "shuttles:" + string.Join("|", _state.Shuttles.Select(s => $"{s.Shuttle}:{s.Name}:{s.LocationLabel}:{s.InFtl}:{s.InProtectedZone}:{s.LivingCrew}"));
        if (shuttleSig != _shuttleChoiceSig)
        {
            _shuttleChoiceSig = shuttleSig;
            var prevShuttle = SelectedShuttle();
            _ctrlShuttle.Clear();
            _ctrlShuttleEntities.Clear();
            _ctrlShuttle.AddItem(T("opt-shuttle-under-me"), 0);
            _ctrlShuttleEntities.Add(default);
            foreach (var s in _state.Shuttles)
            {
                var flags = new List<string> { s.LocationLabel, T("row-crew", ("count", s.LivingCrew)) };
                if (s.InFtl) flags.Add("FTL");
                if (s.InProtectedZone) flags.Add(T("row-safe-zone"));
                _ctrlShuttle.AddItem($"{s.Name} ({string.Join(", ", flags)})", _ctrlShuttleEntities.Count);
                _ctrlShuttleEntities.Add(s.Shuttle);
            }

            var idx = _ctrlShuttleEntities.IndexOf(prevShuttle);
            if (prevShuttle != default && idx < 0)
            {
                idx = _ctrlShuttleEntities.Count;
                _ctrlShuttle.AddItem(T("opt-shuttle-unavailable"), idx);
                _ctrlShuttleEntities.Add(prevShuttle);
            }
            _ctrlShuttle.SelectId(Math.Max(0, idx));
        }

        // 4. Planet Surfaces
        var surfSig = $"{item.PrototypeId}:" + string.Join("|", _state.SurfaceWeathers.Select(w => $"{w.MapId}:{w.SurfaceId}:{w.ScheduleId}"));
        if (surfSig != _surfaceChoiceSig)
        {
            var previous = _surfaceChoiceSchedule == item.PrototypeId ? SelectedSurface() : (MapId.Nullspace, "");
            _surfaceChoiceSchedule = item.PrototypeId;
            _surfaceChoiceSig = surfSig;
            _ctrlSurface.Clear();
            _ctrlSurfaceTargets.Clear();
            var ordered = _state.SurfaceWeathers
                .OrderByDescending(w => w.ScheduleId == item.PrototypeId)
                .ThenBy(w => w.SurfaceName, StringComparer.Ordinal)
                .ToList();
            foreach (var w in ordered)
            {
                var tag = w.ScheduleId == item.PrototypeId ? "★ " : "";
                _ctrlSurface.AddItem($"{tag}{w.SystemId} / {w.SurfaceName} (Map {w.MapId})", _ctrlSurfaceTargets.Count);
                _ctrlSurfaceTargets.Add((w.MapId, w.SurfaceId));
            }

            var index = _ctrlSurfaceTargets.IndexOf(previous);
            if (previous.Item1 != MapId.Nullspace && index < 0)
            {
                index = _ctrlSurfaceTargets.Count;
                _ctrlSurface.AddItem(T("opt-surface-unavailable"), index);
                _ctrlSurfaceTargets.Add(previous);
            }
            if (_ctrlSurfaceTargets.Count > 0)
                _ctrlSurface.SelectId(Math.Max(0, index));
        }

        // 5. Variants (Arrival maps/groups or Weather IDs)
        var varSig = $"{item.Key}:" + string.Join("|", item.Variants);
        if (varSig != _variantChoiceSig)
        {
            _variantChoiceSig = varSig;
            _ctrlVariant.Clear();
            _ctrlVariantValues.Clear();
            _ctrlVariant.AddItem(T("opt-random-variant"), 0);
            _ctrlVariantValues.Add("");
            foreach (var v in item.Variants)
            {
                _ctrlVariant.AddItem(v, _ctrlVariantValues.Count);
                _ctrlVariantValues.Add(v);
            }
            _ctrlVariant.SelectId(0);
        }
    }

    private void BuildQuickTeleportBar(WorldEventCatalogItem item)
    {
        _inspWhereQuickTeleport.RemoveAllChildren();
        if (item.FixedSurfaceId is { } fixedSurf)
        {
            var tpSurf = ActionBtn(T("btn-tp-surface", ("surface", fixedSurf)), () =>
                Send(WorldEventsAdminAction.TeleportToTarget, secondaryId: fixedSurf));
            _inspWhereQuickTeleport.AddChild(tpSurf);
        }

        foreach (var sysId in item.EligibleSystems.Take(4))
        {
            var captured = sysId;
            var tpSys = ActionBtn(T("btn-tp-system", ("system", captured)), () =>
                Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured));
            _inspWhereQuickTeleport.AddChild(tpSys);
        }
    }

    private void BuildContextualControls(WorldEventCatalogItem item)
    {
        _inspControlFields.RemoveAllChildren();
        DetachPersistentInputs();

        switch (item.ControlKind)
        {
            case WorldEventControlKind.ActivityTemplate:
            {
                if (item.IsRouteScoped)
                {
                    _inspControlFields.AddChild(FieldLabel(T("lbl-target-route")));
                    _inspControlFields.AddChild(_ctrlRoute);
                }
                else
                {
                    _inspControlFields.AddChild(FieldLabel(T("lbl-target-system")));
                    _inspControlFields.AddChild(_ctrlSystem);
                }

                _inspControlFields.AddChild(FieldLabel(T("lbl-duration-sec")));
                _inspControlFields.AddChild(_ctrlDuration);

                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                var startBtn = PrimaryBtn(T("btn-publish-activity"), () =>
                {
                    var (from, to) = SelectedRoute();
                    Send(WorldEventsAdminAction.StartActivity,
                        prototypeOrKey: item.PrototypeId,
                        systemId: item.IsRouteScoped ? from : SelectedSystemId(),
                        secondaryId: item.IsRouteScoped ? to : "",
                        number: ParsePositiveInt(_ctrlDuration));
                });
                row.AddChild(startBtn);

                if (item.SupportsMaterializeNearAdmin)
                {
                    var matBtn = PrimaryBtn(T("btn-materialize-near-me"), () =>
                        Send(WorldEventsAdminAction.MaterializeActivityNearMe,
                            prototypeOrKey: item.PrototypeId,
                            systemId: SelectedSystemId(),
                            number: ParsePositiveInt(_ctrlDuration)));
                    row.AddChild(matBtn);
                }

                _inspControlFields.AddChild(row);
                _inspControlFields.AddChild(HintLabel(item.SupportsMaterializeNearAdmin
                    ? T("hint-activity-materialize")
                    : T("hint-activity-data-only")));
                break;
            }
            case WorldEventControlKind.WarpIncident:
            {
                _inspControlFields.AddChild(FieldLabel(T("lbl-target-shuttle")));
                var shRow = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                shRow.AddChild(_ctrlShuttle);
                shRow.AddChild(ActionBtn(T("btn-tp-shuttle"), () =>
                {
                    var sh = SelectedShuttle();
                    if (sh != default)
                        Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: sh);
                }, expand: false));
                _inspControlFields.AddChild(shRow);

                _inspControlFields.AddChild(FieldLabel(T("lbl-warp-risk-tier")));
                _inspControlFields.AddChild(_ctrlWarpRisk);

                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(PrimaryBtn(T("btn-warp-trigger-now"), () =>
                    Send(WorldEventsAdminAction.TriggerWarpIncidentNow,
                        prototypeOrKey: item.PrototypeId,
                        variant: ((KoronusWarpRisk) _ctrlWarpRisk.SelectedId).ToString(),
                        targetEntity: SelectedShuttle())));
                row.AddChild(ActionBtn(T("btn-warp-queue-next"), () =>
                    Send(WorldEventsAdminAction.QueueWarpIncidentNextJump,
                        prototypeOrKey: item.PrototypeId,
                        variant: ((KoronusWarpRisk) _ctrlWarpRisk.SelectedId).ToString(),
                        targetEntity: SelectedShuttle())));
                row.AddChild(DangerBtn(T("btn-warp-stop"), () =>
                    Send(WorldEventsAdminAction.StopWarpIncident, targetEntity: SelectedShuttle())));
                _inspControlFields.AddChild(row);
                _inspControlFields.AddChild(HintLabel(T("hint-warp-test")));
                break;
            }
            case WorldEventControlKind.SectorArrival:
            {
                _inspControlFields.AddChild(FieldLabel(T("lbl-target-system")));
                var sysRow = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                sysRow.AddChild(_ctrlSystem);
                sysRow.AddChild(ActionBtn(T("btn-tp-short"), () =>
                {
                    var s = SelectedSystemId();
                    if (!string.IsNullOrEmpty(s))
                        Send(WorldEventsAdminAction.TeleportToTarget, systemId: s);
                }, expand: false));
                _inspControlFields.AddChild(sysRow);

                _inspControlFields.AddChild(FieldLabel(T("lbl-arrival-variant")));
                _inspControlFields.AddChild(_ctrlVariant);

                _inspControlFields.AddChild(FieldLabel(T("lbl-duration-sec")));
                _inspControlFields.AddChild(_ctrlDuration);
                _inspControlFields.AddChild(_ctrlImmediate);

                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(PrimaryBtn(T("btn-start-arrival"), () =>
                    Send(WorldEventsAdminAction.StartArrival,
                        prototypeOrKey: item.PrototypeId,
                        systemId: SelectedSystemId(),
                        variant: SelectedVariant(),
                        number: ParsePositiveInt(_ctrlDuration),
                        flag: _ctrlImmediate.Pressed)));
                row.AddChild(DangerBtn(T("btn-stop-arrival"), () =>
                    Send(WorldEventsAdminAction.StopArrival,
                        prototypeOrKey: item.PrototypeId,
                        systemId: SelectedSystemId())));
                _inspControlFields.AddChild(row);
                break;
            }
            case WorldEventControlKind.BossEncounter:
            {
                _inspControlFields.AddChild(FieldLabel(T("lbl-target-system")));
                _inspControlFields.AddChild(_ctrlSystem);

                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(PrimaryBtn(T("btn-spawn-boss-100"), () =>
                    Send(WorldEventsAdminAction.SpawnBossEncounter,
                        prototypeOrKey: item.PrototypeId,
                        systemId: SelectedSystemId())));
                row.AddChild(ActionBtn(T("btn-run-boss-rule-normal"), () =>
                    Send(WorldEventsAdminAction.StartGameRule, prototypeOrKey: item.PrototypeId)));
                row.AddChild(ActionBtn(T("btn-reset-boss-limit"), () =>
                    Send(WorldEventsAdminAction.ResetBossEncounterLimit, systemId: SelectedSystemId())));
                _inspControlFields.AddChild(row);
                _inspControlFields.AddChild(HintLabel(T("hint-boss-test")));
                break;
            }
            case WorldEventControlKind.GameRule:
            {
                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(PrimaryBtn(T("btn-start-gamerule"), () =>
                    Send(WorldEventsAdminAction.StartGameRule, prototypeOrKey: item.PrototypeId)));
                _inspControlFields.AddChild(row);
                if (!item.NaturalInCurrentMode)
                    _inspControlFields.AddChild(HintLabel(T("hint-gamerule-blocked-koronus")));
                break;
            }
            case WorldEventControlKind.ChaosDungeon:
            {
                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(ActionBtn(T("btn-tp-chaos-pad"), () =>
                    Send(WorldEventsAdminAction.TeleportToChaosDungeonPad)));
                row.AddChild(PrimaryBtn(T("btn-reset-chaos-quota"), () =>
                    Send(WorldEventsAdminAction.ResetChaosDungeonQuota)));
                _inspControlFields.AddChild(row);
                _inspControlFields.AddChild(HintLabel(T("hint-chaos-dungeon")));
                break;
            }
            case WorldEventControlKind.WeatherSchedule:
            {
                _inspControlFields.AddChild(FieldLabel(T("lbl-target-surface")));
                var sRow = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                sRow.AddChild(_ctrlSurface);
                sRow.AddChild(ActionBtn(T("btn-tp-short"), () =>
                {
                    var (mapId, _) = SelectedSurface();
                    if (mapId != MapId.Nullspace)
                        Send(WorldEventsAdminAction.TeleportToTarget, targetMapId: mapId);
                }, expand: false));
                _inspControlFields.AddChild(sRow);

                _inspControlFields.AddChild(FieldLabel(T("lbl-weather-variant")));
                _inspControlFields.AddChild(_ctrlVariant);

                _inspControlFields.AddChild(FieldLabel(T("lbl-duration-sec")));
                _inspControlFields.AddChild(_ctrlDuration);

                var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
                row.AddChild(PrimaryBtn(T("btn-start-weather"), () =>
                {
                    var (mapId, _) = SelectedSurface();
                    Send(WorldEventsAdminAction.StartPlanetWeather,
                        prototypeOrKey: item.PrototypeId,
                        targetMapId: mapId,
                        variant: SelectedVariant(),
                        number: ParsePositiveInt(_ctrlDuration));
                }));
                row.AddChild(DangerBtn(T("btn-stop-weather"), () =>
                {
                    var (mapId, _) = SelectedSurface();
                    Send(WorldEventsAdminAction.StopPlanetWeather, targetMapId: mapId);
                }));
                _inspControlFields.AddChild(row);
                break;
            }
        }
    }

    private void DetachPersistentInputs()
    {
        foreach (var ctrl in new Control[]
                 {
                     _ctrlSystem, _ctrlRoute, _ctrlShuttle, _ctrlSurface,
                     _ctrlVariant, _ctrlWarpRisk, _ctrlDuration, _ctrlImmediate,
                 })
        {
            ctrl.Parent?.RemoveChild(ctrl);
        }
    }

    private void BuildSettingsGrid(WorldEventCatalogItem item)
    {
        _inspSettingsGrid.RemoveAllChildren();
        foreach (var param in item.Settings)
        {
            _inspSettingsGrid.AddChild(new Label
            {
                Text = param.Label + ":",
                FontColorOverride = Wh40kInterfaceTheme.MutedText,
                Margin = new Thickness(0, 2, 12, 2),
                VerticalAlignment = VAlignment.Top,
            });
            var val = new RichTextLabel { HorizontalExpand = true, Margin = new Thickness(0, 2, 0, 2) };
            val.SetMessage(param.Value, Wh40kInterfaceTheme.Text);
            _inspSettingsGrid.AddChild(val);
        }
    }

    private string SelectedSystemId() =>
        _ctrlSystem.SelectedId >= 0 && _ctrlSystem.SelectedId < _ctrlSystemIds.Count
            ? _ctrlSystemIds[_ctrlSystem.SelectedId]
            : "";

    private (string From, string To) SelectedRoute() =>
        _ctrlRoute.SelectedId >= 0 && _ctrlRoute.SelectedId < _ctrlRoutePairs.Count
            ? _ctrlRoutePairs[_ctrlRoute.SelectedId]
            : ("", "");

    private NetEntity SelectedShuttle() =>
        _ctrlShuttle.SelectedId >= 0 && _ctrlShuttle.SelectedId < _ctrlShuttleEntities.Count
            ? _ctrlShuttleEntities[_ctrlShuttle.SelectedId]
            : default;

    private (MapId MapId, string SurfaceId) SelectedSurface() =>
        _ctrlSurface.SelectedId >= 0 && _ctrlSurface.SelectedId < _ctrlSurfaceTargets.Count
            ? _ctrlSurfaceTargets[_ctrlSurface.SelectedId]
            : (MapId.Nullspace, "");

    private string SelectedVariant() =>
        _ctrlVariant.SelectedId >= 0 && _ctrlVariant.SelectedId < _ctrlVariantValues.Count
            ? _ctrlVariantValues[_ctrlVariant.SelectedId]
            : "";

    private static string RiskLabel(KoronusWarpRisk risk) => T($"risk-{risk.ToString().ToLowerInvariant()}");
}
