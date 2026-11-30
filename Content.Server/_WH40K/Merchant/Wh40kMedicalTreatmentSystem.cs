using System.Linq;
using Content.Server._NF.Bank;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared._WH40K.Merchant;
using Content.Shared._WH40K.Npcs;
using Robust.Server.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Merchant;

/// <summary>Paid self-treatment with server-side quotes and an account cooldown.</summary>
public sealed partial class Wh40kMedicalTreatmentSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private MerchantSystem _merchant = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string Success = "wh40k-medical-success";

    private sealed record Quote(Guid Id, EntityUid Body, int Price, DamageSpecifier Damage, TimeSpan Expires);
    private readonly Dictionary<(EntityUid Npc, NetUserId User), Quote> _quotes = new();
    private readonly Dictionary<NetUserId, TimeSpan> _cooldowns = new();
    private TimeSpan _nextCooldownCleanup;
    private readonly Dictionary<NetUserId, (EntityUid Npc, Guid Operation, string Result)> _receipts = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<Wh40kMedicalProviderComponent, BoundUIOpenedEvent>(Opened);
        SubscribeLocalEvent<Wh40kMedicalProviderComponent, BoundUIClosedEvent>(Closed);
        SubscribeLocalEvent<Wh40kMedicalProviderComponent, Wh40kMedicalRefresh>(Refresh);
        SubscribeLocalEvent<Wh40kMedicalProviderComponent, Wh40kMedicalConfirm>(Confirm);
        SubscribeLocalEvent<Wh40kMedicalProviderComponent, ComponentShutdown>(OnShutdown);
    }

    public bool Open(EntityUid body, EntityUid npc) => CanUse(npc, body, requireUi: false) &&
        _ui.TryOpenUi(npc, Wh40kMedicalUiKey.Key, body);

    private bool CanUse(EntityUid npc, EntityUid body, bool requireUi = true) =>
        !TerminatingOrDeleted(npc) && !TerminatingOrDeleted(body) && HasComp<Wh40kMedicalProviderComponent>(npc) &&
        HasComp<HumanoidAppearanceComponent>(body) && !HasComp<Wh40kNpcProtectionComponent>(body) &&
        _mobState.IsAlive(body) && _merchant.CanTrade(body) &&
        _interaction.InRangeUnobstructed(body, npc, 3, popup: false) &&
        (!requireUi || _ui.GetActors(npc, Wh40kMedicalUiKey.Key).Contains(body));

    private void Opened(Entity<Wh40kMedicalProviderComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(Wh40kMedicalUiKey.Key)) RequestQuote(ent.Owner, args.Actor);
    }

    private void Closed(Entity<Wh40kMedicalProviderComponent> ent, ref BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(Wh40kMedicalUiKey.Key) || !TryComp(args.Actor, out ActorComponent? actor)) return;
        _quotes.Remove((ent.Owner, actor.PlayerSession.UserId));
    }

    private void OnShutdown(EntityUid uid, Wh40kMedicalProviderComponent comp, ComponentShutdown args)
    {
        foreach (var key in _quotes.Keys.Where(key => key.Npc == uid).ToArray()) _quotes.Remove(key);
        foreach (var user in _receipts.Where(receipt => receipt.Value.Npc == uid).Select(receipt => receipt.Key).ToArray()) _receipts.Remove(user);
    }

    private void Refresh(EntityUid uid, Wh40kMedicalProviderComponent comp, Wh40kMedicalRefresh args)
        => RequestQuote(uid, args.Actor);

    public void ClearCooldown(NetUserId user) => _cooldowns.Remove(user);

    private void RequestQuote(EntityUid npc, EntityUid body)
    {
        if (!CanUse(npc, body) || !TryComp(body, out ActorComponent? actor))
            return;

        var now = _timing.RealTime;
        if (now >= _nextCooldownCleanup)
        {
            _nextCooldownCleanup = now + TimeSpan.FromMinutes(1);
            foreach (var (user, until) in _cooldowns)
            {
                if (until <= now)
                    _cooldowns.Remove(user);
            }
        }

        var userId = actor.PlayerSession.UserId;
        var key = (npc, userId);
        _quotes.Remove(key);
        var remaining = (int) Math.Max(0, Math.Ceiling((_cooldowns.GetValueOrDefault(userId) - now).TotalSeconds));
        var amount = TryComp(body, out DamageableComponent? damage) ? Math.Max(0, damage.TotalDamage.Float()) : 0;
        var config = Comp<Wh40kMedicalProviderComponent>(npc);
        var cost = Math.Clamp(config.BasePrice, 1, 100000) + Math.Ceiling(amount) * Math.Clamp(config.PricePerDamage, 1, 10000);
        var price = cost > int.MaxValue ? 0 : (int) cost;
        var status = remaining > 0 ? "wh40k-medical-cooldown" : amount <= 0 ? "wh40k-medical-healthy" :
            price <= 0 ? "wh40k-medical-unavailable" : "wh40k-medical-ready";
        var id = Guid.Empty;
        if (status == "wh40k-medical-ready" && damage != null)
        {
            id = Guid.NewGuid();
            _quotes[key] = new(id, body, price, new DamageSpecifier(damage.Damage), now + TimeSpan.FromSeconds(30));
        }

        _bank.TryGetBalance(body, out var balance);
        _ui.ServerSendUiMessage(npc, Wh40kMedicalUiKey.Key,
            new Wh40kMedicalQuoteMessage(id, (int) Math.Min(Math.Ceiling(amount), int.MaxValue), amount > 0 ? price : 0,
                balance, remaining, status), body);
    }

    private void Confirm(EntityUid npc, Wh40kMedicalProviderComponent comp, Wh40kMedicalConfirm args)
    {
        var body = args.Actor;
        if (!CanUse(npc, body) || !TryComp(body, out ActorComponent? actor) || args.Operation == Guid.Empty)
            return;

        var user = actor.PlayerSession.UserId;
        if (_receipts.TryGetValue(user, out var receipt) && receipt.Npc == npc && receipt.Operation == args.Operation)
        {
            Result(npc, body, args.Operation, receipt.Result);
            return;
        }

        var now = _timing.RealTime;
        if (_cooldowns.GetValueOrDefault(user) > now)
        {
            Result(npc, body, args.Operation, "wh40k-medical-cooldown");
            RequestQuote(npc, body);
            return;
        }

        if (!_quotes.TryGetValue((npc, user), out var quote) || quote.Id != args.Quote || !Matches(body, quote, now))
        {
            Result(npc, body, args.Operation, "wh40k-medical-changed");
            RequestQuote(npc, body);
            return;
        }

        if (!_bank.CanBankWithdraw(body, quote.Price))
        {
            Result(npc, body, args.Operation, "wh40k-medical-no-money");
            return;
        }

        _quotes.Remove((npc, user));
        _cooldowns[user] = now + TimeSpan.FromSeconds(Math.Clamp(comp.CooldownSeconds, 1, 86400));
        var outcome = Treat(body, quote.Price);
        if (outcome != Success)
            _cooldowns.Remove(user);
        if (!TerminatingOrDeleted(npc))
            _receipts[user] = (npc, args.Operation, outcome);

        Result(npc, body, args.Operation, outcome);
        RequestQuote(npc, body);
    }

    private bool Matches(EntityUid body, Quote quote, TimeSpan now) => quote.Body == body && quote.Expires > now &&
        TryComp(body, out DamageableComponent? current) && current.TotalDamage > 0 &&
        current.Damage.DamageDict.Count == quote.Damage.DamageDict.Count &&
        current.Damage.DamageDict.All(entry => quote.Damage.DamageDict.TryGetValue(entry.Key, out var value) && value == entry.Value);

    private string Treat(EntityUid body, int price)
    {
        var paid = false;
        var healed = false;
        try
        {
            if (!_bank.TryBankWithdraw(body, price))
                return "wh40k-medical-no-money";

            paid = true;
            _damage.SetAllDamage(body, Comp<DamageableComponent>(body), 0);
            healed = true;
            if (TryComp(body, out BloodstreamComponent? blood))
            {
                _blood.TryModifyBleedAmount(body, -blood.BleedAmount, blood);
                _blood.TryModifyBloodLevel(body, blood.BloodMaxVolume, blood);
            }

            return Success;
        }
        catch (Exception error)
        {
            Log.Error($"Medical treatment failed for {body}: {error}");
            if (paid && !healed && !_bank.TryBankCredit(body, price, factionTax: false))
                Log.Error($"Medical refund of {price} failed for {body}.");
            return healed ? Success : "wh40k-medical-unavailable";
        }
    }

    private void Result(EntityUid npc, EntityUid body, Guid operation, string outcome)
    {
        if (!TerminatingOrDeleted(npc) && !TerminatingOrDeleted(body) && _ui.GetActors(npc, Wh40kMedicalUiKey.Key).Contains(body))
            _ui.ServerSendUiMessage(npc, Wh40kMedicalUiKey.Key, new Wh40kMedicalResult(operation, outcome), body);
    }
}
