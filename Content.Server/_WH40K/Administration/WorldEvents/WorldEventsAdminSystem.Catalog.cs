using System.Globalization;
using System.Linq;
using Content.Server._WH40K.Activities;
using Content.Server._WH40K.Activities.Components;
using Content.Server._WH40K.Bosses;
using Content.Server._WH40K.ChaosDungeon;
using Content.Server._WH40K.SectorMap;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Activities.Prototypes;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared._WH40K.Bosses;
using Content.Shared._WH40K.SectorMap;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared._WH40K.Weather;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Prototypes;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Administration.WorldEvents;

public sealed partial class WorldEventsAdminSystem
{
    private EntityPrototype[]? _catalogGameRules;

    private EntityPrototype[] CatalogGameRules => _catalogGameRules ??= _prototypes.EnumeratePrototypes<EntityPrototype>()
        .Where(p => !p.Abstract &&
                    (p.HasComponent<StationEventComponent>(EntityManager.ComponentFactory) ||
                     p.HasComponent<Wh40kBossEncounterRuleComponent>(EntityManager.ComponentFactory)))
        .OrderByDescending(p => p.HasComponent<Wh40kBossEncounterRuleComponent>(EntityManager.ComponentFactory))
        .ThenBy(p => p.ID, StringComparer.Ordinal)
        .ToArray();

    private WorldEventCatalogItem[] BuildFullCatalog(bool isKoronus)
    {
        var items = new List<WorldEventCatalogItem>(128);
        var allSystems = _prototypes.EnumeratePrototypes<KoronusSystemPrototype>()
            .Where(s => s.Enabled)
            .OrderBy(s => s.ID, StringComparer.Ordinal)
            .ToList();
        var activitySystems = allSystems
            .Where(s => KoronusActivityRuntimePolicy.IsSystemEligible(s.ID, s.Enabled, s.ActivityEligible))
            .Select(s => s.ID)
            .ToArray();
        var nonFootfallSystems = allSystems
            .Where(s => s.ID != "Footfall")
            .Select(s => s.ID)
            .ToArray();

        var surfacesBySchedule = _prototypes.EnumeratePrototypes<KoronusPlanetSurfacePrototype>()
            .Where(s => s.WeatherSchedule != null)
            .GroupBy(s => s.WeatherSchedule!.Value.Id)
            .ToDictionary(g => g.Key, g => g.Select(FormatSurfaceDisplay).ToArray());

        // 1. Warp Jump Incidents (8 types)
        foreach (var incident in Enum.GetValues<KoronusWarpIncident>())
        {
            if (incident == KoronusWarpIncident.None)
                continue;
            items.Add(BuildWarpIncidentCatalogItem(incident, isKoronus));
        }

        // 2. Koronus Sector Activities & Expeditions
        foreach (var template in _prototypes.EnumeratePrototypes<KoronusActivityTemplatePrototype>()
                     .OrderByDescending(t => t.Weight > 0)
                     .ThenBy(t => t.ID, StringComparer.Ordinal))
        {
            items.Add(BuildActivityTemplateCatalogItem(template, activitySystems, isKoronus));
        }

        // 3. Sector Arrivals (Objects & Tau Drone Patrols)
        foreach (var arrival in _prototypes.EnumeratePrototypes<KoronusArrivalPrototype>()
                     .OrderBy(a => a.ID, StringComparer.Ordinal))
        {
            items.Add(BuildArrivalCatalogItem(arrival, nonFootfallSystems, isKoronus));
        }

        // 4. Chaos Dungeon (Planetary Instanced Boss Arena)
        items.Add(BuildChaosDungeonCatalogItem(isKoronus));

        // 5. Planetary Weather Schedules
        foreach (var schedule in _prototypes.EnumeratePrototypes<WeatherSchedulePrototype>()
                     .OrderBy(s => s.ID, StringComparer.Ordinal))
        {
            surfacesBySchedule.TryGetValue(schedule.ID, out var usedSurfaces);
            items.Add(BuildWeatherScheduleCatalogItem(schedule, usedSurfaces ?? [], isKoronus));
        }

        // 6. Boss Encounters & StationEvents / GameRules
        foreach (var proto in CatalogGameRules)
        {
            items.Add(BuildGameRuleCatalogItem(proto, nonFootfallSystems, isKoronus));
        }

        return items.ToArray();
    }

