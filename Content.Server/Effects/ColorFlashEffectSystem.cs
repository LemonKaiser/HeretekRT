using Content.Server._WH40K.Phantoms;
using Content.Shared.Effects;
using Robust.Shared.Player;

namespace Content.Server.Effects;

public sealed partial class ColorFlashEffectSystem : SharedColorFlashEffectSystem
{
    [Dependency] private Wh40kPhantomSystem _phantoms = default!;

    public override void RaiseEffect(Color color, List<EntityUid> entities, Filter filter)
    {
        var hasPrivate = false;
        foreach (var entity in entities)
        {
            if (_phantoms.IsPrivate(entity))
            {
                hasPrivate = true;
                break;
            }
        }

        if (!hasPrivate)
        {
            RaiseNetworkEvent(new ColorFlashEffectEvent(color, GetNetEntityList(entities)), filter);
            return;
        }

        foreach (var session in filter.Recipients)
        {
            var visible = new List<NetEntity>();
            foreach (var entity in entities)
            {
                if (!_phantoms.IsPrivate(entity) || _phantoms.IsVisibleTo(entity, session))
                    visible.Add(GetNetEntity(entity));
            }

            if (visible.Count > 0)
                RaiseNetworkEvent(new ColorFlashEffectEvent(color, visible), session);
        }
    }
}
