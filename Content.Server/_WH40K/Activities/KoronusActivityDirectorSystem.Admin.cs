using System.Linq;
using Content.Server._WH40K.Activities.Components;
using Content.Server.NPC.HTN;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Activities.Prototypes;
using Content.Shared._WH40K.SectorMap.Prototypes;

namespace Content.Server._WH40K.Activities;

public sealed partial class KoronusActivityDirectorSystem
{
    public int GetAdminEffectiveWeight(KoronusActivityTemplatePrototype template)
    {
        if (!TryGetActiveComponent(out var component))
            return template.Weight;

        return template.Weight <= 0 ? 0 : GetTemplateWeight(component, template);
    }

    public int GetAdminCooldownSecondsLeft(string templateId, float cooldownSeconds)
    {
        if (cooldownSeconds <= 0f || !TryGetActiveComponent(out var component))
            return 0;

        var latest = component.History.LastOrDefault(entry => entry.TemplateId == templateId);
        if (latest == null)
            return 0;

        var remaining = (latest.OccurredAt + TimeSpan.FromSeconds(cooldownSeconds) - _timing.CurTime).TotalSeconds;
        return remaining > 0 ? (int) Math.Ceiling(remaining) : 0;
    }

    public List<KoronusActivityHistoryEntry> GetAdminRecentHistory(int limit = 25)
    {
        if (!TryGetActiveComponent(out var component))
            return [];

        return component.History.TakeLast(Math.Max(1, limit)).Reverse().ToList();
    }

    public bool TryAdminSetDayFocus(KoronusActivityDayFocus focus)
    {
        if (!TryGetActiveComponent(out var component) || !Enum.IsDefined(focus))
            return false;

        component.DayFocus = focus;
        RebuildPresentation(component);
        RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
        return true;
    }

    public bool TryAdminRollRandomActivity(out KoronusActivityRuntimeInstance? created)
    {
        created = null;
        if (!TryGetActiveComponent(out var component) ||
            component.Instances.Count >= KoronusActivityRuntimePolicy.MaximumActiveActivities)
            return false;

        if (!TryCreateActivity(component, out created))
            return false;

        ScheduleNextSpawn(component);
        RebuildPresentation(component);
        RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
        return true;
    }

    public List<KoronusRoutePrototype> GetAdminEligibleRoutes() => TryGetActiveComponent(out var component)
        ? GetEligibleRoutes(component, GetEligibleSystems(component))
        : [];

    public bool TryAdminStartActivity(
        string templateId,
        string? preferredSystemId,
        string? routeFrom,
        string? routeTo,
        int? lifetimeSeconds,
        out KoronusActivityRuntimeInstance? instance,
        out string errorKey,
        Func<KoronusActivityRuntimeInstance, bool>? materialize = null)
    {
        instance = null;
        errorKey = "";
        if (!TryGetActiveComponent(out var component) || component.Sector == null)
        {
            errorKey = "wh40k-world-events-err-no-director";
            return false;
        }

        if (!_prototypes.TryIndex<KoronusActivityTemplatePrototype>(templateId, out var template))
        {
            errorKey = "wh40k-world-events-err-bad-template";
            return false;
        }

        if (KoronusExpeditionCatalog.IsUnconfigured(template.Execution))
        {
            errorKey = "wh40k-world-events-err-unconfigured-expedition";
            return false;
        }

        var systems = GetEligibleSystems(component);
        if (systems.Count == 0)
        {
            errorKey = "wh40k-world-events-err-no-eligible-system";
            return false;
        }

        string resolvedSystem;
        string? resolvedFrom = null;
        string? resolvedTo = null;

        if (KoronusActivityRuntimePolicy.TryGetSetPieceSystem(template.Execution, out var fixedSystemId))
        {
            if (preferredSystemId != null && preferredSystemId != fixedSystemId)
            {
                errorKey = "wh40k-world-events-err-system-ineligible";
                return false;
            }
            if (systems.All(s => s.ID != fixedSystemId))
            {
                errorKey = "wh40k-world-events-err-fixed-system-unavailable";
                return false;
            }

            resolvedSystem = fixedSystemId;
        }
        else if (template.Family == KoronusActivityFamily.Route)
        {
            var routes = GetEligibleRoutes(component, systems);
            if (routes.Count == 0)
            {
                errorKey = "wh40k-world-events-err-no-eligible-route";
                return false;
            }

            KoronusRoutePrototype? chosenRoute;
            if (routeFrom != null || routeTo != null)
            {
                chosenRoute = routes.FirstOrDefault(r =>
                    (routeFrom == null || r.From.Id == routeFrom) && (routeTo == null || r.To.Id == routeTo) ||
                    r.Bidirectional && (routeFrom == null || r.To.Id == routeFrom) && (routeTo == null || r.From.Id == routeTo));
                if (chosenRoute == null)
                {
                    errorKey = "wh40k-world-events-err-route-ineligible";
                    return false;
                }
            }
            else
                chosenRoute = PickRoute(component, routes);

            var reversed = chosenRoute.Bidirectional &&
                           (routeFrom != null && chosenRoute.To.Id == routeFrom ||
                            routeTo != null && chosenRoute.From.Id == routeTo);
            resolvedFrom = routeFrom ?? (reversed ? chosenRoute.To.Id : chosenRoute.From.Id);
            resolvedTo = routeTo ?? (reversed ? chosenRoute.From.Id : chosenRoute.To.Id);
            resolvedSystem = systems.Any(s => s.ID == resolvedTo) ? resolvedTo : resolvedFrom;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(preferredSystemId))
            {
                var found = systems.FirstOrDefault(s => s.ID == preferredSystemId);
                if (found == null)
                {
                    errorKey = "wh40k-world-events-err-system-ineligible";
                    return false;
                }

                resolvedSystem = found.ID;
            }
            else
            {
                resolvedSystem = PickSystem(component, systems).ID;
            }
        }

        var candidate = CreateInstance(component, template, resolvedSystem, resolvedFrom, resolvedTo, lifetimeSeconds);
        candidate.AdminMaterializationPending = materialize != null;
        component.Instances.Add(candidate);
        if (materialize != null)
        {
            var accepted = false;
            try
            {
                accepted = materialize(candidate);
                if (!accepted)
                    return false;
            }
            finally
            {
                if (!accepted && component.Instances.Contains(candidate))
                    Archive(component, candidate, KoronusActivityTerminalReason.Abandoned);
            }
        }

        instance = candidate;
        RebuildPresentation(component);
        RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
        return true;
    }

    public bool TryAdminStopActivity(long instanceId, bool completed)
    {
        if (!TryGetActiveComponent(out var component))
            return false;

        var instance = component.Instances.FirstOrDefault(candidate => candidate.Id == instanceId);
        if (instance == null)
            return false;

        // Disable HTN AI on any owned NPCs before cleanup so they stop acting immediately.
        var htn = EntityManager.System<HTNSystem>();
        var npcs = EntityQueryEnumerator<KoronusActivityOwnedComponent, HTNComponent>();
        while (npcs.MoveNext(out var uid, out var marker, out var htnComp))
        {
            if (marker.InstanceId == instanceId && marker.Kind == KoronusActivityOwnedKind.Npc)
                htn.SetHTNEnabled((uid, htnComp), false);
        }

        var reason = !completed
            ? KoronusActivityTerminalReason.Abandoned
            : instance.ThreatState != KoronusActivityThreatState.None
                ? KoronusActivityTerminalReason.Defeated
                : KoronusActivityTerminalReason.Completed;

        if (!Archive(component, instance, reason))
            return false;

        RebuildPresentation(component);
        RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
        return true;
    }
}
