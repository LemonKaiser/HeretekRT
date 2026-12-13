using System.Linq;
using Content.Client._WH40K.UserInterface;
using Content.Client.Stylesheets;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared._WH40K.SectorMap;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Client._WH40K.Administration.WorldEvents;

public sealed partial class WorldEventsAdminWindow
{
    private void BuildLiveMonitorTab()
    {
        _liveMonitorRoot.Margin = new Thickness(0, 8, 6, 4);
        _tabs.AddChild(new ScrollContainer { HScrollEnabled = false, Children = { _liveMonitorRoot } });

        var dirCard = Card(_liveMonitorRoot, T("live-director-heading"));
        foreach (var focus in Enum.GetValues<KoronusActivityDayFocus>())
            _directorFocusSelect.AddItem(focus.ToString(), (int) focus);
        _directorFocusSelect.SelectId(0);

        var dirRow = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
        dirRow.AddChild(_directorFocusSelect);
        dirRow.AddChild(ActionBtn(T("btn-set-focus"), () =>
        {
            var focus = (KoronusActivityDayFocus) _directorFocusSelect.SelectedId;
            Send(WorldEventsAdminAction.SetDirectorFocus, variant: focus.ToString());
        }, expand: false));
        dirRow.AddChild(ActionBtn(T("btn-reconcile-orphans"), () =>
            Send(WorldEventsAdminAction.ReconcileDirectorOrphans), expand: false));
        dirCard.AddChild(dirRow);

        _liveMonitorRoot.AddChild(_liveMonitorBody);
    }

    private void BuildPlacesTab()
    {
        _placesBody.Margin = new Thickness(0, 8, 6, 4);
        _tabs.AddChild(new ScrollContainer { HScrollEnabled = false, Children = { _placesBody } });
    }

    private void RenderInspectorActiveInstances(WorldEventCatalogItem item)
    {
        var lines = new List<(string Text, Action? Teleport, Action? Complete, Action? Stop)>();

        switch (item.ControlKind)
        {
            case WorldEventControlKind.ActivityTemplate:
                foreach (var act in _state.ActiveActivities.Where(a => a.TemplateId == item.PrototypeId))
                {
                    var captured = act;
                    Action? tp = captured.TeleportTarget != default
                        ? () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.TeleportTarget)
                        : () => Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured.SystemId);
                    lines.Add((
                        $"#{act.InstanceId} • {act.TargetLabel} • {act.State} • {FormatSeconds(act.SecondsLeft)}",
                        tp,
                        () => Send(WorldEventsAdminAction.CompleteActivity, instanceId: captured.InstanceId),
                        () => Send(WorldEventsAdminAction.StopActivity, instanceId: captured.InstanceId)));
                }
                break;