    private WorldEventCatalogItem BuildWarpIncidentCatalogItem(KoronusWarpIncident incident, bool isKoronus)
    {
        var key = $"warp:{incident}";
        var title = L($"wh40k-world-events-warp-{incident.ToString().ToLowerInvariant()}-title");
        var summary = L($"wh40k-world-events-warp-{incident.ToString().ToLowerInvariant()}-desc");
        var boarders = KoronusWarpRoutePolicy.GetBoarders(incident);
        var hasBreach = KoronusWarpRoutePolicy.HasBreach(incident);

        var matchingRisks = new List<string>();
        foreach (var risk in Enum.GetValues<KoronusWarpRisk>())
        {
            var chance = GetConditionalChance(risk, incident) * KoronusWarpRoutePolicy.GetIncidentChance(risk);
            if (chance > 0f)
                matchingRisks.Add(L("wh40k-world-events-val-risk-chance", ("risk", LocalizeRisk(risk)), ("chance", FormatChance(chance))));
        }

        var riskSummary = string.Join(", ", matchingRisks);
        var whereShort = L("wh40k-world-events-where-warp-short", ("risks", riskSummary));
        var whereDetailed = L("wh40k-world-events-where-warp-detailed",
            ("risks", riskSummary),
            ("breach", hasBreach
                ? L("wh40k-world-events-warp-breach-yes", ("mobs", string.Join(", ", boarders)))
                : L("wh40k-world-events-warp-breach-no")));

        var settings = new List<WorldEventParameter>
        {
            new(L("wh40k-world-events-param-trigger"), L("wh40k-world-events-val-warp-trigger")),
            new(L("wh40k-world-events-param-chance-stable"), FormatWarpChance(KoronusWarpRisk.Stable, incident)),
            new(L("wh40k-world-events-param-chance-dangerous"), FormatWarpChance(KoronusWarpRisk.Dangerous, incident)),
            new(L("wh40k-world-events-param-chance-unstable"), FormatWarpChance(KoronusWarpRisk.Unstable, incident)),
            new(L("wh40k-world-events-param-footfall-rule"), L("wh40k-world-events-val-never-into-footfall")),
        };

        if (hasBreach)
        {
            settings.Add(new(L("wh40k-world-events-param-rift"), L("wh40k-world-events-val-warp-rift",
                ("delay", KoronusWarpEncounterSystem.BreachDelaySeconds), ("repair", KoronusWarpEncounterSystem.RepairSeconds))));
            settings.Add(new(L("wh40k-world-events-param-hostiles"), string.Join(", ", boarders)));
            settings.Add(new(L("wh40k-world-events-param-salvage"), "Xenology (Moderate / High)"));
        }
        else
        {
            settings.Add(new(L("wh40k-world-events-param-duration"), Seconds(KoronusWarpEncounterSystem.GetDisturbanceDurationSeconds(incident))));
            if (incident == KoronusWarpIncident.Blackout)
            {
                settings.Add(new(L("wh40k-world-events-param-objective"), L("wh40k-world-events-val-warp-relay",
                    ("repair", KoronusWarpEncounterSystem.RepairSeconds))));
                settings.Add(new(L("wh40k-world-events-param-salvage"), "Engineering (Moderate / High)"));
            }
        }

        return new WorldEventCatalogItem(
            key,
            incident.ToString(),
            WorldEventCategory.WarpIncident,
            WorldEventControlKind.WarpIncident,
            title,
            summary,
            whereShort,
            whereDetailed,
            riskSummary,
            isKoronus,
            isKoronus ? L("wh40k-world-events-avail-auto") : L("wh40k-world-events-avail-koronus-only"),
            settings.ToArray(),
            [],
            null,
            IsRouteScoped: true,
            SupportsMaterializeNearAdmin: false,
            ["Stable", "Dangerous", "Unstable"],
            DefaultDurationSeconds: KoronusWarpEncounterSystem.EncounterDurationSeconds);
    }

    private static float GetConditionalChance(KoronusWarpRisk risk, KoronusWarpIncident incident)
    {
        var previous = 0f;
        foreach (var (candidate, upperBound) in KoronusWarpRoutePolicy.GetIncidentDistribution(risk))
        {
            if (incident == candidate)
                return upperBound - previous;

            previous = upperBound;
        }
        return 0f;
    }

    private static string FormatChance(float chance) => $"{chance * 100f:0.##}%";

    private static string FormatWarpChance(KoronusWarpRisk risk, KoronusWarpIncident incident)
    {
        var conditional = GetConditionalChance(risk, incident);
        var route = KoronusWarpRoutePolicy.GetIncidentChance(risk);
        return conditional > 0f
            ? $"{FormatChance(route)} × {FormatChance(conditional)} = {FormatChance(route * conditional)}"
            : FormatChance(0f);
    }

