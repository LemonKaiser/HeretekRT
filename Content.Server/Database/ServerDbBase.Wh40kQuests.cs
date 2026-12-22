using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._WH40K.Quests;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Network;
using QuestProgress = Content.Server._WH40K.Quests.Wh40kQuestProgress;

namespace Content.Server.Database;

public abstract partial class ServerDbBase
{
    public async Task<QuestProgress> LoadWh40kQuestsAsync(NetUserId userId, CancellationToken cancel)
    {
        await using var guard = await GetDb(cancel);
        var row = await guard.DbContext.Wh40kQuestProgresses.AsNoTracking()
            .SingleOrDefaultAsync(progress => progress.UserId == userId.UserId, cancel);
        return row == null
            ? new QuestProgress(0, new())
            : new QuestProgress(row.Revision, JsonSerializer.Deserialize<List<Wh40kQuestAttempt>>(row.AttemptsJson)
                ?? throw new JsonException($"Missing quest progress for {userId}."));
    }

    public Task<bool> SaveWh40kQuestsAsync(NetUserId userId, QuestProgress state, CancellationToken cancel)
        => SaveWh40kQuestBattleAsync(new Dictionary<NetUserId, QuestProgress> { [userId] = state }, cancel);

    public Task<bool> SaveWh40kQuestBattleAsync(IReadOnlyDictionary<NetUserId, QuestProgress> states, CancellationToken cancel)
    {
        return WriteWh40kTransactionAsync(async db =>
        {
            var ids = states.Keys.Select(user => user.UserId).ToArray();
            var rows = await db.Wh40kQuestProgresses.Where(value => ids.Contains(value.UserId))
                .ToDictionaryAsync(value => value.UserId, cancel);
            if (states.Any(pair => (rows.GetValueOrDefault(pair.Key.UserId)?.Revision ?? 0) != pair.Value.Revision))
                return false;

            foreach (var (user, state) in states)
            {
                if (!rows.TryGetValue(user.UserId, out var row))
                {
                    row = new Wh40kQuestProgress { UserId = user.UserId };
                    db.Wh40kQuestProgresses.Add(row);
                }
                row.AttemptsJson = JsonSerializer.Serialize(state.Attempts);
                row.Revision = checked(state.Revision + 1);
            }
            return true;
        }, cancel);
    }
}
