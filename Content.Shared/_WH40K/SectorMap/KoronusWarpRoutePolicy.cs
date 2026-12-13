namespace Content.Shared._WH40K.SectorMap;

public enum KoronusWarpRisk : byte
{
    Stable,
    Dangerous,
    Unstable,
}

public enum KoronusWarpIncident : byte
{
    None,
    Turbulence,
    Rift,
    Boarders,
    Vertigo,
    Blackout,
    PsychicStorm,
    Hunt,
    CorrosiveBreach,
}

public static class KoronusWarpRoutePolicy
{
    private static readonly (KoronusWarpIncident Incident, float UpperBound)[] StableIncidents =
        [(KoronusWarpIncident.Turbulence, 0.5f), (KoronusWarpIncident.Vertigo, 1f)];

    private static readonly (KoronusWarpIncident Incident, float UpperBound)[] DangerousIncidents =
    [
        (KoronusWarpIncident.Rift, 0.35f),
        (KoronusWarpIncident.Blackout, 0.6f),
        (KoronusWarpIncident.PsychicStorm, 0.8f),
        (KoronusWarpIncident.Vertigo, 1f),
    ];

    private static readonly (KoronusWarpIncident Incident, float UpperBound)[] UnstableIncidents =
    [
        (KoronusWarpIncident.Boarders, 0.2f),
        (KoronusWarpIncident.Hunt, 0.35f),
        (KoronusWarpIncident.CorrosiveBreach, 0.5f),
        (KoronusWarpIncident.Rift, 0.7f),
        (KoronusWarpIncident.PsychicStorm, 0.85f),
        (KoronusWarpIncident.Blackout, 1f),
    ];

    public static IReadOnlyList<(KoronusWarpIncident Incident, float UpperBound)> GetIncidentDistribution(KoronusWarpRisk risk) => risk switch
    {
        KoronusWarpRisk.Dangerous => DangerousIncidents,
        KoronusWarpRisk.Unstable => UnstableIncidents,
        _ => StableIncidents,
    };

    public static KoronusWarpRisk GetRisk(string routeClass, int modifier = 0)
    {
        var risk = routeClass switch
        {
            "Dangerous" => 1,
            "Unstable" or "Forbidden" => 2,
            _ => 0,
        };
        return (KoronusWarpRisk) Math.Clamp(risk + modifier, 0, 2);
    }

    public static float GetIncidentChance(KoronusWarpRisk risk) => risk switch
    {
        KoronusWarpRisk.Dangerous => 0.45f,
        KoronusWarpRisk.Unstable => 0.8f,
        _ => 0.1f,
    };

    public static KoronusWarpIncident SelectIncident(KoronusWarpRisk risk, float chanceRoll, float kindRoll,
        string destination)
    {
        if (destination == "Footfall" || chanceRoll >= GetIncidentChance(risk))
            return KoronusWarpIncident.None;
        var distribution = GetIncidentDistribution(risk);
        foreach (var (incident, upperBound) in distribution)
        {
            if (kindRoll < upperBound)
                return incident;
        }

        return distribution[^1].Incident;
    }

    public static bool HasBreach(KoronusWarpIncident incident) => incident is
        KoronusWarpIncident.Rift or KoronusWarpIncident.Boarders or
        KoronusWarpIncident.Hunt or KoronusWarpIncident.CorrosiveBreach;

    public static IReadOnlyList<string> GetBoarders(KoronusWarpIncident incident) => incident switch
    {
        KoronusWarpIncident.Rift => Doppelganger,
        KoronusWarpIncident.Boarders => Runners,
        KoronusWarpIncident.Hunt => Hunters,
        KoronusWarpIncident.CorrosiveBreach => Spitters,
        _ => Array.Empty<string>(),
    };

    private static readonly string[] Doppelganger = ["MobWH40KWarpDoppelganger"];
    private static readonly string[] Runners = ["MobWH40KWarpRunner", "MobWH40KWarpRunner", "MobWH40KWarpRunner"];
    private static readonly string[] Hunters = ["MobWH40KWarpRunnerAlpha", "MobWH40KWarpRunner"];
    private static readonly string[] Spitters = ["MobWH40KWarpSpitter", "MobWH40KWarpDoppelganger"];

    public static string GetRouteClass(KoronusWarpRisk risk) => risk.ToString();
}