    private WorldEventCatalogItem BuildActivityTemplateCatalogItem(
        KoronusActivityTemplatePrototype t,
        string[] activitySystems,
        bool isKoronus)
    {
        var category = KoronusActivityRuntimePolicy.IsSetPieceExecution(t.Execution) ||
                       t.Execution.ToString().StartsWith("Expedition", StringComparison.Ordinal)
            ? WorldEventCategory.SectorSetPiece
            : KoronusActivityRuntimePolicy.IsPhysicalExecution(t.Execution)
                ? WorldEventCategory.SectorEncounter
                : WorldEventCategory.SectorIntelRoute;

        var title = KoronusLocalization.GetString(t.TitleLocId);
        var summary = KoronusLocalization.GetString(t.SummaryLocId);

        var hasExpeditionProfile = !KoronusExpeditionCatalog.IsUnconfigured(t.Execution);
        var canMaterialize = KoronusActivityRuntimePolicy.IsPhysicalExecution(t.Execution) && hasExpeditionProfile;

        string[] eligibleSys;
        string? fixedSurface = null;
        string whereShort;
        string whereDetailed;

        if (KoronusActivityRuntimePolicy.TryGetSetPieceSystem(t.Execution, out var fixedSys))
        {
            eligibleSys = [fixedSys];
            fixedSurface = GetSetPieceFixedSurface(t.Execution);
            var sysName = FormatSystemDisplay(fixedSys);
            if (fixedSurface != null)
            {
                var surfName = FormatSurfaceIdDisplay(fixedSurface);
                whereShort = L("wh40k-world-events-where-fixed-surface", ("system", sysName), ("surface", surfName));
                whereDetailed = L("wh40k-world-events-where-fixed-surface-detailed",
                    ("system", sysName), ("surface", surfName), ("participants", t.MinimumLivingParticipants), ("radius", (int) t.ParticipantRadius));
            }
            else
            {
                whereShort = L("wh40k-world-events-where-fixed-orbit", ("system", sysName));
                whereDetailed = L("wh40k-world-events-where-fixed-orbit-detailed",
                    ("system", sysName), ("participants", t.MinimumLivingParticipants), ("radius", (int) t.ParticipantRadius));
            }
        }
        else if (t.Family == KoronusActivityFamily.Route)
        {
            eligibleSys = activitySystems;
            whereShort = L("wh40k-world-events-where-route-short");
            whereDetailed = L("wh40k-world-events-where-route-detailed",
                ("systems", string.Join(", ", activitySystems.Select(FormatSystemDisplay))));
        }
        else if (KoronusActivityRuntimePolicy.RequiresSurface(t.Execution))
        {
            eligibleSys = activitySystems;
            whereShort = L("wh40k-world-events-where-any-surface",
                ("systems", string.Join(", ", activitySystems.Select(FormatSystemDisplay))));
            whereDetailed = L("wh40k-world-events-where-any-surface-detailed",
                ("systems", string.Join(", ", activitySystems.Select(FormatSystemDisplay))),
                ("participants", t.MinimumLivingParticipants));
        }
        else
        {
            eligibleSys = activitySystems;
            whereShort = L("wh40k-world-events-where-any-orbit",
                ("systems", string.Join(", ", activitySystems.Select(FormatSystemDisplay))));
            whereDetailed = L("wh40k-world-events-where-any-orbit-detailed",
                ("systems", string.Join(", ", activitySystems.Select(FormatSystemDisplay))),
                ("participants", t.MinimumLivingParticipants));
        }

        var natural = isKoronus && t.Weight > 0 && hasExpeditionProfile;
        var availNote = !isKoronus
            ? L("wh40k-world-events-avail-koronus-only")
            : !hasExpeditionProfile
                ? L("wh40k-world-events-avail-no-expedition-profile")
                : t.Weight <= 0
                    ? L("wh40k-world-events-avail-weight-zero")
                    : L("wh40k-world-events-avail-auto");

        var settings = new List<WorldEventParameter>
        {
            new(L("wh40k-world-events-param-family-lane"), $"{t.Family} / {t.Lane}"),
            new(L("wh40k-world-events-param-execution"), t.Execution.ToString()),
            new(L("wh40k-world-events-param-risk-rel"), $"{t.Risk} / {t.Reliability}"),
            new(L("wh40k-world-events-param-weight"), t.Weight.ToString(CultureInfo.InvariantCulture)),
            new(L("wh40k-world-events-param-focus"), t.PreferredDayFocus.Count > 0 ? string.Join(", ", t.PreferredDayFocus) : "—"),
            new(L("wh40k-world-events-param-lifetime"), SecondsRange(t.MinimumLifetime, t.MaximumLifetime)),
            new(L("wh40k-world-events-param-cooldown"), Seconds(t.Cooldown)),
        };

        if (t.WarpRiskModifier != 0 || MathF.Abs(t.WarpTravelMultiplier - 1f) > 0.001f)
            settings.Add(new(L("wh40k-world-events-param-warp-mod"), L("wh40k-world-events-val-warp-mod",
                ("risk", t.WarpRiskModifier.ToString("+0;-0;0")), ("multiplier", t.WarpTravelMultiplier.ToString("0.##")))));

        if (t.ObjectivePrototype is { } obj)
            settings.Add(new(L("wh40k-world-events-param-objective"), obj.Id));

        if (t.HostilePrototype is { } host)
            settings.Add(new(L("wh40k-world-events-param-hostiles"), $"{host.Id} ({t.MinimumHostiles}–{t.MaximumHostiles}) • {t.ThreatFamily}/{t.ThreatLevel}"));

        if (KoronusActivityRuntimePolicy.IsPhysicalExecution(t.Execution))
        {
            settings.Add(new(L("wh40k-world-events-param-participants"), L("wh40k-world-events-val-participants",
                ("count", t.MinimumLivingParticipants), ("radius", (int) t.ParticipantRadius))));
            var salvage = KoronusActivityChallengePolicy.GetSalvageProfile(t.Execution);
            if (salvage != KoronusActivitySalvageProfile.None)
                settings.Add(new(L("wh40k-world-events-param-salvage"), salvage.ToString()));
        }

        if (KoronusExpeditionCatalog.TryGet(t.Execution, out var expProfile))
        {
            settings.Add(new(L("wh40k-world-events-param-dungeon-gen"), expProfile.DungeonConfig ?? string.Join(", ", expProfile.MapPaths)));
            settings.Add(new(L("wh40k-world-events-param-trophy"), expProfile.Consumer.ToString()));
        }

        var weightLabel = t.Weight > 0
            ? L("wh40k-world-events-card-weight", ("weight", t.Weight))
            : L("wh40k-world-events-card-manual-only");

        return new WorldEventCatalogItem(
            $"activity:{t.ID}",
            t.ID,
            category,
            WorldEventControlKind.ActivityTemplate,
            title,
            summary,
            whereShort,
            whereDetailed,
            weightLabel,
            natural,
            availNote,
            settings.ToArray(),
            eligibleSys,
            fixedSurface,
            IsRouteScoped: t.Family == KoronusActivityFamily.Route,
            SupportsMaterializeNearAdmin: canMaterialize,
            [],
            DefaultDurationSeconds: (int) t.MinimumLifetime);
    }

    private static string? GetSetPieceFixedSurface(KoronusActivityExecutionKind execution) => execution switch
    {
        KoronusActivityExecutionKind.FoulstoneSurveySetPiece or
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece or
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece => "FoulstoneSurface",
        KoronusActivityExecutionKind.SottosIceRescueSetPiece or
            KoronusActivityExecutionKind.SottosColdRelaySetPiece or
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece => "SottosTombIceSurface",
        _ => null,
    };

    private WorldEventCatalogItem BuildArrivalCatalogItem(
        KoronusArrivalPrototype arrival,
        string[] nonFootfallSystems,
        bool isKoronus)
    {
        var isTau = arrival.Kind == KoronusArrivalKind.Tau;
        var title = L(isTau ? "wh40k-world-events-arrival-tau-title" : "wh40k-world-events-arrival-object-title");
        var summary = Loc.GetString(arrival.Announcement, ("system", L("wh40k-world-events-val-example-system")));
        var variants = isTau
            ? arrival.Groups.Select(g => g.Id).ToArray()
            : arrival.Maps.ToArray();

        var whereShort = L("wh40k-world-events-where-arrival-short", ("count", nonFootfallSystems.Length));
        var whereDetailed = L("wh40k-world-events-where-arrival-detailed",
            ("systems", string.Join(", ", nonFootfallSystems.Select(FormatSystemDisplay))),
            ("warning", Seconds(arrival.WarningTime)));

        var settings = new List<WorldEventParameter>
        {
            new(L("wh40k-world-events-param-interval"), SecondsRange(arrival.MinInterval, arrival.MaxInterval)),
            new(L("wh40k-world-events-param-warning"), Seconds(arrival.WarningTime)),
            new(L("wh40k-world-events-param-lifetime"), SecondsRange(arrival.MinLifetime, arrival.MaxLifetime)),
            new(L("wh40k-world-events-param-variants"), string.Join(", ", variants)),
        };

        return new WorldEventCatalogItem(
            $"arrival:{arrival.ID}",
            arrival.ID,
            WorldEventCategory.SectorArrival,
            WorldEventControlKind.SectorArrival,
            title,
            summary,
            whereShort,
            whereDetailed,
            MinutesRange(arrival.MinInterval / 60, arrival.MaxInterval / 60),
            isKoronus,
            isKoronus ? L("wh40k-world-events-avail-auto") : L("wh40k-world-events-avail-koronus-only"),
            settings.ToArray(),
            nonFootfallSystems,
            null,
            IsRouteScoped: false,
            SupportsMaterializeNearAdmin: false,
            variants,
            DefaultDurationSeconds: (int) arrival.MinLifetime);
    }

