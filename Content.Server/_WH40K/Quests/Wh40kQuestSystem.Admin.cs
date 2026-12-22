using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Shared._WH40K.Quests;
using Content.Shared.Database;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    private const int AdminMaxSaveRetries = 3;

    [Dependency] private IAdminLogManager _adminLog = default!;

    public async Task<Wh40kQuestAdminSnapshot> GetAdminStatusAsync(NetUserId user, string? questId = null)
    {
        Wh40kQuestProgress state;
        if (_accounts.TryGetValue(user, out var cached) && cached.State != null)
            state = cached.State;
        else
            state = await _db.LoadWh40kQuestsAsync(user);

        var online = _players.TryGetSessionById(user, out var session) &&
                     session.Status is not (SessionStatus.Disconnected or SessionStatus.Zombie);
        var activeScenes = 0;
        var activeLoans = 0;
        foreach (var ((owner, _), scene) in _scenes)
        {
            if (owner != user)
                continue;
            activeScenes++;
            activeLoans += scene.Loans.Count;
        }

        var attempts = string.IsNullOrWhiteSpace(questId)
            ? state.Attempts.ToArray()
            : state.Attempts.Where(attempt => string.Equals(attempt.QuestId, questId, StringComparison.Ordinal)).ToArray();

        return new Wh40kQuestAdminSnapshot(state.Revision, online, activeScenes, activeLoans, attempts);
    }

    public Task<Wh40kQuestAdminResult> AdminGrantQuestAsync(NetUserId user, string questId, ICommonSession? admin, string reason)
    {
        if (!TryQuest(questId, out var quest))
            return Task.FromResult(new Wh40kQuestAdminResult(false, $"Unknown or invalid quest '{questId}'."));

        return RunAdminAsync(user, async account =>
        {
            for (var retry = 0; retry < AdminMaxSaveRetries; retry++)
            {
                var state = account.State!;
                if (state.Attempts.Any(value => value.QuestId == quest.ID && value.IsOpen))
                    return new Wh40kQuestAdminResult(false, $"Player already has an open attempt for '{quest.ID}'.");

                var now = DateTime.UtcNow;
                var attempt = new Wh40kQuestAttempt(Guid.NewGuid(), quest.ID, quest.Version, Period(quest.Repeat, now), now, quest.Stages[0].Id)
                {
                    LastServerEpoch = _persistentInventory.ServerEpoch.Value,
                };
                attempt = EnterStage(attempt, quest, quest.Stages[0]);

                var attempts = new List<Wh40kQuestAttempt>(state.Attempts) { attempt };
                if (!await SaveAccountStateAsync(user, account, attempts))
                    continue;

                if (quest.Loans.Count > 0 && TryActor(user, out var session, out var actor))
                    UpdateLoans(user, session, actor, attempt.Id, Scene(user, attempt.Id, attempt.StageId), quest, quest.Stages[0]);

                LogAdminQuestAction(admin, user, "granted", quest.ID, attempt.Id, reason);
                return new Wh40kQuestAdminResult(true, $"Granted quest '{quest.ID}' (attempt {attempt.Id:N}, stage '{attempt.StageId}').");
            }

            return new Wh40kQuestAdminResult(false, $"Conflict while granting quest '{quest.ID}'.");
        });
    }

    public Task<Wh40kQuestAdminResult> AdminCompleteQuestAsync(NetUserId user, string questId, ICommonSession? admin, string reason)
    {
        if (!TryQuest(questId, out var quest))
            return Task.FromResult(new Wh40kQuestAdminResult(false, $"Unknown or invalid quest '{questId}'."));

        return RunAdminAsync(user, async account =>
        {
            for (var retry = 0; retry < AdminMaxSaveRetries; retry++)
            {
                var attempt = account.State!.Attempts.LastOrDefault(value => value.QuestId == quest.ID && value.IsOpen);
                if (attempt == null)
                    return new Wh40kQuestAdminResult(false, $"Player has no open attempt for '{quest.ID}'.");

                if (!await CompleteAsync(user, account, attempt with { Deadline = null, DisconnectDeadline = null }, quest))
                    continue;

                ClearWorld(user, attempt.Id);
                if (account.Tracked == attempt.Id)
                    account.Tracked = null;

                LogAdminQuestAction(admin, user, "completed", quest.ID, attempt.Id, reason);
                return new Wh40kQuestAdminResult(true, $"Completed quest '{quest.ID}' (attempt {attempt.Id:N}).");
            }

            return new Wh40kQuestAdminResult(false, $"Conflict while completing quest '{quest.ID}'.");
        });
    }

    public Task<Wh40kQuestAdminResult> AdminResetQuestsAsync(NetUserId user, string? questId, ICommonSession? admin, string reason)
    {
        var all = string.IsNullOrWhiteSpace(questId);
        return RunAdminAsync(user, async account =>
        {
            for (var retry = 0; retry < AdminMaxSaveRetries; retry++)
            {
                var state = account.State!;
                List<Wh40kQuestAttempt> removed;
                List<Wh40kQuestAttempt> remaining;
                if (all)
                {
                    removed = state.Attempts.ToList();
                    remaining = new();
                }
                else
                {
                    removed = state.Attempts.Where(value => string.Equals(value.QuestId, questId, StringComparison.Ordinal)).ToList();
                    if (removed.Count == 0)
                        return new Wh40kQuestAdminResult(false, $"Player has no attempts for '{questId}'.");
                    remaining = state.Attempts.Where(value => !string.Equals(value.QuestId, questId, StringComparison.Ordinal)).ToList();
                }

                if (!await SaveAccountStateAsync(user, account, remaining))
                    continue;

                if (all)
                {
                    ClearWorld(user);
                    account.Tracked = null;
                    account.LastGuidance = null;
                    account.LastPersonal.Clear();
                    account.LastNpcMarkers = null;
                }
                else
                {
                    foreach (var attempt in removed)
                    {
                        ClearWorld(user, attempt.Id);
                        if (account.Tracked == attempt.Id)
                            account.Tracked = null;
                    }
                }

                LogAdminQuestAction(admin, user, all ? "reset all" : "reset", all ? "*" : questId!, null, reason);
                return new Wh40kQuestAdminResult(true, all
                    ? $"Reset all quests ({removed.Count} attempt(s) removed)."
                    : $"Reset quest '{questId}' ({removed.Count} attempt(s) removed).");
            }

            return new Wh40kQuestAdminResult(false, all
                ? "Conflict while resetting all quests."
                : $"Conflict while resetting quest '{questId}'.");
        });
    }

    public Task<Wh40kQuestAdminResult> AdminRestartQuestAsync(NetUserId user, string questId, ICommonSession? admin, string reason)
    {
        if (!TryQuest(questId, out var quest))
            return Task.FromResult(new Wh40kQuestAdminResult(false, $"Unknown or invalid quest '{questId}'."));

        return RunAdminAsync(user, async account =>
        {
            for (var retry = 0; retry < AdminMaxSaveRetries; retry++)
            {
                var state = account.State!;
                var now = DateTime.UtcNow;
                var period = Period(quest.Repeat, now);
                var removed = state.Attempts
                    .Where(value => value.QuestId == quest.ID && (value.IsOpen || value.Period == period))
                    .ToList();
                var attempts = state.Attempts
                    .Where(value => !(value.QuestId == quest.ID && (value.IsOpen || value.Period == period)))
                    .ToList();

                var fresh = new Wh40kQuestAttempt(Guid.NewGuid(), quest.ID, quest.Version, period, now, quest.Stages[0].Id)
                {
                    LastServerEpoch = _persistentInventory.ServerEpoch.Value,
                };
                fresh = EnterStage(fresh, quest, quest.Stages[0]);
                attempts.Add(fresh);

                if (!await SaveAccountStateAsync(user, account, attempts))
                    continue;

                foreach (var oldAttempt in removed)
                {
                    ClearWorld(user, oldAttempt.Id);
                    if (account.Tracked == oldAttempt.Id)
                        account.Tracked = null;
                }

                if (quest.Loans.Count > 0 && TryActor(user, out var session, out var actor))
                    UpdateLoans(user, session, actor, fresh.Id, Scene(user, fresh.Id, fresh.StageId), quest, quest.Stages[0]);

                LogAdminQuestAction(admin, user, "restarted", quest.ID, fresh.Id, reason);
                return new Wh40kQuestAdminResult(true,
                    $"Restarted quest '{quest.ID}' (removed {removed.Count}, new attempt {fresh.Id:N}, stage '{fresh.StageId}').");
            }

            return new Wh40kQuestAdminResult(false, $"Conflict while restarting quest '{quest.ID}'.");
        });
    }

    private Task<Wh40kQuestAdminResult> RunAdminAsync(NetUserId user, Func<QuestAccount, Task<Wh40kQuestAdminResult>> operation)
    {
        if (_operations.IsStopping)
            return Task.FromResult(new Wh40kQuestAdminResult(false, "Server is shutting down persistent operations."));
        if (_reset.IsResetting(user))
            return Task.FromResult(new Wh40kQuestAdminResult(false, "Player progress is currently being reset."));

        var task = RunAdminCoreAsync(user, operation);
        _operations.TrackWork(task);
        return task;
    }

    private async Task<Wh40kQuestAdminResult> RunAdminCoreAsync(NetUserId user, Func<QuestAccount, Task<Wh40kQuestAdminResult>> operation)
    {
        if (!_accounts.TryGetValue(user, out var account))
            _accounts.Add(user, account = new QuestAccount());

        await account.Gate.WaitAsync();
        try
        {
            if (_reset.IsResetting(user))
                return new Wh40kQuestAdminResult(false, "Player progress is currently being reset.");

            return await _reset.RunPlayerOperationAsync(user, async () =>
            {
                account.State ??= await _db.LoadWh40kQuestsAsync(user);
                var result = await operation(account);
                if (result.Success)
                {
                    account.JournalRevision = -1;
                    SendJournal(user, account);
                    if (TryActor(user, out var session, out var actor))
                    {
                        UpdateWorld(user, session, actor, account);
                        UpdateNpcMarkers(user, session, actor, account);
                        if (_timing.CurTime >= account.NextRewardCheck &&
                            account.State!.Attempts.Any(attempt => attempt.PendingAwards.Count > 0))
                        {
                            await ProcessAwardsAsync(user, account);
                        }
                    }
                }
                return result;
            });
        }
        catch (Exception exception)
        {
            Log.Error($"Quest admin operation failed for {user}: {exception}");
            return new Wh40kQuestAdminResult(false, exception.Message);
        }
        finally
        {
            account.Gate.Release();
            if (!_players.TryGetSessionById(user, out var current) ||
                current.Status is SessionStatus.Disconnected or SessionStatus.Zombie)
            {
                if (_accounts.TryGetValue(user, out var cached) && cached == account && account.Gate.CurrentCount > 0)
                    _accounts.Remove(user);
            }
        }
    }

    private async Task<bool> SaveAccountStateAsync(NetUserId user, QuestAccount account, List<Wh40kQuestAttempt> attempts)
    {
        var state = account.State!;
        var next = state with { Attempts = attempts };
        if (!await _db.SaveWh40kQuestsAsync(user, next))
        {
            account.State = await _db.LoadWh40kQuestsAsync(user);
            return false;
        }

        account.State = next with { Revision = state.Revision + 1 };
        return true;
    }

    private void LogAdminQuestAction(ICommonSession? admin, NetUserId target, string action, string questId,
        Guid? attemptId, string reason)
    {
        var actorName = admin?.Name ?? "server-console";
        var actorId = admin?.UserId.UserId.ToString("N") ?? "server-console";
        var attemptPart = attemptId is { } id ? $" attempt={id:N}" : string.Empty;
        _adminLog.Add(LogType.Action, LogImpact.High,
            $"WH40K quest admin {actorName} ({actorId}) {action} quest={questId}{attemptPart} for {target}. Reason: {reason}");
    }
}

public readonly record struct Wh40kQuestAdminResult(bool Success, string Message);

public sealed record Wh40kQuestAdminSnapshot(
    long Revision,
    bool Online,
    int ActiveScenes,
    int ActiveLoans,
    IReadOnlyList<Wh40kQuestAttempt> Attempts);
