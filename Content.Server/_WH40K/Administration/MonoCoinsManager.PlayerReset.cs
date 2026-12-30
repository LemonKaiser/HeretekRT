using Robust.Shared.Network;
using System.Threading.Tasks;

namespace Content.Server._Mono.MonoCoins;

public sealed partial class MonoCoinsManager
{
    public async Task InvalidateCachedBalance(NetUserId userId)
    {
        using var reservation = await ReserveAsync(userId);
        _cachedBalance.TryRemove(userId, out _);
    }
}