    private WorldEventCatalogItem BuildChaosDungeonCatalogItem(bool isKoronus)
    {
        var slots = ChaosDungeonSystem.SlotsPerCycle;
        var refresh = (int) ChaosDungeonSystem.RefreshDuration.TotalMinutes;
        var duration = (int) ChaosDungeonSystem.InstanceDuration.TotalMinutes;
        var extraction = (int) ChaosDungeonSystem.ExtractionDuration.TotalMinutes;
        var settings = new WorldEventParameter[]
        {
            new(L("wh40k-world-events-param-location"), $"Aivorius → {ChaosDungeonSystem.BodyId} ({ChaosDungeonSystem.DungeonLandingSiteId})"),
            new(L("wh40k-world-events-param-quota"), L("wh40k-world-events-val-dungeon-quota", ("slots", slots), ("minutes", refresh))),
            new(L("wh40k-world-events-param-lifetime"), L("wh40k-world-events-val-dungeon-lifetime", ("duration", duration), ("extraction", extraction))),
            new(L("wh40k-world-events-param-ship-limit"), L("wh40k-world-events-val-ship-price", ("price", ChaosDungeonSystem.ShipPriceLimit))),
        };

        return new WorldEventCatalogItem(
            "dungeon:ChaosDungeon",
            "ChaosDungeon",
            WorldEventCategory.PlanetaryCycle,
            WorldEventControlKind.ChaosDungeon,
            L("wh40k-world-events-chaos-dungeon-title"),
            L("wh40k-world-events-chaos-dungeon-desc", ("duration", duration), ("extraction", extraction)),
            L("wh40k-world-events-chaos-dungeon-where-short"),
            L("wh40k-world-events-chaos-dungeon-where-detailed", ("slots", slots), ("minutes", refresh), ("price", ChaosDungeonSystem.ShipPriceLimit)),
            L("wh40k-world-events-val-dungeon-quota", ("slots", slots), ("minutes", refresh)),
            isKoronus,
            isKoronus ? L("wh40k-world-events-avail-auto") : L("wh40k-world-events-avail-koronus-only"),
            settings,
            ["Aivorius"],
            "AivoriusBurningSurface",
            IsRouteScoped: false,
            SupportsMaterializeNearAdmin: false,
            [],
            DefaultDurationSeconds: (int) ChaosDungeonSystem.InstanceDuration.TotalSeconds);
    }

    private WorldEventCatalogItem BuildWeatherScheduleCatalogItem(
        WeatherSchedulePrototype schedule,
        string[] usedSurfaces,
        bool isKoronus)
    {
        var weathers = schedule.Weathers
            .Select(w => L("wh40k-world-events-val-weather-entry", ("weather", w.Weather.Id), ("weight", w.Weight.ToString("0.#")),
                ("time", MinutesRange(w.Duration.Min.TotalMinutes, w.Duration.Max.TotalMinutes))))
            .ToArray();
        var variants = schedule.Weathers.Select(w => w.Weather.Id).Distinct().ToArray();
        var surfaceText = usedSurfaces.Length > 0
            ? string.Join(", ", usedSurfaces)
            : L("wh40k-world-events-weather-any-surface");

        var settings = new WorldEventParameter[]
        {
            new(L("wh40k-world-events-param-interval"), MinutesRange(schedule.Gap.Min.TotalMinutes, schedule.Gap.Max.TotalMinutes)),
            new(L("wh40k-world-events-param-variants"), string.Join("; ", weathers)),
            new(L("wh40k-world-events-param-location"), surfaceText),
        };

        return new WorldEventCatalogItem(
            $"weather:{schedule.ID}",
            schedule.ID,
            WorldEventCategory.PlanetaryCycle,
            WorldEventControlKind.WeatherSchedule,
            $"{L("wh40k-world-events-weather-prefix")}: {schedule.ID}",
            string.Join(", ", variants),
            surfaceText,
            L("wh40k-world-events-weather-where-detailed", ("surfaces", surfaceText)),
            MinutesRange(schedule.Gap.Min.TotalMinutes, schedule.Gap.Max.TotalMinutes),
            isKoronus && usedSurfaces.Length > 0,
            usedSurfaces.Length > 0 ? L("wh40k-world-events-avail-auto") : L("wh40k-world-events-avail-manual"),
            settings,
            [],
            null,
            IsRouteScoped: false,
            SupportsMaterializeNearAdmin: false,
            variants,
            DefaultDurationSeconds: 360);
    }

