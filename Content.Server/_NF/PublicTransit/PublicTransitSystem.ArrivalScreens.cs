using Content.Server._NF.PublicTransit.Components;
using Content.Server.Screens.Components;
using Content.Server.Shuttles.Components;
using Content.Shared._NF.CCVar;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;
using Content.Shared.TextScreen;

namespace Content.Server._NF.PublicTransit;

[RegisterComponent]
public sealed partial class TransitArrivalScreenComponent : Component;

public sealed partial class PublicTransitSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private TimeSpan _nextArrivalScreenUpdate;

    private void UpdateArrivalScreens(TimeSpan now)
    {
        if (now < _nextArrivalScreenUpdate)
            return;

        _nextArrivalScreenUpdate = now + TimeSpan.FromSeconds(1);
        var screens = EntityQueryEnumerator<TransitArrivalScreenComponent, TransformComponent>();
        var shuttles = EntityQueryEnumerator<TransitShuttleComponent, ShuttleComponent>();
        var shuttle = EntityUid.Invalid;
        TransitShuttleComponent? transit = null;
        if (Enabled && shuttles.MoveNext(out var uid, out var route, out _))
        {
            shuttle = uid;
            transit = route;
        }

        while (screens.MoveNext(out var screen, out _, out var transform))
        {
            var label = Loc.GetString("public-transit-screen-idle");
            TimeSpan? arrival = null;
            if (transit != null && transform.GridUid is { } station && StationList.Contains(station))
            {
                if (!transit.InTransit && transit.CurrentStation == station && _dockSystem.AreGridsDocked(shuttle, station))
                    label = Loc.GetString("public-transit-screen-docked");
                else
                    arrival = GetStopArrival(station, transit, CompOrNull<FTLComponent>(shuttle), now);
            }

            _appearance.SetData(screen, TextScreenVisuals.DefaultText, label);
            _appearance.SetData(screen, TextScreenVisuals.ScreenText, arrival != null ? ShuttleTimerMasks.ETA : label);
            _appearance.SetData(screen, TextScreenVisuals.TargetTime, arrival ?? TimeSpan.Zero);
        }
    }

    private TimeSpan? GetStopArrival(EntityUid station, TransitShuttleComponent transit, FTLComponent? ftl, TimeSpan now)
    {
        var wait = TimeSpan.FromSeconds(_cfgManager.GetCVar(NFCCVars.PublicTransitWaitTime));
        var dwell = wait > transit.LastArrivalCooldown ? wait : transit.LastArrivalCooldown;
        var arrivalPhase = TimeSpan.FromSeconds(_shuttles.DefaultArrivalTime);
        var futureFlight = TimeSpan.FromSeconds(_shuttles.DefaultStartupTime + Math.Max(FlyTime, _shuttles.DefaultArrivalTime));
        var phaseEnd = ftl != null && ftl.StateTime.End > now ? ftl.StateTime.End : now;
        TimeSpan departure;

        if (transit.InTransit)
        {
            var currentArrival = ftl?.State switch
            {
                FTLState.Starting => phaseEnd + TimeSpan.FromSeconds(Math.Max(ftl.TravelTime, _shuttles.DefaultArrivalTime)),
                FTLState.Travelling => phaseEnd + arrivalPhase,
                FTLState.Arriving => phaseEnd,
                _ => (TimeSpan?) null,
            };

            if (currentArrival == null || transit.CurrentStation == station)
                return currentArrival;

            departure = currentArrival.Value + dwell;
        }
        else
        {
            departure = transit.NextTransfer > phaseEnd ? transit.NextTransfer : phaseEnd;
        }

        if (!StationList.Contains(transit.NextStation))
            return null;

        var arrival = departure + futureFlight;
        if (transit.NextStation == station)
            return arrival;

        // NextStation is already reserved. Counter points to the stop after it.
        var startIndex = Counter < StationList.Count ? Counter : 0;
        for (var offset = 0; offset < StationList.Count; offset++)
        {
            arrival += dwell + futureFlight;
            if (StationList[(startIndex + offset) % StationList.Count] == station)
                return arrival;
        }

        return null;
    }
}
