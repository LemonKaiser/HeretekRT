using Content.Server._Mono.Power;
using Content.Server.Ame.Components;
using Content.Server.Ame.EntitySystems;
using Content.Server.Power.Generator;
using Content.Server.Shuttles.Systems;
using Content.Shared._FarHorizons.Materials;
using Content.Shared._FarHorizons.Power.Generation.FissionGenerator;
using Content.Shared._WH40K.ShipFuel;
using Content.Shared.Atmos;
using Content.Shared.Power.Generator;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.ShipFuel;

public sealed partial class Wh40kShipFuelSystem : EntitySystem
{
    [Dependency] private GeneratorSystem _generator = default!;
    [Dependency] private AmeControllerSystem _ame = default!;
    [Dependency] private ShuttleConsoleSystem _consoles = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<EntityUid, Wh40kShipFuelReading> _readings = new();
    private TimeSpan _nextSample;

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextSample)
            return;

        _nextSample = _timing.CurTime + TimeSpan.FromSeconds(1);
        _readings.Clear();

        var activeInterfaces = EntityQueryEnumerator<ActiveUserInterfaceComponent, UserInterfaceComponent>();
        while (activeInterfaces.MoveNext(out var helm, out _, out var ui))
        {
            if (!_ui.IsUiOpen((helm, ui), ShuttleConsoleUiKey.Key))
                continue;

            Wh40kShipFuelReading? reading = null;
            if (TryComp<TransformComponent>(_consoles.GetDroneConsole(helm), out var xform) && xform.GridUid is { } grid)
            {
                if (!_readings.TryGetValue(grid, out var sample))
                {
                    sample = ReadGrid(grid);
                    _readings.Add(grid, sample);
                }

                reading = sample;
            }

            _ui.ServerSendUiMessage((helm, ui), ShuttleConsoleUiKey.Key, new Wh40kShipFuelMessage(reading));
        }
    }

    public Wh40kShipFuelReading ReadGrid(EntityUid grid)
    {
        var sources = 0;
        var unknown = 0;
        var reserve = 0f;
        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var uid))
        {
            if (!Transform(uid).Anchored || TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid))
                continue;

            float? fraction;
            if (HasComp<FuelGeneratorComponent>(uid))
                fraction = _generator.GetLocalFuelFraction(uid);
            else if (TryComp<AmeControllerComponent>(uid, out var controller))
                fraction = _ame.GetLocalFuelFraction(controller);
            else if (TryComp<NuclearReactorComponent>(uid, out var reactor))
                fraction = ReadReactor(reactor);
            else if (TryComp<PlasmaTurbineComponent>(uid, out var turbine))
                fraction = ReadTurbineReserve(uid, turbine);
            else
                continue;

            sources++;
            if (fraction is { } known)
                reserve += known;
            else
                unknown++;
        }

        return new Wh40kShipFuelReading(sources > unknown ? reserve / (sources - unknown) : 0f, sources, unknown);
    }

    private float? ReadTurbineReserve(EntityUid uid, PlasmaTurbineComponent turbine)
    {
        if (turbine.Reserve is not { } reserve || MetaData(uid).EntityPrototype is not { } prototype ||
            !prototype.TryComp<PlasmaTurbineComponent>(out var configured, EntityManager.ComponentFactory) ||
            configured.Reserve is not { } initialReserve)
            return null;

        var capacity = initialReserve.GetMoles(Gas.Plasma);
        var remaining = reserve.GetMoles(Gas.Plasma);
        if (!float.IsFinite(capacity) || capacity <= 0f || !float.IsFinite(remaining))
            return null;

        return Math.Clamp(remaining / capacity, 0f, 1f);
    }

    private float? ReadReactor(NuclearReactorComponent reactor)
    {
        if (reactor.Melted)
            return 0f;
        if (reactor.ComponentGrid == null)
            return null;

        var remaining = 0f;
        var capacity = 0f;
        foreach (var rod in reactor.ComponentGrid)
        {
            if (rod == null || !rod.HasRodType(ReactorPartComponent.RodTypes.FuelRod))
                continue;
            if (!_prototypes.TryIndex(rod.Material, out var material))
                return null;

            var fresh = FuelActivity(material.Properties);
            var current = FuelActivity(rod.Properties ?? material.Properties);
            if (!float.IsFinite(fresh) || !float.IsFinite(current))
                return null;

            capacity += fresh;
            if (!rod.Melted)
                remaining += Math.Clamp(current, 0f, fresh);
        }

        return capacity > 0f ? remaining / capacity : 0f;
    }

    private static float FuelActivity(MaterialProperties material)
    {
        // Each unit of neutron-active fuel also produces half a unit of ordinary active fuel.
        return 1.5f * Math.Max(0f, material.NeutronRadioactivity) + Math.Max(0f, material.Radioactivity);
    }
}
