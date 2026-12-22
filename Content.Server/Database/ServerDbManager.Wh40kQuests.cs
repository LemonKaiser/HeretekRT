using System.Threading;
using System.Threading.Tasks;
using Robust.Shared.Network;
using QuestProgress = Content.Server._WH40K.Quests.Wh40kQuestProgress;

namespace Content.Server.Database;

public partial interface IServerDbManager
{
    Task<QuestProgress> LoadWh40kQuestsAsync(NetUserId userId, CancellationToken cancel = default);
    Task<bool> SaveWh40kQuestsAsync(NetUserId userId, QuestProgress state, CancellationToken cancel = default);
    Task<bool> SaveWh40kQuestBattleAsync(IReadOnlyDictionary<NetUserId, QuestProgress> states, CancellationToken cancel = default);
}

public sealed partial class ServerDbManager
{
    public Task<QuestProgress> LoadWh40kQuestsAsync(NetUserId userId, CancellationToken cancel = default)
        => RunDbCommand(() => _db.LoadWh40kQuestsAsync(userId, cancel));

    public Task<bool> SaveWh40kQuestsAsync(NetUserId userId, QuestProgress state, CancellationToken cancel = default)
        => RunDbCommand(() => _db.SaveWh40kQuestsAsync(userId, state, cancel));

    public Task<bool> SaveWh40kQuestBattleAsync(IReadOnlyDictionary<NetUserId, QuestProgress> states, CancellationToken cancel = default)
        => RunDbCommand(() => _db.SaveWh40kQuestBattleAsync(states, cancel));
}
