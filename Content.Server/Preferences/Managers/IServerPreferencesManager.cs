using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.Preferences;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.Preferences.Managers
{
    public interface IServerPreferencesManager
    {
        void Init();

        Task LoadData(ICommonSession session, CancellationToken cancel);
        void FinishLoad(ICommonSession session);
        // Mono
        void SendPreferences(ICommonSession session);
        void OnClientDisconnected(ICommonSession session);

        bool TryGetCachedPreferences(NetUserId userId, [NotNullWhen(true)] out PlayerPreferences? playerPreferences);
        PlayerPreferences GetPreferences(NetUserId userId);
        PlayerPreferences? GetPreferencesOrNull(NetUserId? userId);
        IEnumerable<KeyValuePair<NetUserId, ICharacterProfile>> GetSelectedProfilesForPlayers(List<NetUserId> userIds);
        bool HavePreferencesLoaded(ICommonSession session);
        /// <summary>
        ///     Returns true while a persistent account must finish its initial WH40K profile before entering a round.
        /// </summary>
        bool IsWh40kOnboardingRequired(NetUserId userId);
        Task RefreshPreferencesAsync(ICommonSession session, CancellationToken cancel);
        Task SetProfile(NetUserId userId, int slot, ICharacterProfile profile,
            bool authoritative = true); // Mono
        Task SetFactionBankProfileAsync(NetUserId userId, int slot, HumanoidCharacterProfile profile, FactionBankMutation mutation);
        // Mono Start
        Task WaitForProfileWrites(NetUserId userId, CancellationToken cancel);
        IBankAccountReservation? TryLockBankAccount(NetUserId userId, int slot);
        bool UpdateCachedBankBalance(NetUserId userId, int slot, int balance);
        // Mono End
    }
}
