using Content.Shared.Light.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;

namespace Content.Shared._WH40K.Weather;

public abstract partial class SharedWolfWeatherSystem
{
    [Dependency] private SharedContainerSystem _warmthContainer = default!;

    /// <summary>
    /// Returns the speed of active weather's wind reaching a body.
    /// </summary>
    public float GetExposedWindSpeed(EntityUid body, TransformComponent xform)
    {
        if (xform.MapUid is not { } mapUid
            || !TryComp(mapUid, out WolfWeatherMapComponent? weather)
            || GetCurrent(weather) is not { } current
            || _warmthContainer.IsEntityOrParentInContainer(body)
            || xform.GridUid is not { } gridUid
            || !TryComp(gridUid, out MapGridComponent? grid))
        {
            return 0f;
        }

        TryComp(gridUid, out RoofComponent? roof);
        if (!IsExposed((gridUid, grid, roof), _map.GetTileRef(gridUid, grid, xform.Coordinates)))
            return 0f;

        return weather.Wind.Length() * GetStrength(current, GetWeatherTime(mapUid));
    }
}
