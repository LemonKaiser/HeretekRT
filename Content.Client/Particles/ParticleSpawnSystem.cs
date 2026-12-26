using Content.Shared.Particles;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.Particles;

/// <summary>
/// Creates cosmetic particle effects requested by the server through <see cref="SpawnParticlesEvent"/>.
/// </summary>
public sealed partial class ParticleSpawnSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        SubscribeNetworkEvent<SpawnParticlesEvent>(OnSpawnParticles);
        SubscribeNetworkEvent<CleanGroundParticlesEvent>(OnCleanGroundParticles);
    }

    private void OnCleanGroundParticles(CleanGroundParticlesEvent ev)
        => _particles.CleanGroundParticles(GetCoordinates(ev.Coordinates));

    private void OnSpawnParticles(SpawnParticlesEvent ev)
    {
        var coordinates = GetCoordinates(ev.Coordinates);
        if (ev.Count <= 0 || !_proto.Resolve(ev.Effect, out var prototype) ||
            !coordinates.IsValid(EntityManager) ||
            !ParticleSpawnLimits.TryNormalize(ev.Parameters, out var parameters))
            return;

        var mapCoordinates = _transform.ToMapCoordinates(coordinates);
        if (mapCoordinates.MapId == MapId.Nullspace)
            return;

        EntityUid? attachedEntity = null;
        // The burst can arrive before the first state for its source or after the source was consumed.
        // Its validated world coordinates still describe the impact in both cases.
        if (ev.AttachedEntity is { } attached && TryGetEntity(attached, out var entity) &&
            !TerminatingOrDeleted(entity.Value) && Transform(entity.Value).MapID == mapCoordinates.MapId)
            attachedEntity = entity.Value;

        var count = ParticleSpawnLimits.ClampEmitterCount(prototype, ev.Count);
        _particles.SpawnBurst(ev.Effect, mapCoordinates, count, parameters, attachedEntity);
    }
}