            case WorldEventControlKind.WarpIncident:
                if (Enum.TryParse<KoronusWarpIncident>(item.PrototypeId, out var inc))
                {
                    foreach (var sh in _state.Shuttles.Where(s => s.ActiveIncident == inc || s.PlannedIncident == inc))
                    {
                        var captured = sh;
                        var status = DescribeWarp(sh);
                        lines.Add((
                            $"{sh.Name} • {sh.LocationLabel} • {status}",
                            () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.Shuttle),
                            null,
                            () => Send(WorldEventsAdminAction.StopWarpIncident, targetEntity: captured.Shuttle)));
                    }
                }
                break;

            case WorldEventControlKind.SectorArrival:
                foreach (var arr in _state.Arrivals.Where(a => a.TemplateId == item.PrototypeId && a.ActiveOrIncoming))
                {
                    var captured = arr;
                    var timer = DescribeArrival(arr);
                    Action? tp = captured.FirstGrid != default
                        ? () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.FirstGrid)
                        : () => Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured.SystemId);
                    lines.Add((
                        $"{arr.SystemName} • {arr.Kind} • {timer}",
                        tp,
                        null,
                        () => Send(WorldEventsAdminAction.StopArrival, prototypeOrKey: captured.TemplateId, systemId: captured.SystemId)));
                }
                break;

            case WorldEventControlKind.BossEncounter:
            {
                var bossProto = item.Settings.Length > 0 ? item.Settings[0].Value : null;
                foreach (var b in _state.ActiveBosses.Where(b =>
                    string.IsNullOrEmpty(bossProto) || b.PrototypeId == bossProto || b.PrototypeId == item.PrototypeId))
                {
                    var captured = b;
                    lines.Add((
                        DescribeBoss(b),
                        () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.Boss),
                        null,
                        () => Send(WorldEventsAdminAction.StopBoss, targetEntity: captured.Boss)));
                }
                break;
            }

            case WorldEventControlKind.GameRule:
                foreach (var r in _state.ActiveGameRules.Where(r => r.PrototypeId == item.PrototypeId))
                {
                    var captured = r;
                    lines.Add((
                        $"{r.PrototypeId} ({r.RuleEntity})",
                        null,
                        null,
                        () => Send(WorldEventsAdminAction.StopGameRule, targetEntity: captured.RuleEntity)));
                }
                break;

            case WorldEventControlKind.ChaosDungeon:
                foreach (var d in _state.ChaosDungeon.Instances)
                {
                    var captured = d;
                    lines.Add((
                        DescribeDungeon(d),
                        () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.TeleportTarget),
                        null,
                        () => Send(WorldEventsAdminAction.StopChaosDungeonInstance, targetEntity: captured.Ship)));
                }
                break;

            case WorldEventControlKind.WeatherSchedule:
                foreach (var w in _state.SurfaceWeathers.Where(w => w.ScheduleId == item.PrototypeId && w.CurrentWeather != "-"))
                {
                    var captured = w;
                    lines.Add((
                        DescribeWeather(w),
                        () => Send(WorldEventsAdminAction.TeleportToTarget, targetMapId: captured.MapId),
                        null,
                        () => Send(WorldEventsAdminAction.StopPlanetWeather, targetMapId: captured.MapId)));
                }
                break;
        }

        var sig = $"{item.Key}:" + string.Join("|", lines.Select(l => l.Text));
        if (sig == _inspectorLiveSignature)
            return;

        _inspectorLiveSignature = sig;
        _inspActiveInstances.RemoveAllChildren();
        if (lines.Count == 0)
            return;

        _inspActiveInstances.AddChild(new Label
        {
            Text = T("active-for-selected", ("count", lines.Count)),
            FontColorOverride = Color.FromHex("#7FE0A2"),
            Margin = new Thickness(0, 6, 0, 2),
        });

        foreach (var entry in lines)
            _inspActiveInstances.AddChild(BuildLiveRow(entry.Text, entry.Teleport, entry.Complete, entry.Stop));
    }

    private void RefreshSecondaryTabs()
    {
        if (_tabs.CurrentTab == 1)
            RenderLiveMonitor();
        else if (_tabs.CurrentTab == 2)
            RenderPlacesTab();
    }

    private void RenderLiveMonitor()
    {
        var sig = string.Join("||", new[]
        {
            string.Join(";", _state.ActiveActivities.Select(a => $"{a.InstanceId}:{a.State}:{a.SecondsLeft / 5}:{a.HasObjective}")),
            string.Join(";", _state.Shuttles.Select(s => $"{s.Shuttle}:{s.LocationLabel}:{s.InFtl}:{s.LivingCrew}:{s.ActiveIncident}:{s.PlannedIncident}:{s.SecondsLeft / 5}:{s.AliveBoarders}")),
            string.Join(";", _state.Arrivals.Select(a => $"{a.SystemId}:{a.Kind}:{a.ActiveOrIncoming}:{a.ArrivalSeconds / 5}:{a.DepartureSeconds / 10}:{a.NextSeconds / 30}")),
            string.Join(";", _state.ActiveBosses.Select(b => $"{b.Boss}:{b.MapId}:{b.Dead}:{b.Coordinates}")),
            string.Join(";", _state.ActiveGameRules.Select(r => $"{r.RuleEntity}:{r.NextSchedulerSeconds / 15}")),
            $"{_state.ChaosDungeon.UsedSlots}:{_state.ChaosDungeon.RefreshSecondsLeft / 15}:" + string.Join(";", _state.ChaosDungeon.Instances.Select(i => $"{i.Ship}:{i.State}:{i.SecondsLeft / 10}:{i.BossAlive}")),
            string.Join(";", _state.SurfaceWeathers.Where(w => w.CurrentWeather != "-").Select(w => $"{w.MapId}:{w.CurrentWeather}:{w.WeatherSecondsLeft / 5}")),
            _state.EventsEnabled.ToString(),
            string.Join(";", _state.RecentHistory.Take(8).Select(h => $"{h.InstanceId}:{h.Reason}")),
        });

        if (sig == _liveMonitorSignature)
            return;
        _liveMonitorSignature = sig;
        _liveMonitorBody.RemoveAllChildren();

        // 1. Active Koronus Activities
        var actCard = Card(_liveMonitorBody, T("live-activities-heading", ("count", _state.ActiveActivities.Length)));
        if (_state.ActiveActivities.Length == 0)
            actCard.AddChild(HintLabel(T("live-empty")));
        foreach (var act in _state.ActiveActivities)
        {
            var captured = act;
            Action tp = captured.TeleportTarget != default
                ? () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.TeleportTarget)
                : () => Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured.SystemId);
            actCard.AddChild(BuildLiveRow(
                $"#{act.InstanceId} {act.Title} ({act.TemplateId})  •  {act.TargetLabel}  •  {act.State}  •  {FormatSeconds(act.SecondsLeft)}",
                tp,
                () => Send(WorldEventsAdminAction.CompleteActivity, instanceId: captured.InstanceId),
                () => Send(WorldEventsAdminAction.StopActivity, instanceId: captured.InstanceId)));
        }

        // 2. Active Warp Incidents & Shuttles
        var activeWarpShuttles = _state.Shuttles
            .Where(s => s.ActiveIncident != KoronusWarpIncident.None || s.PlannedIncident != KoronusWarpIncident.None || s.InFtl)
            .ToArray();
        var warpCard = Card(_liveMonitorBody, T("live-warp-heading", ("count", activeWarpShuttles.Length)));
        if (activeWarpShuttles.Length == 0)
            warpCard.AddChild(HintLabel(T("live-no-warp")));
        foreach (var sh in activeWarpShuttles)
        {
            var captured = sh;
            warpCard.AddChild(BuildLiveRow(
                $"{sh.Name}  •  {sh.LocationLabel}  •  {T("row-crew", ("count", sh.LivingCrew))}  •  {DescribeWarp(sh)}",
                () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.Shuttle),
                null,
                sh.ActiveIncident != KoronusWarpIncident.None || sh.PlannedIncident != KoronusWarpIncident.None
                    ? () => Send(WorldEventsAdminAction.StopWarpIncident, targetEntity: captured.Shuttle)
                    : null));
        }

        // 3. Sector Arrivals (Active first + upcoming timers)
        var arrCard = Card(_liveMonitorBody, T("live-arrivals-heading", ("count", _state.Arrivals.Count(a => a.ActiveOrIncoming))));
        if (_state.Arrivals.Length == 0)
            arrCard.AddChild(HintLabel(T("live-empty")));
        foreach (var arr in _state.Arrivals.Take(16))
        {
            var captured = arr;
            var status = DescribeArrival(arr);
            Action tp = captured.FirstGrid != default
                ? () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.FirstGrid)
                : () => Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured.SystemId);
            arrCard.AddChild(BuildLiveRow(
                $"{arr.SystemName}  •  {arr.Kind}  •  {status}",
                tp,
                !arr.ActiveOrIncoming
                    ? () => Send(WorldEventsAdminAction.StartArrival, prototypeOrKey: captured.TemplateId, systemId: captured.SystemId, flag: true)
                    : null,
                arr.ActiveOrIncoming
                    ? () => Send(WorldEventsAdminAction.StopArrival, prototypeOrKey: captured.TemplateId, systemId: captured.SystemId)
                    : null,
                completeLabel: T("btn-start-short")));
        }

        // 4. Bosses, Chaos Dungeon, GameRules & Active Weather
        var miscCard = Card(_liveMonitorBody, T("live-world-heading"));
        miscCard.AddChild(new Label
        {
            Text = T("live-dungeon-quota",
                ("used", _state.ChaosDungeon.UsedSlots),
                ("max", _state.ChaosDungeon.MaxSlots),
                ("refresh", _state.ChaosDungeon.RefreshSecondsLeft > 0 ? FormatSeconds(_state.ChaosDungeon.RefreshSecondsLeft) : "—")),
            FontColorOverride = Wh40kInterfaceTheme.Gold,
        });

        foreach (var d in _state.ChaosDungeon.Instances)
        {
            var captured = d;
            miscCard.AddChild(BuildLiveRow(
                DescribeDungeon(d),
                () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.TeleportTarget),
                null,
                () => Send(WorldEventsAdminAction.StopChaosDungeonInstance, targetEntity: captured.Ship)));
        }

        foreach (var b in _state.ActiveBosses)
        {
            var captured = b;
            miscCard.AddChild(BuildLiveRow(
                DescribeBoss(b),
                () => Send(WorldEventsAdminAction.TeleportToTarget, targetEntity: captured.Boss),
                null,
                () => Send(WorldEventsAdminAction.StopBoss, targetEntity: captured.Boss)));
        }

        foreach (var r in _state.ActiveGameRules)
        {
            var captured = r;
            var schedInfo = r.IsScheduler ? $" • {T("row-scheduler-next", ("time", FormatSeconds(r.NextSchedulerSeconds)))}" : "";
            miscCard.AddChild(BuildLiveRow(
                $"{T("row-rule", ("rule", r.PrototypeId))}{schedInfo}",
                null,
                r.IsScheduler && _state.EventsEnabled
                    ? () => Send(WorldEventsAdminAction.TriggerSchedulerNow, targetEntity: captured.RuleEntity)
                    : null,
                r.Stoppable ? () => Send(WorldEventsAdminAction.StopGameRule, targetEntity: captured.RuleEntity) : null,
                completeLabel: T("btn-trigger-now-short")));
        }

        foreach (var w in _state.SurfaceWeathers.Where(w => w.CurrentWeather != "-"))
        {
            var captured = w;
            miscCard.AddChild(BuildLiveRow(
                DescribeWeather(w),
                () => Send(WorldEventsAdminAction.TeleportToTarget, targetMapId: captured.MapId),
                null,
                () => Send(WorldEventsAdminAction.StopPlanetWeather, targetMapId: captured.MapId)));
        }

        // 5. Recent History
        if (_state.RecentHistory.Length > 0)
        {
            var histCard = Card(_liveMonitorBody, T("live-history-heading"));
            foreach (var h in _state.RecentHistory.Take(12))
            {
                histCard.AddChild(new Label
                {
                    Text = $"{h.TimeLabel}  •  #{h.InstanceId} {h.Title} ({h.TemplateId})  •  {h.TargetLabel}  →  {h.Reason}",
                    ClipText = true,
                    StyleClasses = { StyleNano.StyleClassLabelSubText },
                });
            }
        }
    }

    private void RenderPlacesTab()
    {
        var sig = string.Join("||", new[]
        {
            string.Join("|", _state.Systems.Select(s => $"{s.SystemId}:{s.Loaded}:{s.Paused}")),
            string.Join("|", _state.Routes.Select(r => $"{r.RouteId}:{r.EffectiveRisk}:{r.TravelMultiplier:0.##}")),
            string.Join("|", _state.SurfaceWeathers.Select(w => $"{w.MapId}:{w.ScheduleId}:{w.CurrentWeather}:{w.Paused}:{w.NextChangeSeconds / 5}")),
        });
        if (sig == _placesSignature)
            return;
        _placesSignature = sig;
        _placesBody.RemoveAllChildren();

        // 1. Systems
        var sysCard = Card(_placesBody, T("places-systems-heading", ("count", _state.Systems.Length)));
        foreach (var sys in _state.Systems)
        {
            var captured = sys;
            var box = Vertical(2);
            var header = new BoxContainer { SeparationOverride = 8, HorizontalExpand = true };
            header.AddChild(new Label
            {
                Text = $"{sys.Name}  •  {(sys.Loaded ? T("row-map-state", ("map", sys.MapId), ("state", T(sys.Paused ? "row-paused" : "row-running"))) : T("row-unloaded"))}",
                HorizontalExpand = true,
                FontColorOverride = Wh40kInterfaceTheme.Gold,
            });
            if (sys.Loaded)
            {
                header.AddChild(ActionBtn(T("btn-tp-orbit"), () =>
                    Send(WorldEventsAdminAction.TeleportToTarget, systemId: captured.SystemId), expand: false));
            }

            box.AddChild(header);
            box.AddChild(new Label
            {
                Text = T("row-sector-eligibility", ("activities", YesNo(sys.ActivityEligible)), ("arrivals", YesNo(sys.ArrivalsEligible)),
                    ("boss", YesNo(sys.BossEligible)), ("safety", sys.SafetySummary)),
                ClipText = true,
            });
            if (sys.FixedEventsSummary != "—")
            {
                box.AddChild(new Label
                {
                    Text = T("row-fixed-events", ("events", sys.FixedEventsSummary)),
                    ClipText = true,
                    FontColorOverride = Color.FromHex("#8ACCB0"),
                });
            }
            box.AddChild(new Label
            {
                Text = T("row-planets", ("planets", sys.PlanetsSummary)),
                ClipText = true,
                StyleClasses = { StyleNano.StyleClassLabelSubText },
            });

            sysCard.AddChild(new PanelContainer { PanelOverride = RowStyle, Children = { box } });
        }

        // 2. Planet Surfaces
        if (_state.SurfaceWeathers.Length > 0)
        {
            var surfCard = Card(_placesBody, T("places-surfaces-heading", ("count", _state.SurfaceWeathers.Length)));
            foreach (var w in _state.SurfaceWeathers)
            {
                var captured = w;
                surfCard.AddChild(BuildLiveRow(
                    T("row-weather-schedule", ("location", $"{w.SystemId} / {w.SurfaceName}"), ("map", w.MapId),
                        ("schedule", w.ScheduleId), ("weather", w.CurrentWeather), ("next", FormatSeconds(w.NextChangeSeconds))),
                    () => Send(WorldEventsAdminAction.TeleportToTarget, targetMapId: captured.MapId),
                    () => Send(WorldEventsAdminAction.StartPlanetWeather, targetMapId: captured.MapId),
                    w.CurrentWeather != "-"
                        ? () => Send(WorldEventsAdminAction.StopPlanetWeather, targetMapId: captured.MapId)
                        : null,
                    completeLabel: T("btn-roll-weather-short")));
            }
        }

        // 3. Warp Routes
        var routesCard = Card(_placesBody, T("places-routes-heading", ("count", _state.Routes.Length)));
        foreach (var r in _state.Routes)
        {
            var box = Vertical(2);
            var riskColor = r.EffectiveRisk switch
            {
                KoronusWarpRisk.Unstable => Color.FromHex("#EF8E72"),
                KoronusWarpRisk.Dangerous => Color.FromHex("#E6C068"),
                _ => Color.FromHex("#8ACCB0"),
            };
            box.AddChild(new Label
            {
                Text = T("row-route", ("route", $"{r.FromName} {(r.Bidirectional ? "↔" : "→")} {r.ToName}"),
                    ("risk", RiskLabel(r.EffectiveRisk)), ("base", r.BaseClass), ("chance", r.IncidentChancePercent),
                    ("multiplier", r.TravelMultiplier.ToString("0.##"))),
                FontColorOverride = riskColor,
                ClipText = true,
            });
            box.AddChild(new Label
            {
                Text = T("row-route-incidents", ("incidents", r.PossibleIncidentsSummary)),
                ClipText = true,
                StyleClasses = { StyleNano.StyleClassLabelSubText },
            });
            routesCard.AddChild(new PanelContainer { PanelOverride = RowStyle, Children = { box } });
        }
    }

    private PanelContainer BuildLiveRow(
        string text,
        Action? onTeleport,
        Action? onComplete,
        Action? onStop,
        string? completeLabel = null)
    {
        var row = new BoxContainer { SeparationOverride = 6, HorizontalExpand = true };
        row.AddChild(new Label
        {
            Text = text,
            HorizontalExpand = true,
            ClipText = true,
            VerticalAlignment = VAlignment.Center,
        });

        if (onTeleport != null)
            row.AddChild(CompactBtn(T("btn-tp-short"), onTeleport));
        if (onComplete != null)
            row.AddChild(CompactBtn(completeLabel ?? T("btn-complete-short"), onComplete));
        if (onStop != null)
        {
            var stopBtn = CompactBtn(T("btn-stop-short"), onStop);
            stopBtn.AddStyleClass(StyleBase.ButtonCaution);
            row.AddChild(stopBtn);
        }

        return new PanelContainer { PanelOverride = RowStyle, Children = { row } };
    }

    private void Send(
        WorldEventsAdminAction action,
        string prototypeOrKey = "",
        string systemId = "",
        string secondaryId = "",
        string variant = "",
        long instanceId = 0,
        NetEntity targetEntity = default,
        MapId targetMapId = default,
        int number = 0,
        bool flag = false)
    {
        if (_pending || _state.Busy || _state.Epoch == 0)
            return;
        if (!Can(action))
        {
            _footerStatus.SetMessage(T("denied"), Color.FromHex("#EF8E72"));
            return;
        }

        _pendingRequest = ++_nextRequest;
        _pending = true;
        UpdateOverviewBar();
        _footerStatus.SetMessage(T("status-busy"), Wh40kInterfaceTheme.Gold);
        ActionRequested?.Invoke(new WorldEventsAdminRequest(
            action,
            _state.Epoch,
            prototypeOrKey,
            systemId,
            secondaryId,
            variant,
            instanceId,
            targetEntity,
            targetMapId,
            number,
            flag,
            _pendingRequest));
    }

    private void UpdateFooter()
    {
        if (_pending || _state.Busy)
        {
            _footerStatus.SetMessage(T("status-busy"), Wh40kInterfaceTheme.Gold);
            return;
        }

        if (string.IsNullOrWhiteSpace(_state.Result.Message))
        {
            _footerStatus.SetMessage(T("status-ready"), Wh40kInterfaceTheme.MutedText);
            return;
        }

        _footerStatus.SetMessage(
            _state.Result.Message,
            _state.Result.Error ? Color.FromHex("#EF8E72") : Color.FromHex("#8ACCB0"));
    }

    private bool Can(WorldEventsAdminAction action) => _state.AllowedActions.Contains(action);

    private static int ParsePositiveInt(LineEdit input) =>
        int.TryParse(input.Text.Trim(), out var val) && val > 0 ? val : 0;

    private static string FormatSeconds(int seconds)
    {
        if (seconds < 0)
            return "—";
        if (seconds >= 3600)
            return T("time-hours-minutes", ("hours", seconds / 3600), ("minutes", $"{(seconds % 3600) / 60:00}"));
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private static string YesNo(bool value) => T(value ? "row-yes" : "row-no");

    private static string DescribeWarp(WorldShuttleInfo shuttle)
    {
        var planned = shuttle.PlannedIncident != KoronusWarpIncident.None
            ? T("row-warp-queued", ("incident", shuttle.PlannedIncident.ToString()))
            : null;
        if (shuttle.ActiveIncident != KoronusWarpIncident.None)
        {
            var active = T("row-warp-active", ("incident", shuttle.ActiveIncident.ToString()), ("time", FormatSeconds(shuttle.SecondsLeft)),
                ("count", shuttle.AliveBoarders));
            return planned == null ? active : $"{active} · {planned}";
        }
        return planned ?? T("row-warp-empty");
    }

    private static string DescribeArrival(WorldArrivalStatusInfo arrival)
    {
        if (!arrival.ActiveOrIncoming)
            return T("row-arrival-next", ("time", FormatSeconds(arrival.NextSeconds)));
        return arrival.ArrivalSeconds >= 0
            ? T("row-arrival-incoming", ("time", FormatSeconds(arrival.ArrivalSeconds)))
            : T("row-arrival-departure", ("time", FormatSeconds(arrival.DepartureSeconds)), ("count", arrival.GridCount));
    }

    private static string DescribeBoss(WorldActiveBossInfo boss) => T("row-boss", ("name", boss.Name), ("prototype", boss.PrototypeId),
        ("location", $"{boss.LocationLabel} {boss.Coordinates}"), ("state", T(boss.Dead ? "row-boss-dead" : "row-boss-alive")));

    private static string DescribeDungeon(WorldChaosDungeonInstanceInfo dungeon) => T("row-dungeon", ("ship", dungeon.ShipName),
        ("state", dungeon.State), ("count", dungeon.Participants), ("boss", YesNo(dungeon.BossAlive)), ("time", FormatSeconds(dungeon.SecondsLeft)));

    private static string DescribeWeather(WorldSurfaceWeatherInfo weather) => T("row-weather", ("location", $"{weather.SystemId} / {weather.SurfaceName}"),
        ("weather", weather.CurrentWeather), ("time", FormatSeconds(weather.WeatherSecondsLeft)));

    private static string CategoryLabel(WorldEventCategory category) => category switch
    {
        WorldEventCategory.WarpIncident => T("cat-warp"),
        WorldEventCategory.SectorSetPiece => T("cat-setpiece"),
        WorldEventCategory.SectorEncounter => T("cat-encounter"),
        WorldEventCategory.SectorIntelRoute => T("cat-intel"),
        WorldEventCategory.SectorArrival => T("cat-arrival"),
        WorldEventCategory.BossAndGameRule => T("cat-boss-rule"),
        WorldEventCategory.PlanetaryCycle => T("cat-planet"),
        _ => category.ToString(),
    };

    private static string CategoryShortBadge(WorldEventCategory category) => category switch
    {
        WorldEventCategory.WarpIncident => T("badge-warp"),
        WorldEventCategory.SectorSetPiece => T("badge-location"),
        WorldEventCategory.SectorEncounter => T("badge-encounter"),
        WorldEventCategory.SectorIntelRoute => T("badge-intel"),
        WorldEventCategory.SectorArrival => T("badge-arrival"),
        WorldEventCategory.BossAndGameRule => T("badge-event"),
        WorldEventCategory.PlanetaryCycle => T("badge-planet"),
        _ => "?",
    };

    private static Color CategoryColor(WorldEventCategory category) => category switch
    {
        WorldEventCategory.WarpIncident => Color.FromHex("#C58AF9"),
        WorldEventCategory.SectorSetPiece => Color.FromHex("#E1C17E"),
        WorldEventCategory.SectorEncounter => Color.FromHex("#7FCFA2"),
        WorldEventCategory.SectorIntelRoute => Color.FromHex("#7EAABF"),
        WorldEventCategory.SectorArrival => Color.FromHex("#E6A96B"),
        WorldEventCategory.BossAndGameRule => Color.FromHex("#EF8E72"),
        WorldEventCategory.PlanetaryCycle => Color.FromHex("#9DD5F1"),
        _ => Wh40kInterfaceTheme.Text,
    };

    private static BoxContainer Vertical(int separation = 6) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        HorizontalExpand = true,
        SeparationOverride = separation,
    };

    private static BoxContainer Card(Control parent, string? heading = null)
    {
        var content = Vertical(6);
        parent.AddChild(new PanelContainer { PanelOverride = CardStyle, Children = { content } });
        if (heading != null)
            content.AddChild(Heading(heading));
        return content;
    }

    private static Label Heading(string text) => new()
    {
        Text = text,
        StyleClasses = { StyleBase.StyleClassLabelHeading },
        ClipText = true,
    };

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        FontColorOverride = Wh40kInterfaceTheme.MutedText,
    };

    private static RichTextLabel HintLabel(string text)
    {
        var rtl = new RichTextLabel { HorizontalExpand = true };
        rtl.SetMessage(text, Wh40kInterfaceTheme.MutedText);
        return rtl;
    }

    private static Button PrimaryBtn(string text, Action onPressed)
    {
        var btn = new Button { Text = text, HorizontalExpand = true, MinHeight = 32 };
        Wh40kInterfaceTheme.UsePrimaryButton(btn);
        btn.OnPressed += _ => onPressed();
        return btn;
    }

    private static Button ActionBtn(string text, Action onPressed, bool expand = true)
    {
        var btn = new Button { Text = text, HorizontalExpand = expand, MinHeight = 30 };
        btn.OnPressed += _ => onPressed();
        return btn;
    }

    private static Button DangerBtn(string text, Action onPressed)
    {
        var btn = new Button { Text = text, HorizontalExpand = true, MinHeight = 30 };
        btn.AddStyleClass(StyleBase.ButtonCaution);
        btn.OnPressed += _ => onPressed();
        return btn;
    }

    private static Button CompactBtn(string text, Action onPressed)
    {
        var btn = new Button { Text = text, MinHeight = 24, StyleClasses = { "Wh40kCompactButton" } };
        btn.OnPressed += _ => onPressed();
        return btn;
    }

    private static string T(string key, params (string, object)[] args) =>
        Loc.GetString("wh40k-world-events-" + key, args);
}