    private WorldEventCatalogItem BuildGameRuleCatalogItem(
        EntityPrototype proto,
        string[] nonFootfallSystems,
        bool isKoronus)
    {
        var hasBossComp = proto.TryComp<Wh40kBossEncounterRuleComponent>(out var bossComp, EntityManager.ComponentFactory);
        proto.TryComp<StationEventComponent>(out var stationEvent, EntityManager.ComponentFactory);

        var title = !string.IsNullOrWhiteSpace(proto.Name) ? proto.Name : proto.ID;
        var desc = !string.IsNullOrWhiteSpace(proto.Description)
            ? proto.Description
            : hasBossComp
                ? L("wh40k-world-events-boss-rule-desc", ("boss", bossComp!.BossPrototype.Id), ("chance", $"{bossComp.Chance * 100f:0.#}%"))
                : L("wh40k-world-events-gamerule-default-desc", ("id", proto.ID));

        var allowedInCurrent = !isKoronus || hasBossComp || proto.Components.ContainsKey("KoronusSectorRule");
        var whereShort = hasBossComp
            ? L("wh40k-world-events-where-boss-short")
            : isKoronus
                ? L("wh40k-world-events-where-station-blocked-short")
                : L("wh40k-world-events-where-station-short");

        var whereDetailed = hasBossComp
            ? L("wh40k-world-events-where-boss-detailed",
                ("systems", string.Join(", ", nonFootfallSystems.Select(FormatSystemDisplay))),
                ("minDist", (int) bossComp!.MinimumSpawnDistance),
                ("maxDist", (int) bossComp.MaximumSpawnDistance), ("chance", FormatChance(bossComp.Chance)))
            : L("wh40k-world-events-where-station-detailed");

        var settings = new List<WorldEventParameter>();
        if (hasBossComp)
        {
            settings.Add(new(L("wh40k-world-events-param-boss-proto"), bossComp!.BossPrototype.Id));
            settings.Add(new(L("wh40k-world-events-param-boss-chance"), FormatChance(bossComp.Chance)));
            settings.Add(new(L("wh40k-world-events-param-distance"), L("wh40k-world-events-val-boss-distance",
                ("min", (int) bossComp.MinimumSpawnDistance), ("max", (int) bossComp.MaximumSpawnDistance))));
            var staticBosses = _prototypes.EnumeratePrototypes<KoronusSystemPrototype>()
                .Where(system => system.BossPrototype == bossComp.BossPrototype)
                .Select(system => $"{FormatSystemDisplay(system.ID)} ({system.BossPosition.X:0}, {system.BossPosition.Y:0})")
                .ToArray();
            if (staticBosses.Length > 0)
                settings.Add(new(L("wh40k-world-events-param-static-boss"), string.Join(", ", staticBosses)));
        }

        if (stationEvent != null)
        {
            settings.Add(new(L("wh40k-world-events-param-weight"), stationEvent.Weight.ToString("0.##", CultureInfo.InvariantCulture)));
            settings.Add(new(L("wh40k-world-events-param-earliest"), Minutes(stationEvent.EarliestStart)));
            settings.Add(new(L("wh40k-world-events-param-cooldown"), Minutes(stationEvent.ReoccurrenceDelay)));
            settings.Add(new(L("wh40k-world-events-param-players"), $"{stationEvent.MinimumPlayers}–{stationEvent.MaximumPlayers}"));
            if (stationEvent.MaxOccurrences is { } maxOcc)
                settings.Add(new(L("wh40k-world-events-param-max-occ"), maxOcc.ToString(CultureInfo.InvariantCulture)));
            if (stationEvent.Duration is { } dur)
                settings.Add(new(L("wh40k-world-events-param-duration"), Seconds(dur.TotalSeconds)));
        }

        var chanceText = hasBossComp
            ? L("wh40k-world-events-val-chance", ("chance", FormatChance(bossComp!.Chance)))
            : stationEvent != null
                ? L("wh40k-world-events-card-weight", ("weight", stationEvent.Weight.ToString("0.#")))
                : "GameRule";

        var availNote = allowedInCurrent
            ? L("wh40k-world-events-avail-auto")
            : L("wh40k-world-events-avail-blocked-koronus");

        return new WorldEventCatalogItem(
            hasBossComp ? $"boss:{proto.ID}" : $"rule:{proto.ID}",
            proto.ID,
            WorldEventCategory.BossAndGameRule,
            hasBossComp ? WorldEventControlKind.BossEncounter : WorldEventControlKind.GameRule,
            title,
            desc,
            whereShort,
            whereDetailed,
            chanceText,
            allowedInCurrent,
            availNote,
            settings.ToArray(),
            hasBossComp ? nonFootfallSystems : [],
            null,
            IsRouteScoped: false,
            SupportsMaterializeNearAdmin: false,
            [],
            DefaultDurationSeconds: 0);
    }

    private WorldEventCatalogDynamicState[] BuildDynamicCatalogStates(
        WorldActiveActivityInfo[] activeActivities,
        WorldShuttleInfo[] shuttles,
        WorldArrivalStatusInfo[] arrivals,
        WorldActiveBossInfo[] bosses,
        WorldActiveGameRuleInfo[] rules,
        WorldChaosDungeonStatus dungeon,
        WorldSurfaceWeatherInfo[] weathers)
    {
        var states = new List<WorldEventCatalogDynamicState>(128);

        foreach (var incident in Enum.GetValues<KoronusWarpIncident>())
        {
            if (incident == KoronusWarpIncident.None)
                continue;
            var count = shuttles.Count(s => s.ActiveIncident == incident || s.PlannedIncident == incident);
            states.Add(new WorldEventCatalogDynamicState($"warp:{incident}", count, 0, 0));
        }

        foreach (var template in _prototypes.EnumeratePrototypes<KoronusActivityTemplatePrototype>())
        {
            var activeCount = activeActivities.Count(a => a.TemplateId == template.ID);
            var effWeight = _director.GetAdminEffectiveWeight(template);
            var cd = _director.GetAdminCooldownSecondsLeft(template.ID, template.Cooldown);
            states.Add(new WorldEventCatalogDynamicState($"activity:{template.ID}", activeCount, effWeight, cd));
        }

        foreach (var arrival in _prototypes.EnumeratePrototypes<KoronusArrivalPrototype>())
        {
            var count = arrivals.Count(a => a.TemplateId == arrival.ID && a.ActiveOrIncoming);
            states.Add(new WorldEventCatalogDynamicState($"arrival:{arrival.ID}", count, 0, 0));
        }

        states.Add(new WorldEventCatalogDynamicState("dungeon:ChaosDungeon", dungeon.Instances.Length, 0, dungeon.RefreshSecondsLeft));

        foreach (var schedule in _prototypes.EnumeratePrototypes<WeatherSchedulePrototype>())
        {
            var count = weathers.Count(w => w.ScheduleId == schedule.ID && w.CurrentWeather != "-");
            states.Add(new WorldEventCatalogDynamicState($"weather:{schedule.ID}", count, 0, 0));
        }

        foreach (var proto in CatalogGameRules)
        {
            if (proto.TryComp<Wh40kBossEncounterRuleComponent>(out var bossComp, EntityManager.ComponentFactory))
            {
                var count = bosses.Count(b => b.PrototypeId == bossComp.BossPrototype.Id && !b.Dead);
                states.Add(new WorldEventCatalogDynamicState($"boss:{proto.ID}", count, 0, 0));
            }
            else if (proto.HasComponent<StationEventComponent>(EntityManager.ComponentFactory))
            {
                var count = rules.Count(r => r.PrototypeId == proto.ID);
                states.Add(new WorldEventCatalogDynamicState($"rule:{proto.ID}", count, 0, 0));
            }
        }

        return states.ToArray();
    }

