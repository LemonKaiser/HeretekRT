using System.Linq;
using Content.Client.UserInterface.Controls;
using Content.Shared._Mono.Sector.Datums;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.SectorMap;
using Content.Shared._WH40K.SectorMap.BUI;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Client._WH40K.SectorMap.UI;

public sealed partial class KoronusSectorDossierWindow : FancyWindow
{
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly BoxContainer _content = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 10 };
    private readonly RichTextLabel _title = new();
    private readonly RichTextLabel _navigation = new();
    private readonly RichTextLabel _environment = new();
    private readonly BoxContainer _activities = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 10 };
    private string _signature = string.Empty;

    public event Action<string>? SystemSelected;
    public event Action? OverviewRequested;

    public KoronusSectorDossierWindow()
    {
        IoCManager.InjectDependencies(this);

        Title = Loc.GetString("koronus-sector-dossier-title");
        MinSize = new(340, 280);
        SetSize = new(520, 580);
        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.FromHex("#15120F").WithAlpha(0.97f),
                BorderColor = Color.FromHex("#8A7956"),
                BorderThickness = new Thickness(1),
                ContentMarginLeftOverride = 14,
                ContentMarginRightOverride = 14,
                ContentMarginTopOverride = 12,
                ContentMarginBottomOverride = 12,
            },
        };
        ContentsContainer.AddChild(panel);
        var layout = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 10 };
        panel.AddChild(layout);
        var overview = new Button { Text = Loc.GetString("koronus-sector-dossier-all-systems") };
        overview.OnPressed += _ => OverviewRequested?.Invoke();
        layout.AddChild(overview);
        var scroll = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_content);
        layout.AddChild(scroll);
        _content.AddChild(_title);
        _content.AddChild(_navigation);
        _content.AddChild(_environment);
        _content.AddChild(_activities);
    }

    public void UpdateState(KoronusSectorInterfaceState state, string? selectedSystem, TimeSpan now)
    {
        if (!state.Available)
        {
            Close();
            return;
        }
        var selected = state.Systems.FirstOrDefault(system => system.Id == selectedSystem);
        var signature = $"{selectedSystem}:{selected?.Name}:{selected?.Enabled}:{selected?.Current}:{state.CurrentSystem}:{state.CanJump}:" +
                        $"{state.WarpTravel?.DestinationSystem}:{state.WarpTravel?.Incident}:" +
                        string.Join(';', state.Routes.Select(route => $"{route.From}:{route.To}:{route.RouteClass}:{route.TravelTimeMultiplier}")) +
                        string.Join(';', state.StrategicOutposts.Select(outpost =>
                            $"{outpost.SystemId}:{outpost.OutpostName}:{outpost.Control}:{outpost.OwnerId}:{outpost.Fuel}:{outpost.Munitions}:{outpost.Parts}:{outpost.LocalSignalOffset}")) +
                        string.Join(';', state.ActivityDossiers.Select(activity =>
                            $"{activity.InstanceId}:{activity.State}:{Math.Ceiling((activity.ExpiresAt - now).TotalMinutes)}:{activity.LocalSignalOffset}"));
        if (_signature == signature)
            return;
        _signature = signature;

        _title.SetMessage(selected != null
            ? KoronusLocalization.GetString(selected.Name)
            : Loc.GetString("koronus-sector-dossier-overview"), Color.FromHex("#E4CE98"));

        var route = selected == null ? null : state.Routes.FirstOrDefault(candidate => candidate.Enabled &&
            ((candidate.From == state.CurrentSystem && candidate.To == selected.Id) ||
             candidate.Bidirectional && candidate.To == state.CurrentSystem && candidate.From == selected.Id));
        string navigation;
        if (state.WarpTravel is { } travel)
        {
            navigation = Loc.GetString("koronus-sector-dossier-travelling");
            if (travel.Incident != KoronusWarpIncident.None)
                navigation += "\n" + Loc.GetString($"koronus-warp-incident-{travel.Incident.ToString().ToLowerInvariant()}");
        }
        else if (selected == null)
            navigation = Loc.GetString("koronus-sector-dossier-help");
        else if (selected.Current)
            navigation = Loc.GetString("koronus-sector-card-current");
        else if (!selected.Enabled)
            navigation = Loc.GetString("koronus-sector-dossier-unexplored");
        else if (route == null)
            navigation = Loc.GetString("koronus-sector-card-no-route");
        else
        {
            var risk = KoronusWarpRoutePolicy.GetRisk(route.RouteClass);
            navigation = Loc.GetString("koronus-sector-dossier-route",
                ("risk", Loc.GetString($"koronus-sector-risk-{risk.ToString().ToLowerInvariant()}")),
                ("chance", selected.Id == "Footfall" ? 0 : (int) (KoronusWarpRoutePolicy.GetIncidentChance(risk) * 100)),
                ("multiplier", route.TravelTimeMultiplier.ToString("0.00")));
            navigation += "\n" + Loc.GetString(selected.Id == "Footfall" ? "koronus-sector-dossier-footfall" :
                $"koronus-sector-risk-{risk.ToString().ToLowerInvariant()}-detail");
            if (!state.CanJump)
                navigation += "\n" + Loc.GetString("koronus-sector-card-drive-offline");
        }
        _navigation.SetMessage(navigation);

        _environment.Visible = false;
        if (selected is { Enabled: true } &&
            _prototypes.TryIndex<KoronusSystemPrototype>(selected.Id, out var system) &&
            system.SpaceDescription is { } description)
        {
            _environment.SetMessage(Loc.GetString(description));
            _environment.Visible = true;
        }

        _activities.RemoveAllChildren();
        var outposts = state.StrategicOutposts
            .Where(outpost => selected == null || outpost.SystemId == selected.Id)
            .OrderBy(outpost => outpost.SystemId)
            .ToArray();
        if (outposts.Length > 0)
        {
            AddText(Loc.GetString("koronus-sector-dossier-outposts", ("count", outposts.Length)));
            foreach (var outpost in outposts)
            {
                var entry = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
                var titleLabel = new RichTextLabel();
                titleLabel.SetMessage(outpost.OutpostName, Color.FromHex("#E4CE98"));
                entry.AddChild(titleLabel);

                var systemName = KoronusLocalization.GetString(
                    state.Systems.FirstOrDefault(s => s.Id == outpost.SystemId)?.Name ?? outpost.SystemId);
                var statusText = outpost.Control switch
                {
                    SectorControl.Contested => Loc.GetString("koronus-sector-outpost-contested",
                        ("owner", outpost.OwnerName ?? Loc.GetString("koronus-sector-outpost-unclaimed"))),
                    SectorControl.Controlled when outpost.OwnerName != null => Loc.GetString("koronus-sector-outpost-controlled",
                        ("owner", outpost.OwnerName)),
                    _ => Loc.GetString("koronus-sector-outpost-unclaimed"),
                };
                var statusColor = outpost.Control switch
                {
                    SectorControl.Contested => Color.FromHex("#EDAD42"),
                    SectorControl.Controlled when outpost.OwnerColor is { } ownerColor => ownerColor,
                    _ => Color.FromHex("#9DA7A3"),
                };
                var statusLabel = new RichTextLabel();
                statusLabel.SetMessage(Loc.GetString("koronus-sector-outpost-location",
                    ("system", systemName), ("status", statusText)), statusColor);
                entry.AddChild(statusLabel);

                var resourcesLabel = new RichTextLabel();
                var resourcesText = Loc.GetString("koronus-sector-outpost-pools",
                    ("fuel", outpost.Fuel), ("munitions", outpost.Munitions), ("parts", outpost.Parts));
                if (outpost.HasDrydock)
                    resourcesText += "\n" + Loc.GetString("koronus-sector-outpost-drydock");
                if (outpost.LocalSignalOffset is { } signalOffset)
                    resourcesText += "\n" + Loc.GetString("koronus-sector-dossier-local-signal",
                        ("distance", (int) MathF.Round(signalOffset.Length())),
                        ("direction", Loc.GetString($"koronus-direction-{signalOffset.ToWorldAngle().GetDir().ToString().ToLowerInvariant()}")));
                resourcesLabel.SetMessage(resourcesText);
                entry.AddChild(resourcesLabel);

                var locate = new Button { Text = Loc.GetString("koronus-sector-dossier-locate"), HorizontalExpand = true };
                locate.OnPressed += _ => SystemSelected?.Invoke(outpost.SystemId);
                entry.AddChild(locate);

                var card = new PanelContainer
                {
                    PanelOverride = new StyleBoxFlat
                    {
                        BackgroundColor = Color.FromHex("#1D1710"),
                        BorderColor = statusColor.WithAlpha(0.85f),
                        BorderThickness = new Thickness(1),
                        ContentMarginLeftOverride = 10,
                        ContentMarginRightOverride = 10,
                        ContentMarginTopOverride = 8,
                        ContentMarginBottomOverride = 8,
                    },
                };
                card.AddChild(entry);
                _activities.AddChild(card);
            }
        }

        var activities = state.ActivityDossiers.Where(activity =>
                activity.State is KoronusActivityState.Available or KoronusActivityState.Engaged &&
                (selected == null || activity.SystemId == selected.Id ||
                 activity.RouteFromSystem == selected.Id || activity.RouteToSystem == selected.Id))
            .OrderByDescending(activity => KoronusActivityRuntimePolicy.IsPhysicalExecution(activity.Execution))
            .ThenByDescending(activity => activity.Risk).ThenBy(activity => activity.ExpiresAt).ToArray();
        AddText(Loc.GetString("koronus-sector-dossier-activities", ("count", activities.Length)));
        if (activities.Length == 0)
            AddText(Loc.GetString("koronus-sector-dossier-empty"));
        foreach (var activity in activities)
        {
            var entry = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
            var name = new RichTextLabel();
            name.SetMessage(Loc.GetString(activity.TitleLocId));
            entry.AddChild(name);
            var systemName = KoronusLocalization.GetString(
                state.Systems.FirstOrDefault(system => system.Id == activity.SystemId)?.Name ?? activity.SystemId);
            var physical = KoronusActivityRuntimePolicy.IsPhysicalExecution(activity.Execution);
            var status = Loc.GetString(physical ? "koronus-sector-dossier-task" : "koronus-sector-dossier-intel",
                ("system", systemName), ("minutes", Math.Max(0, (int) Math.Ceiling((activity.ExpiresAt - now).TotalMinutes))));
            if (activity.RouteFromSystem != null && activity.RouteToSystem != null)
                status = Loc.GetString("koronus-sector-dossier-route-signal",
                    ("origin", KoronusLocalization.GetString(
                        state.Systems.FirstOrDefault(system => system.Id == activity.RouteFromSystem)?.Name ?? activity.RouteFromSystem)),
                    ("destination", KoronusLocalization.GetString(
                        state.Systems.FirstOrDefault(system => system.Id == activity.RouteToSystem)?.Name ?? activity.RouteToSystem)),
                    ("minutes", Math.Max(0, (int) Math.Ceiling((activity.ExpiresAt - now).TotalMinutes))));
            if (physical)
                status += "\n" + Loc.GetString("koronus-sector-dossier-participants", ("count", activity.MinimumParticipants));
            if (activity.LocalSignalOffset is { } offset)
                status += "\n" + Loc.GetString("koronus-sector-dossier-local-signal",
                    ("distance", (int) MathF.Round(offset.Length())),
                    ("direction", Loc.GetString($"koronus-direction-{offset.ToWorldAngle().GetDir().ToString().ToLowerInvariant()}")));
            var statusLabel = new RichTextLabel();
            statusLabel.SetMessage(status);
            entry.AddChild(statusLabel);
            var summary = new RichTextLabel();
            summary.SetMessage(Loc.GetString(activity.SummaryLocId));
            entry.AddChild(summary);
            if (KoronusActivityRuntimePolicy.IsPhysicalExecution(activity.Execution))
            {
                var challenge = new RichTextLabel();
                var key = KoronusActivityRuntimePolicy.IsSetPieceExecution(activity.Execution)
                    ? "koronus-sector-challenge-extract" :
                    KoronusActivityRuntimePolicy.IsHostileExecution(activity.Execution)
                        ? "koronus-sector-challenge-contain" : "koronus-sector-challenge-work";
                challenge.SetMessage(Loc.GetString(key,
                    ("seconds", (int) KoronusActivityChallengePolicy.GetWorkDuration(activity.Execution).TotalSeconds)) +
                    "\n" + Loc.GetString("koronus-sector-salvage-manifest",
                        ("manifest", Loc.GetString($"koronus-salvage-{KoronusActivityChallengePolicy.GetSalvageProfile(activity.Execution).ToString().ToLowerInvariant()}"))));
                entry.AddChild(challenge);
            }
            var locate = new Button { Text = Loc.GetString("koronus-sector-dossier-locate"), HorizontalExpand = true };
            locate.OnPressed += _ => SystemSelected?.Invoke(activity.SystemId);
            entry.AddChild(locate);
            var card = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat
                {
                    BackgroundColor = Color.FromHex("#211A12"),
                    BorderColor = Color.FromHex("#56452D"),
                    BorderThickness = new Thickness(1),
                    ContentMarginLeftOverride = 10,
                    ContentMarginRightOverride = 10,
                    ContentMarginTopOverride = 8,
                    ContentMarginBottomOverride = 8,
                },
            };
            card.AddChild(entry);
            _activities.AddChild(card);
        }
        var journal = state.ActivityDossiers.Where(activity => activity.State == KoronusActivityState.Archived &&
            (selected == null || activity.SystemId == selected.Id)).Take(3).ToArray();
        if (journal.Length > 0)
        {
            AddText(Loc.GetString("koronus-sector-dossier-journal"));
            foreach (var entry in journal)
                AddText(Loc.GetString("koronus-sector-dossier-outcome", ("title", Loc.GetString(entry.TitleLocId)),
                    ("outcome", Loc.GetString($"koronus-sector-outcome-{entry.TerminalReason?.ToString().ToLowerInvariant()}"))));
        }
    }

    private void AddText(string text)
    {
        var label = new RichTextLabel();
        label.SetMessage(text);
        _activities.AddChild(label);
    }
}
