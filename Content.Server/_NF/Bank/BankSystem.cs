using System.Threading;
using Content.Server._Mono.MonoCoins;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Server.GameTicking;
using Content.Shared._NF.Bank;
using Content.Shared._NF.Bank.Components;
using Content.Shared.Preferences;
using Robust.Shared.Player;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Content.Shared._Mono.CCVar; // Mono
using Content.Shared._Mono.Traits.Physical;
using Content.Shared._NF.Bank.Events;
using Content.Shared.GameTicking;
using Robust.Shared.Network;

namespace Content.Server._NF.Bank;

public sealed partial class BankSystem : SharedBankSystem
{
    [Dependency] private IServerPreferencesManager _prefsManager = default!;
    [Dependency] private ISharedPlayerManager _playerManager = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private MonoCoinsManager _coins = default!;

    private ISawmill _log = default!;

    public override void Initialize()
    {
        base.Initialize();
        _log = Logger.GetSawmill("bank");
        FactionBankReady = LoadFactionBankAsync();
        InitializeATM();
        InitializeStationATM();

        SubscribeLocalEvent<BankAccountComponent, PreferencesLoadedEvent>(OnPreferencesLoaded); // For late-add bank accounts
        SubscribeLocalEvent<BankAccountComponent, ComponentInit>(OnInit); // For late-add bank accounts
        SubscribeLocalEvent<BankAccountComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<BankAccountComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<PlayerJoinedLobbyEvent>(OnPlayerLobbyJoin);
        SubscribeLocalEvent<SectorBankComponent, ComponentInit>(OnSectorInit);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnCleanup);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateSectorBanks(frameTime);
    }

    public void OnCleanup(RoundRestartCleanupEvent _)
    {
        CleanupLedger();
    }

    /// <summary>
    /// Checks whether a regular bank withdrawal can succeed without changing a character's balance.
    /// </summary>
    public bool CanBankWithdraw(EntityUid mobUid, int amount)
    {
        if (amount <= 0
            || !HasComp<BankAccountComponent>(mobUid)
            || HasComp<IronmanComponent>(mobUid)
            || !_playerManager.TryGetSessionByEntity(mobUid, out var session)
            || !_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs)
            || prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            return false;
        }

        return !_factionPayoutBusy.Contains(session.UserId) && profile.BankBalance >= amount && prefs.IndexOfCharacter(profile) != -1;
    }

    /// <summary>
    /// Checks whether a scripted bank credit can succeed without changing a character's balance.
    /// </summary>
    public bool CanBankCredit(EntityUid mobUid, int amount)
    {
        if (amount <= 0
            || !HasComp<BankAccountComponent>(mobUid)
            || !_playerManager.TryGetSessionByEntity(mobUid, out var session)
            || !_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs)
            || prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            return false;
        }

        var levy = session.Channel.AuthType.HasStaticUserId() ? GetFactionIncomeTax(session.UserId, amount, out _) : 0;
        return !_factionPayoutBusy.Contains(session.UserId) && (long) profile.BankBalance + amount - levy <= int.MaxValue && prefs.IndexOfCharacter(profile) != -1;
    }

    /// <summary>
    /// Attempts to remove money from a character's bank account.
    /// This should always be used instead of attempting to modify the BankAccountComponent directly.
    /// When successful, the entity's BankAccountComponent will be updated with their current balance.
    /// </summary>
    /// <param name="mobUid">The UID that the bank account is attached to, typically the player controlled mob</param>
    /// <param name="amount">The integer amount of which to decrease the bank account</param>
    /// <returns>true if the transaction was successful, false if it was not</returns>
    public bool TryBankWithdraw(EntityUid mobUid, int amount)
    {
        if (amount <= 0)
        {
            _log.Info($"TryBankWithdraw: {amount} is invalid from Uid {mobUid}");
            return false;
        }

        if (!TryComp<BankAccountComponent>(mobUid, out var bank))
        {
            _log.Info($"TryBankWithdraw: {mobUid} has no bank account");
            return false;
        }

        // Mono
        if (HasComp<IronmanComponent>(mobUid))
        {
            _log.Info($"TryBankWithdraw: {mobUid} is blocked from withdrawals (Ironman)");
            return false;
        }

        if (!_playerManager.TryGetSessionByEntity(mobUid, out var session))
        {
            _log.Info($"TryBankWithdraw: {mobUid} has no attached session");
            return false;
        }

        if (!_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs))
        {
            _log.Info($"TryBankWithdraw: {mobUid} has no cached prefs");
            return false;
        }

        if (prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _log.Info($"TryBankWithdraw: {mobUid} has the wrong prefs type");
            return false;
        }

        if (TryBankWithdraw(session, prefs, profile, amount, out var newBalance))
        {
            bank.Balance = newBalance.Value;
            Dirty(mobUid, bank);
            _log.Info($"{mobUid} withdrew {amount}");
            return true;
        }
        return false;
    }

    /// <summary>
    /// Attempts to add money to a character's bank account. This should always be used instead of attempting to modify the bankaccountcomponent directly
    /// </summary>
    /// <param name="mobUid">The UID that the bank account is connected to, typically the player controlled mob</param>
    /// <param name="amount">The amount of spesos to remove from the bank account</param>
    /// <returns>true if the transaction was successful, false if it was not</returns>
    public bool TryBankDeposit(EntityUid mobUid, int amount, bool tax = true, bool factionTax = true)
    {
        // Mono start
        if (!_cfg.GetCVar(MonoCVars.DepositEnabled))
        {
            _log.Info($"TryBankDeposit: DepositEnabled cvar is disabled.");
            return false;
        }
        // Mono end
        if (amount <= 0)
        {
            _log.Info($"TryBankDeposit: {amount} is invalid from Uid {mobUid}");
            return false;
        }

        if (!TryComp<BankAccountComponent>(mobUid, out var bank))
        {
            _log.Info($"TryBankDeposit: {mobUid} has no bank account");
            return false;
        }

        if (!_playerManager.TryGetSessionByEntity(mobUid, out var session))
        {
            _log.Info($"TryBankDeposit: {mobUid} has no attached session");
            return false;
        }

        if (!_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs))
        {
            _log.Info($"TryBankDeposit: {mobUid} has no cached prefs");
            return false;
        }

        if (prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _log.Info($"TryBankDeposit: {mobUid} has the wrong prefs type");
            return false;
        }

        int toSector = amount;
        int toLongTerm = 0;
        if (tax)
        {
            GetTaxedDepositAmount(amount, bank.Balance, out var afterTax, out var taxedAway);
            toSector = afterTax;
            toLongTerm = taxedAway;
        }

        if (TryBankDeposit(session, prefs, profile, toSector, out var newBalance, factionTax))
        {
            if (toLongTerm > 0)
                _ = _coins.AddMonoCoinsAsync(session.UserId, toLongTerm);
            bank.Balance = newBalance.Value;
            Dirty(mobUid, bank);
            _log.Info($"{mobUid} deposited {amount} (sector: {toSector}, savings: {toLongTerm})");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Credits an active character's bank account without treating the transfer as a cash deposit.
    /// Scripted rewards must not depend on the ATM cash-deposit CVar or receive a deposit tax.
    /// </summary>
    public bool TryBankCredit(EntityUid mobUid, int amount, bool factionTax = true)
    {
        if (amount <= 0)
        {
            _log.Info($"TryBankCredit: {amount} is invalid from Uid {mobUid}");
            return false;
        }

        if (!TryComp<BankAccountComponent>(mobUid, out var bank))
        {
            _log.Info($"TryBankCredit: {mobUid} has no bank account");
            return false;
        }

        if (!_playerManager.TryGetSessionByEntity(mobUid, out var session)
            || !_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs)
            || prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _log.Info($"TryBankCredit: {mobUid} has no active character preferences");
            return false;
        }

        if (!TryBankDeposit(session, prefs, profile, amount, out var newBalance, factionTax))
            return false;

        bank.Balance = newBalance.Value;
        Dirty(mobUid, bank);
        _log.Info($"{mobUid} received a scripted bank credit of {amount}");
        return true;
    }

    /// <summary>
    /// Sets an active character's bank balance directly, clamped to valid debt and upper bounds.
    /// Intended for debug/admin story commands.
    /// </summary>
    public bool TrySetBankBalance(EntityUid mobUid, int newBalance)
    {
        if (!TryComp<BankAccountComponent>(mobUid, out var bank)
            || !_playerManager.TryGetSessionByEntity(mobUid, out var session)
            || !_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs)
            || prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            return false;
        }

        var index = prefs.IndexOfCharacter(profile);
        if (index == -1)
            return false;

        var clamped = Math.Clamp(newBalance, HumanoidCharacterProfile.MinBankBalance, int.MaxValue);
        var updated = profile.WithBankBalance(clamped);
        _prefsManager.SetProfile(session.UserId, index, updated);
        bank.Balance = clamped;
        Dirty(mobUid, bank);
        RaiseLocalEvent(new BalanceChangedEvent(session, clamped));
        return true;
    }

    /// <summary>
    /// Reduces a negative bank balance (debt) by the given percentage, clamped so it never goes above zero.
    /// If the account is already at or above zero, returns true without modifying the balance.
    /// </summary>
    public bool TryReduceDebtByPercent(EntityUid mobUid, int percent)
    {
        if (percent <= 0 || percent > 100 || !TryGetBalance(mobUid, out var balance))
            return false;

        if (balance >= 0)
            return true;

        var reduction = Math.Max(1, (int) Math.Round(Math.Abs((double) balance) * percent / 100.0, MidpointRounding.AwayFromZero));
        var nextBalance = Math.Min(0, balance + reduction);
        return TrySetBankBalance(mobUid, nextBalance);
    }

    /// <summary>
    /// Attempts to remove money from a character's bank account without a backing entity.
    /// This should only be used in cases where a character doesn't have a backing entity.
    /// </summary>
    /// <param name="session">The session of the player making the withdrawal.</param>
    /// <param name="prefs">The preferences storing the character whose bank will be changed.</param>
    /// <param name="profile">The profile of the character whose account is being withdrawn.</param>
    /// <param name="amount">The number of spesos to be withdrawn.</param>
    /// <param name="newBalance">The new value of the bank account.</param>
    /// <param name="spendLongTerm">Whether to also, and preferentially, spend long-term currency.</param>
    /// <returns>true if the transaction was successful, false if it was not.  When successful, newBalance contains the character's new balance.</returns>
    public bool TryBankWithdraw(ICommonSession session, PlayerPreferences prefs, HumanoidCharacterProfile profile, int amount, [NotNullWhen(true)] out int? newBalance, bool spendLongTerm = false)
    {
        newBalance = null; // Default return
        if (amount <= 0 || _factionPayoutBusy.Contains(session.UserId))
        {
            _log.Info($"TryBankWithdraw: {amount} is invalid. Admin remove money variation.");
            return false;
        }

        int balance = profile.BankBalance;
        long totalBalance = balance;

        if (spendLongTerm)
        {
            var longTermBank = _coins.GetMonoCoinsBalance(session.UserId);
            totalBalance += longTermBank ?? 0l;
        }

        if (totalBalance < amount)
        {
            _log.Info($"TryBankWithdraw: {session.UserId} tried to withdraw {amount}, but has insufficient funds ({balance})");
            return false;
        }

        int leftoverAmount = amount;
        if (spendLongTerm)
        {
            var longTermBalance = totalBalance - balance;
            var toSpend = (int)Math.Min(longTermBalance, (long)leftoverAmount);
            leftoverAmount -= toSpend;
            _ = _coins.AddMonoCoinsAsync(session.UserId, -toSpend);
        }
        balance -= leftoverAmount;

        var newProfile = profile.WithBankBalance(balance);
        var index = prefs.IndexOfCharacter(profile);
        if (index == -1)
        {
            _log.Info($"TryBankWithdraw: {session.UserId} tried to adjust the balance of {profile.Name}, but they were not in the user's character set.");
            return false;
        }
        _prefsManager.SetProfile(session.UserId, index, newProfile);
        newBalance = balance;
        // Update any active admin UI with new balance
        RaiseLocalEvent(new BalanceChangedEvent(session, newBalance.Value));
        return true;
    }

    /// <summary>
    /// Attempts to add money to a character's bank account.
    /// This should only be used in cases where a character doesn't have a backing entity.
    /// </summary>
    /// <param name="session">The session of the player making the deposit.</param>
    /// <param name="prefs">The preferences storing the character whose bank will be changed.</param>
    /// <param name="profile">The profile of the character whose account is being withdrawn.</param>
    /// <param name="amount">The number of spesos to be deposited.</param>
    /// <param name="newBalance">The new value of the bank account.</param>
    /// <returns>true if the transaction was successful, false if it was not.  When successful, newBalance contains the character's new balance.</returns>
    public bool TryBankDeposit(ICommonSession session, PlayerPreferences prefs, HumanoidCharacterProfile profile, int amount,
        [NotNullWhen(true)] out int? newBalance, bool factionTax = true)
    {
        newBalance = null; // Default return
        if (amount <= 0)
        {
            _log.Info($"TryBankDeposit: {amount} is invalid. Admin add money variation.");
            return false;
        }

        var index = prefs.IndexOfCharacter(profile);
        if (index == -1)
        {
            _log.Info($"{session.UserId} tried to adjust the balance of {profile.Name}, but they were not in the user's character set.");
            return false;
        }
        if (!PrepareFactionIncome(session.UserId, session.Name, profile.BankBalance, amount,
                factionTax && session.Channel.AuthType.HasStaticUserId(), out var net, out var mutation))
            return false;
        newBalance = profile.BankBalance + net;
        var newProfile = profile.WithBankBalance(newBalance.Value);
        if (mutation != null)
            TrackFactionIncome(mutation, _prefsManager.SetFactionBankProfileAsync(session.UserId, index, newProfile, mutation));
        else
            _prefsManager.SetProfile(session.UserId, index, newProfile);
        // Update any active admin UI with new balance
        RaiseLocalEvent(new BalanceChangedEvent(session, newBalance.Value));
        return true;
    }

    /// <summary>
    /// Attempts to remove money from an offline character's bank account.
    /// This method works with offline players by directly modifying their preferences and saving to the database.
    /// </summary>
    /// <param name="userId">The NetUserId of the offline player</param>
    /// <param name="prefs">The player's preferences</param>
    /// <param name="profile">The character profile to modify</param>
    /// <param name="amount">The amount to withdraw</param>
    /// <returns>true if the transaction was successful, false if it was not</returns>
    public async Task<bool> TryBankWithdrawOffline(NetUserId userId, PlayerPreferences prefs, HumanoidCharacterProfile profile, int amount)
    {
        if (amount <= 0 || _factionPayoutBusy.Contains(userId))
        {
            _log.Info($"TryBankWithdrawOffline: {amount} is invalid");
            return false;
        }

        int balance = profile.BankBalance;

        if (balance < amount)
        {
            _log.Info($"TryBankWithdrawOffline: {userId} tried to withdraw {amount}, but has insufficient funds ({balance})");
            return false;
        }

        balance -= amount;

        var newProfile = profile.WithBankBalance(balance);
        var index = prefs.IndexOfCharacter(profile);
        if (index == -1)
        {
            _log.Info($"TryBankWithdrawOffline: {userId} tried to adjust the balance of {profile.Name}, but they were not in the user's character set.");
            return false;
        }

        // Update preferences in cache if the player data exists
        if (_prefsManager.TryGetCachedPreferences(userId, out var cachedPrefs))
        {
            _prefsManager.SetProfile(userId, index, newProfile);
        }
        else
        {
            // If not in cache, save directly to database
            await _db.SaveCharacterSlotAsync(userId, newProfile, index);
        }

        _log.Info($"Offline player {userId} withdrew {amount}");
        return true;
    }

    /// <summary>
    /// Attempts to add money to an offline character's bank account.
    /// This method works with offline players by directly modifying their preferences and saving to the database.
    /// </summary>
    /// <param name="userId">The NetUserId of the offline player</param>
    /// <param name="prefs">The player's preferences</param>
    /// <param name="profile">The character profile to modify</param>
    /// <param name="amount">The amount to deposit</param>
    /// <returns>true if the transaction was successful, false if it was not</returns>
    public async Task<bool> TryBankDepositOffline(NetUserId userId, PlayerPreferences prefs, HumanoidCharacterProfile profile, int amount)
    {
        if (!TryBeginBankDepositOffline(userId, prefs, profile, amount, out var write))
            return false;

        await write;
        _log.Info($"Offline player {userId} deposited {amount}");
        return true;
    }

    /// <summary>
    /// Validates and starts a character credit before a world-side sale is committed.
    /// </summary>
    public bool TryBeginBankDepositOffline(NetUserId userId, PlayerPreferences prefs,
        HumanoidCharacterProfile profile, int amount, out Task write)
    {
        write = Task.CompletedTask;
        if (amount <= 0)
        {
            _log.Info($"TryBankDepositOffline: {amount} is invalid");
            return false;
        }

        var index = prefs.IndexOfCharacter(profile);
        if (index == -1)
        {
            _log.Info($"TryBankDepositOffline: {userId} tried to adjust the balance of {profile.Name}, but they were not in the user's character set.");
            return false;
        }

        if (!PrepareFactionIncome(userId, userId.ToString(), profile.BankBalance, amount, true, out var net, out var mutation))
            return false;
        var newProfile = profile.WithBankBalance(profile.BankBalance + net);
        // Update preferences in cache if the player data exists
        if (_prefsManager.TryGetCachedPreferences(userId, out var cachedPrefs))
        {
            if (mutation != null)
                write = _prefsManager.SetFactionBankProfileAsync(userId, index, newProfile, mutation);
            else
                write = _prefsManager.SetProfile(userId, index, newProfile);
        }
        else
        {
            // If not in cache, save directly to database
            if (mutation != null)
                write = _db.SaveFactionBankProfileAsync(userId, newProfile, index, mutation);
            else
                write = _db.SaveCharacterSlotAsync(userId, newProfile, index);
        }
        if (mutation != null)
            TrackFactionIncome(mutation, write);
        return true;
    }

    /// <summary>
    /// Retrieves a character's balance via its in-game entity, if it has one.
    /// </summary>
    /// <param name="ent">The UID that the bank account is connected to, typically the player controlled mob</param>
    /// <param name="balance">When successful, contains the account balance in spesos. Otherwise, set to 0.</param>
    /// <returns>true if the account was successfully queried.</returns>
    public bool TryGetBalance(EntityUid ent, out int balance)
    {
        // Mono
        if (HasComp<IronmanComponent>(ent))
        {
            balance = 0;
            return true;
        }
        if (!_playerManager.TryGetSessionByEntity(ent, out var session) ||
            !_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs))
        {
            _log.Info($"{ent} has no cached prefs");
            balance = 0;
            return false;
        }

        if (prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _log.Info($"{ent} has the wrong prefs type");
            balance = 0;
            return false;
        }

        balance = profile.BankBalance;
        return true;
    }

    /// <summary>
    /// Retrieves a character's balance via a player's session.
    /// </summary>
    /// <param name="session">The session of the player character to query.</param>
    /// <param name="balance">When successful, contains the account balance in spesos. Otherwise, set to 0.</param>
    /// <returns>true if the account was successfully queried.</returns>
    public bool TryGetBalance(ICommonSession session, out int balance)
    {
        // Mono
        if (session.AttachedEntity is { } attached && HasComp<IronmanComponent>(attached))
        {
            balance = 0;
            return true;
        }

        if (!_prefsManager.TryGetCachedPreferences(session.UserId, out var prefs))
        {
            _log.Info($"{session.UserId} has no cached prefs");
            balance = 0;
            return false;
        }

        if (prefs.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _log.Info($"{session.UserId} has the wrong prefs type");
            balance = 0;
            return false;
        }

        balance = profile.BankBalance;
        return true;
    }

    /// <summary>
    /// Update the bank balance to the character's current account balance.
    /// </summary>
    private void UpdateBankBalance(EntityUid mobUid, BankAccountComponent comp)
    {
        if (TryGetBalance(mobUid, out var balance))
            comp.Balance = balance;
        else
            comp.Balance = 0;

        Dirty(mobUid, comp);
    }

    /// <summary>
    /// Component initialized - if the player exists in the entity before the BankAccountComponent, update the player's account.
    /// </summary>
    public void OnInit(EntityUid mobUid, BankAccountComponent comp, ComponentInit _)
    {
        UpdateBankBalance(mobUid, comp);
    }

    /// <summary>
    /// Player's preferences loaded (mostly for hotjoin)
    /// </summary>
    public void OnPreferencesLoaded(EntityUid mobUid, BankAccountComponent comp, PreferencesLoadedEvent _)
    {
        UpdateBankBalance(mobUid, comp);
    }

    /// <summary>
    /// Player attached, make sure the bank account is up-to-date.
    /// </summary>
    public void OnPlayerAttached(EntityUid mobUid, BankAccountComponent comp, PlayerAttachedEvent _)
    {
        UpdateBankBalance(mobUid, comp);
    }

    /// <summary>
    /// Player detached, make sure the bank account is up-to-date.
    /// </summary>
    public void OnPlayerDetached(EntityUid mobUid, BankAccountComponent comp, PlayerDetachedEvent _)
    {
        UpdateBankBalance(mobUid, comp);
    }

    /// <summary>
    /// Ensures the bank account listed in the lobby is accurate by ensuring the preferences cache is up-to-date.
    /// </summary>
    private void OnPlayerLobbyJoin(PlayerJoinedLobbyEvent args)
    {
        var cts = new CancellationToken();
        _prefsManager.RefreshPreferencesAsync(args.PlayerSession, cts);
    }
}