    private WorldActiveActivityInfo[] BuildActiveActivities()
    {
        var list = new List<WorldActiveActivityInfo>();
        foreach (var inst in _director.GetActiveInstances())
        {
            var title = inst.TemplateId;
            var exec = KoronusActivityExecutionKind.None;
            if (_prototypes.TryIndex<KoronusActivityTemplatePrototype>(inst.TemplateId, out var tmpl))
            {
                title = KoronusLocalization.GetString(tmpl.TitleLocId);
                exec = tmpl.Execution;
            }

            var targetLabel = inst.RouteFromSystem != null
                ? $"{FormatSystemDisplay(inst.RouteFromSystem)} → {FormatSystemDisplay(inst.RouteToSystem ?? "")}"
                : FormatSystemDisplay(inst.SystemId);
            var left = Math.Max(0, (int) Math.Ceiling((inst.ExpiresAt - _timing.CurTime).TotalSeconds));
            var tpTarget = default(NetEntity);
            if (_setPieceExecutor.TryGetSpawnedActivityGrid(inst.Id, out var grid) && Exists(grid))
                tpTarget = GetNetEntity(grid);
            else if (inst.Objective is { } obj && Exists(obj))
                tpTarget = GetNetEntity(obj);

            list.Add(new WorldActiveActivityInfo(
                inst.Id,
                inst.TemplateId,
                title,
                targetLabel,
                inst.SystemId,
                inst.State,
                exec,
                left,
                inst.Objective is { } o && Exists(o),
                tpTarget));
        }

        return list.ToArray();
    }

    private WorldActivityHistoryInfo[] BuildRecentHistory()
    {
        var list = new List<WorldActivityHistoryInfo>();
        foreach (var entry in _director.GetAdminRecentHistory(20))
        {
            var title = _prototypes.TryIndex<KoronusActivityTemplatePrototype>(entry.TemplateId, out var tmpl)
                ? KoronusLocalization.GetString(tmpl.TitleLocId)
                : entry.TemplateId;
            var targetLabel = entry.RouteFromSystem != null
                ? $"{FormatSystemDisplay(entry.RouteFromSystem)} → {FormatSystemDisplay(entry.RouteToSystem ?? "")}"
                : FormatSystemDisplay(entry.SystemId);
            var agoSec = Math.Max(0, (int) (_timing.CurTime - entry.OccurredAt).TotalSeconds);
            list.Add(new WorldActivityHistoryInfo(
                entry.InstanceId,
                entry.TemplateId,
                title,
                targetLabel,
                entry.Reason.ToString(),
                $"-{agoSec / 60}m {agoSec % 60:00}s"));
        }

        return list.ToArray();
    }

    private WorldShuttleInfo[] BuildShuttles()
    {
        var livingCrew = CountLivingCrewByGrid();
        var shuttles = new List<WorldShuttleInfo>();
        var query = AllEntityQuery<MapGridComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (HasComp<MapComponent>(uid) ||
                HasComp<KoronusActivityOwnedComponent>(uid) ||
                HasComp<KoronusArrivalGridComponent>(uid) ||
                _safety.HasRule(uid, KoronusSafetyRule.StationProtection))
            {
                continue;
            }

            if (!_warp.IsAdminShuttleTarget(uid))
                continue;

            var warpState = _warp.GetAdminState(uid);
            var inFtl = HasComp<FTLComponent>(uid);
            var crew = livingCrew.GetValueOrDefault(uid);
            var name = Name(uid);
            if (string.IsNullOrWhiteSpace(name))
                name = uid.ToString();
            var loc = DescribeMapLocation(xform.MapID);
            shuttles.Add(new WorldShuttleInfo(
                GetNetEntity(uid),
                name,
                loc,
                inFtl,
                _warp.IsShuttleInProtectedZone(uid),
                crew,
                warpState.ActiveIncident,
                warpState.PlannedIncident,
                warpState.Risk,
                warpState.Triggered,
                warpState.WaveSpawned,
                warpState.Resolved,
                warpState.SecondsLeft,
                warpState.AliveBoarders));
        }

        return shuttles
            .OrderByDescending(x => x.ActiveIncident != KoronusWarpIncident.None || x.PlannedIncident != KoronusWarpIncident.None)
            .ThenByDescending(x => x.LivingCrew)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private Dictionary<EntityUid, int> CountLivingCrewByGrid()
    {
        var counts = new Dictionary<EntityUid, int>();
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is { Valid: true } body &&
                !HasComp<GhostComponent>(body) &&
                TryComp<MobStateComponent>(body, out var mob) &&
                mob.CurrentState == MobState.Alive &&
                TryComp(body, out TransformComponent? xform) &&
                xform.GridUid is { } grid)
            {
                counts[grid] = counts.GetValueOrDefault(grid) + 1;
            }
        }

        return counts;
    }

    private WorldArrivalStatusInfo[] BuildArrivals()
    {
        var list = new List<WorldArrivalStatusInfo>();
        foreach (var (key, state) in _arrivals.States)
        {
            var nextSec = Math.Max(0, (int) Math.Ceiling((state.NextAt - _timing.CurTime).TotalSeconds));
            var arrSec = state.ArrivalAt is { } arr
                ? Math.Max(0, (int) Math.Ceiling((arr - _timing.CurTime).TotalSeconds))
                : -1;
            var depSec = state.DepartureAt is { } dep
                ? Math.Max(0, (int) Math.Ceiling((dep - _timing.CurTime).TotalSeconds))
                : -1;
            var firstGrid = state.Grids.FirstOrDefault(Exists);

            list.Add(new WorldArrivalStatusInfo(
                key.System,
                FormatSystemDisplay(key.System),
                key.Kind,
                state.Settings.ID,
                nextSec,
                arrSec,
                depSec,
                state.LeaseId != 0,
                state.Grids.Count(Exists),
                firstGrid != default ? GetNetEntity(firstGrid) : default));
        }

        return list
            .OrderByDescending(a => a.ActiveOrIncoming)
            .ThenBy(a => a.NextSeconds)
            .ToArray();
    }

    private WorldActiveBossInfo[] BuildActiveBosses()
    {
        var list = new List<WorldActiveBossInfo>();
        var query = AllEntityQuery<Wh40kBossComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out _, out var xform, out var meta))
        {
            if (TerminatingOrDeleted(uid) || HasComp<ChaosDungeonArenaMemberComponent>(uid))
                continue;
            var dead = TryComp<MobStateComponent>(uid, out var mob) && mob.CurrentState == MobState.Dead;

            var pos = _transform.GetWorldPosition(xform);
            list.Add(new WorldActiveBossInfo(
                GetNetEntity(uid),
                meta.EntityPrototype?.ID ?? "Wh40kBoss",
                meta.EntityName,
                DescribeMapLocation(xform.MapID),
                xform.MapID,
                $"({pos.X:0}, {pos.Y:0})",
                dead));
        }

        return list.ToArray();
    }

    private WorldActiveGameRuleInfo[] BuildActiveGameRules()
    {
        var list = new List<WorldActiveGameRuleInfo>();
        foreach (var uid in _ticker.GetActiveGameRules())
        {
            var protoId = MetaData(uid).EntityPrototype?.ID ?? uid.ToString();
            var isScheduler = TryComp<BasicStationEventSchedulerComponent>(uid, out var sched);
            var nextSec = isScheduler && sched != null ? Math.Max(0, (int) Math.Ceiling(sched.TimeUntilNextEvent)) : -1;
            list.Add(new WorldActiveGameRuleInfo(
                GetNetEntity(uid),
                protoId,
                Name(uid),
                isScheduler,
                nextSec,
                !HasComp<KoronusSectorRuleComponent>(uid)));
        }

        return list.ToArray();
    }

    private WorldSurfaceWeatherInfo[] BuildSurfaceWeathers()
    {
        var list = new List<WorldSurfaceWeatherInfo>();
        var query = AllEntityQuery<KoronusPlanetSurfaceMapComponent, MapComponent>();
        while (query.MoveNext(out var mapUid, out var surface, out var mapComp))
        {
            TryComp<WeatherScheduleComponent>(mapUid, out var sched);
            TryComp<WolfWeatherMapComponent>(mapUid, out var weatherComp);

            var now = _wolfWeather.GetWeatherTime(mapUid);
            var active = weatherComp != null ? SharedWolfWeatherSystem.GetCurrent(weatherComp) : null;
            var current = active?.Weather.Id ?? "-";
            var weatherSec = active?.End is { } end
                ? Math.Max(0, (int) Math.Ceiling((end - now).TotalSeconds))
                : -1;
            var nextSec = sched is { Schedule: not null, Waiting: false }
                ? Math.Max(0, (int) Math.Ceiling((sched.NextChange - now).TotalSeconds))
                : -1;

            list.Add(new WorldSurfaceWeatherInfo(
                mapComp.MapId,
                surface.SurfaceId,
                FormatSurfaceIdDisplay(surface.SurfaceId),
                FormatSystemDisplay(surface.SystemId),
                sched?.Schedule?.Id ?? "-",
                current,
                weatherSec,
                nextSec,
                _maps.IsPaused(mapComp.MapId),
                GetNetEntity(mapUid)));
        }

        return list
            .OrderByDescending(w => w.CurrentWeather != "-")
            .ThenBy(w => w.SystemId, StringComparer.Ordinal)
            .ThenBy(w => w.SurfaceName, StringComparer.Ordinal)
            .ToArray();
    }

    private WorldSectorSystemOverview[] BuildSystemsOverview()
    {
        var activitiesBySystem = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var template in _prototypes.EnumeratePrototypes<KoronusActivityTemplatePrototype>())
        {
            if (!KoronusActivityRuntimePolicy.TryGetSetPieceSystem(template.Execution, out var systemId))
                continue;
            if (!activitiesBySystem.TryGetValue(systemId, out var titles))
                activitiesBySystem.Add(systemId, titles = new List<string>());
            titles.Add(KoronusLocalization.GetString(template.TitleLocId));
        }

        var planetsBySystem = _prototypes.EnumeratePrototypes<KoronusCelestialBodyPrototype>()
            .Where(b => b.BodyType != KoronusCelestialBodyType.Star)
            .GroupBy(b => b.System.Id)
            .ToDictionary(g => g.Key, g => g.ToArray());

        var list = new List<WorldSectorSystemOverview>();
        foreach (var sys in _prototypes.EnumeratePrototypes<KoronusSystemPrototype>()
                     .Where(s => s.Enabled || s.BossPrototype != null)
                     .OrderByDescending(s => s.Enabled)
                     .ThenBy(s => s.ID, StringComparer.Ordinal))
        {
            var loaded = _sector.TryGetSystemMap(sys.ID, out var mapId);
            var paused = loaded && _maps.IsPaused(mapId);
            var actEligible = KoronusActivityRuntimePolicy.IsSystemEligible(sys.ID, sys.Enabled, sys.ActivityEligible);
            var arrEligible = _prototypes.TryIndex(sys.Sector, out var sector) && KoronusArrivalPolicy.IsEligible(sys, sector.StartSystem.Id);
            var bossEligible = sys.Enabled && sys.ID != "Footfall";

            var fixedItems = new List<string>();
            if (sys.BossPrototype is { } boss)
                fixedItems.Add(L("wh40k-world-events-val-static-boss", ("boss", boss.Id),
                    ("coordinates", $"({sys.BossPosition.X:0}, {sys.BossPosition.Y:0})")));
            if (activitiesBySystem.TryGetValue(sys.ID, out var activityTitles))
                fixedItems.AddRange(activityTitles);
            if (_prototypes.TryIndex<KoronusCelestialBodyPrototype>(ChaosDungeonSystem.BodyId, out var dungeonBody) && dungeonBody.System.Id == sys.ID)
                fixedItems.Add(L("wh40k-world-events-chaos-dungeon-title"));

            planetsBySystem.TryGetValue(sys.ID, out var bodies);
            var planetsSummary = bodies is { Length: > 0 }
                ? string.Join(", ", bodies.Select(b =>
                    b.Surface != null
                        ? $"{KoronusLocalization.GetString(b.DisplayName)} [{b.Surface.Value.Id}]"
                        : KoronusLocalization.GetString(b.DisplayName)))
                : "—";

            var safety = sys.SafetyProfile?.Id ?? (sys.InitialGridSafetyProfile != null
                ? L("wh40k-world-events-val-outpost", ("profile", sys.InitialGridSafetyProfile.Value.Id), ("radius", (int) sys.InitialGridSafetyRadius))
                : L("wh40k-world-events-val-open-space"));

            list.Add(new WorldSectorSystemOverview(
                sys.ID,
                FormatSystemDisplay(sys.ID),
                loaded ? mapId : MapId.Nullspace,
                loaded,
                paused,
                actEligible,
                arrEligible,
                bossEligible,
                safety,
                fixedItems.Count > 0 ? string.Join(" • ", fixedItems) : "—",
                planetsSummary));
        }

        return list.ToArray();
    }

    private WorldWarpRouteOverview[] BuildRoutesOverview()
    {
        var activityRoutes = _director.GetAdminEligibleRoutes().Select(route => route.ID).ToHashSet(StringComparer.Ordinal);
        var enabledSystems = _prototypes.EnumeratePrototypes<KoronusSystemPrototype>()
            .Where(s => s.Enabled)
            .Select(s => s.ID)
            .ToHashSet(StringComparer.Ordinal);

        var list = new List<WorldWarpRouteOverview>();
        foreach (var route in _prototypes.EnumeratePrototypes<KoronusRoutePrototype>()
                     .Where(r => r.Enabled && enabledSystems.Contains(r.From.Id) && enabledSystems.Contains(r.To.Id))
                     .OrderBy(r => r.ID, StringComparer.Ordinal))
        {
            var effectiveRisk = _sector.GetWarpRisk(route.From.Id, route.To.Id);
            var mult = _sector.GetWarpTravelTimeMultiplier(route.From.Id, route.To.Id);
            var chancePct = route.To.Id == "Footfall" ? 0 : (int) MathF.Round(KoronusWarpRoutePolicy.GetIncidentChance(effectiveRisk) * 100f);
            var values = new List<string>();
            var previous = 0f;
            foreach (var (incident, upperBound) in KoronusWarpRoutePolicy.GetIncidentDistribution(effectiveRisk))
            {
                values.Add($"{incident} {(upperBound - previous):0%}");
                previous = upperBound;
            }
            var incidents = string.Join(", ", values);
            if (route.To.Id == "Footfall" || route.Bidirectional && route.From.Id == "Footfall")
                incidents = L("wh40k-world-events-val-route-footfall", ("incidents", incidents));

            list.Add(new WorldWarpRouteOverview(
                route.ID,
                route.From.Id,
                FormatSystemDisplay(route.From.Id),
                route.To.Id,
                FormatSystemDisplay(route.To.Id),
                route.Bidirectional,
                activityRoutes.Contains(route.ID),
                route.RouteClass,
                effectiveRisk,
                chancePct,
                mult,
                incidents));
        }

        return list.ToArray();
    }

    private string DescribeMapLocation(MapId mapId)
    {
        if (_sector.TryGetSystemId(mapId, out var sysId))
            return $"{FormatSystemDisplay(sysId)} (Map {mapId})";
        if (_maps.TryGetMap(mapId, out var mapUid) &&
            TryComp<KoronusPlanetSurfaceMapComponent>(mapUid.Value, out var surface))
            return $"{FormatSystemDisplay(surface.SystemId)} / {FormatSurfaceIdDisplay(surface.SurfaceId)} (Map {mapId})";
        return $"Map {mapId}";
    }

    private string FormatSystemDisplay(string systemId)
    {
        if (_sector.TryGetSystemPrototype(systemId, out var sys))
        {
            var loc = KoronusLocalization.GetString(sys.DisplayName);
            return loc == systemId ? systemId : $"{loc} ({systemId})";
        }

        return systemId;
    }

    private string FormatSurfaceDisplay(KoronusPlanetSurfacePrototype surface) =>
        FormatSurfaceIdDisplay(surface.ID);

    private string FormatSurfaceIdDisplay(string surfaceId)
    {
        if (_prototypes.TryIndex<KoronusPlanetSurfacePrototype>(surfaceId, out var surf) &&
            _prototypes.TryIndex(surf.Planet, out var planet))
        {
            var loc = KoronusLocalization.GetString(planet.MapName);
            return $"{loc} ({surfaceId})";
        }

        return surfaceId;
    }

    private string Seconds(double seconds) => L("wh40k-world-events-val-seconds", ("seconds", seconds.ToString("0.#")));

    private string Minutes(double minutes) => L("wh40k-world-events-val-minutes", ("minutes", minutes.ToString("0.#")));

    private string SecondsRange(double minimum, double maximum) =>
        L("wh40k-world-events-val-seconds-range", ("min", minimum.ToString("0.#")), ("max", maximum.ToString("0.#")));

    private string MinutesRange(double minimum, double maximum) =>
        L("wh40k-world-events-val-minutes-range", ("min", minimum.ToString("0.#")), ("max", maximum.ToString("0.#")));

    private string LocalizeRisk(KoronusWarpRisk risk) => L($"wh40k-world-events-risk-{risk.ToString().ToLowerInvariant()}");

    private string L(string key, params (string, object)[] args) => Loc.GetString(key, args);
}
