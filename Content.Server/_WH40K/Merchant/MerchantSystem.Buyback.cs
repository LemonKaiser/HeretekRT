using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server._WH40K.Economy;
using Content.Server._WH40K.PersistentInventory.Serialization;
using Content.Server._WH40K.Progression;
using Content.Server._WH40K.PersistentInventory;
using Content.Shared._WH40K.Merchant;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.Quests;
using Content.Shared.Hands;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Stacks;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Content.Shared.Interaction.Components;

namespace Content.Server._WH40K.Merchant;

public enum MerchantSalePhase { Locked, Reserved, Paid, Released }

public sealed partial class MerchantSystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private PersistentInventorySnapshotSerializer _serializer = default!;
    [Dependency] private Wh40kRewardDeliverySystem _delivery = default!;
    [Dependency] private Wh40kQuestItemSystem _questItems = default!;
    private readonly HashSet<NetUserId> _selling = new();
    private readonly HashSet<EntityUid> _checking = new();
    private readonly HashSet<EntityUid> _placingTitles = new();
    private readonly Dictionary<NetUserId, Quote> _quotes = new();
    private sealed record Quote(Guid Id, EntityUid Merchant, EntityUid Body, EntityUid Item, Guid Token,
        string Product, int Price, TimeSpan Expires, MaterialMarketQuote? Market = null);
    public bool IsSelling(NetUserId user) => _selling.Contains(user);
    public event Action<MerchantSalePhase>? SalePhaseChanged;
    private float _saleRecoveryTimer;

    private void InitializeBuyback()
    {
        SubscribeLocalEvent<MerchantComponent, MerchantAppraiseMessage>(OnAppraise);
        SubscribeLocalEvent<MerchantComponent, MerchantSellMessage>(OnSell);
        SubscribeLocalEvent<ItemComponent, MapInitEvent>(AssignTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, PickupAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, GettingPickedUpAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, UseAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, BeingUnequippedAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, InteractionAttemptEvent>(GuardInteraction);
        SubscribeLocalEvent<MerchantItemTokenComponent, DropAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, ThrowAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, GettingUsedAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, AttackAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, GettingInteractedWithAttemptEvent>(GuardTitleInteraction);
        SubscribeLocalEvent<MerchantItemTokenComponent, BeingEquippedAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, ContainerGettingInsertedAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, ContainerGettingRemovedAttemptEvent>(GuardTitle);
        SubscribeLocalEvent<MerchantItemTokenComponent, ThrowItemAttemptEvent>(GuardThrow);
        SubscribeLocalEvent<ActorComponent, AttackAttemptEvent>(GuardWeapon);
        SubscribeLocalEvent<PlayerAttachedEvent>(ev => _operations.TrackWork(ReconcileSalesAsync(ev.Player.UserId)));
    }

    private void AssignTitle(EntityUid uid, ItemComponent comp, MapInitEvent ev)
    {
        if (MetaData(uid).EntityPrototype is not {} proto || !_prototypes.EnumeratePrototypes<MerchantValuationPrototype>()
            .Any(valuation => valuation.Prices.ContainsKey(new EntProtoId(proto.ID)))) return;
        var title = EnsureComp<MerchantItemTokenComponent>(uid);
        if (title.Token == Guid.Empty) title.Token = Guid.NewGuid();
    }
    public void AssignLegacyTitle(EntityUid uid, string snapshotEntity)
    {
        if (MetaData(uid).EntityPrototype is not {} proto || !_prototypes.EnumeratePrototypes<MerchantValuationPrototype>()
            .Any(valuation => valuation.Prices.ContainsKey(new EntProtoId(proto.ID)))) return;
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("merchant-legacy:" + snapshotEntity));
        var title = EnsureComp<MerchantItemTokenComponent>(uid);
        title.Token = new Guid(bytes.AsSpan(0, 16)); title.Verified = false;
    }
    internal T WithTitlePlacement<T>(IEnumerable<EntityUid> items, Func<T> action)
    {
        var added = items.Where(item => TryComp(item, out MerchantItemTokenComponent? title) &&
                                      !title.Verified && _placingTitles.Add(item)).ToArray();
        try
        {
            return action();
        }
        finally
        {
            foreach (var item in added)
                _placingTitles.Remove(item);
        }
    }

    private void GuardTitle(EntityUid uid, MerchantItemTokenComponent comp, CancellableEntityEventArgs ev)
    {
        if (!comp.Verified && !_placingTitles.Contains(uid))
            ev.Cancel();
    }

    private void GuardTitle(EntityUid uid, MerchantItemTokenComponent component, ContainerAttemptEventBase args)
    {
        if (!component.Verified && !_placingTitles.Contains(uid))
            args.Cancel();
    }

    private void GuardInteraction(EntityUid uid, MerchantItemTokenComponent comp, InteractionAttemptEvent ev)
    {
        if (!comp.Verified && !_placingTitles.Contains(uid))
            ev.Cancelled = true;
    }
    private void GuardThrow(Entity<MerchantItemTokenComponent> ent, ref ThrowItemAttemptEvent ev)
    { if (!ent.Comp.Verified) ev.Cancelled = true; }
    private void GuardTitleInteraction(Entity<MerchantItemTokenComponent> ent, ref GettingInteractedWithAttemptEvent ev)
    { if (!ent.Comp.Verified) ev.Cancelled = true; }
    private void GuardWeapon(EntityUid uid, ActorComponent comp, AttackAttemptEvent ev)
    {
        if (ev.Weapon is {} weapon && (HasComp<PersistentInventoryOperationComponent>(weapon.Owner) ||
            TryComp(weapon.Owner, out MerchantItemTokenComponent? title) && !title.Verified)) ev.Cancel();
    }

    private bool Eligible(EntityUid body, EntityUid item)
    {
        if (TerminatingOrDeleted(item) || _questItems.ContainsQuestItem(item) || !_hands.IsHolding(body, item, out var hand) ||
            HasComp<Content.Server._WH40K.SectorMap.Components.KoronusStationPropertyOriginComponent>(item) ||
            !_hands.CanDropHeld(body, hand, checkActionBlocker: false) || !TryComp(item, out MerchantItemTokenComponent? title) ||
            !title.Verified || title.Token == Guid.Empty ||
            HasComp<Wh40kNpcGearComponent>(item) || HasComp<UnremoveableComponent>(item) ||
            HasComp<Wh40kRewardDeliveryClaimComponent>(item) || HasComp<PersistentInventoryOperationComponent>(item) ||
            HasComp<StackComponent>(item)) return false;
        // Only leaf items: never buy a bag, loaded gun or outfit containing someone else's goods.
        if (TryComp(item, out ContainerManagerComponent? containers) && containers.Containers.Values.Any(c => c.ContainedEntities.Count != 0)) return false;
        return TryComp(body, out ActorComponent? actor) && actor.PlayerSession.Status == SessionStatus.InGame &&
               actor.PlayerSession.Channel.AuthType.HasStaticUserId();
    }

    private void OnAppraise(EntityUid uid, MerchantComponent comp, MerchantAppraiseMessage ev)
    {
        if (!ValidViewer(uid, comp, ev.Actor) || !CanTrade(ev.Actor) || comp.Buyback is not {} catalog ||
            !_prototypes.TryIndex(catalog, out var valuation) || !TryComp(ev.Actor, out ActorComponent? actor) ||
            !actor.PlayerSession.Channel.AuthType.HasStaticUserId()) return;
        _quotes.Remove(actor.PlayerSession.UserId);
        var item = _hands.EnumerateHeld(ev.Actor).FirstOrDefault(item => Eligible(ev.Actor, item) &&
            MetaData(item).EntityPrototype is {} proto && valuation.Prices.TryGetValue(new EntProtoId(proto.ID), out var price) && price is > 0 and <= 1000000);
        if (!item.IsValid()) { Result(uid, ev.Actor, Guid.Empty, "wh40k-service-appraisal-refused"); return; }
        var product = MetaData(item).EntityPrototype!.ID;
        var market = _materialMarket.Enabled
            ? _materialMarket.Quote([item], specialPrices: new Dictionary<EntityUid, double> { [item] = valuation.Prices[new EntProtoId(product)] })
            : null;
        if (market is { Amount: <= 0 })
        {
            Result(uid, ev.Actor, Guid.Empty, "wh40k-service-appraisal-refused");
            return;
        }
        var quote = new Quote(Guid.NewGuid(), uid, ev.Actor, item, Comp<MerchantItemTokenComponent>(item).Token,
            product, market?.Amount ?? valuation.Prices[new EntProtoId(product)], _timing.CurTime + TimeSpan.FromSeconds(30), market);
        _quotes[actor.PlayerSession.UserId] = quote;
        _ui.ServerSendUiMessage(uid, MerchantUiKey.Key, new MerchantAppraisalState(quote.Id, product, quote.Price), ev.Actor);
    }

    private void OnSell(EntityUid uid, MerchantComponent comp, MerchantSellMessage ev)
    {
        if (!ValidViewer(uid, comp, ev.Actor) || !TryComp(ev.Actor, out ActorComponent? actor) || ev.Operation == Guid.Empty ||
            !_quotes.TryGetValue(actor.PlayerSession.UserId, out var quote) || quote.Id != ev.Quote || quote.Merchant != uid ||
            quote.Body != ev.Actor || !CanTrade(ev.Actor) ||
            !Eligible(ev.Actor, quote.Item) || Comp<MerchantItemTokenComponent>(quote.Item).Token != quote.Token)
        { Result(uid, ev.Actor, ev.Operation, "wh40k-service-stale"); return; }
        var user = actor.PlayerSession.UserId;
        if (!_selling.Add(user)) return;
        if (!TryRefreshBuybackQuote(quote, comp, out quote))
        {
            _selling.Remove(user);
            Result(uid, ev.Actor, ev.Operation, "wh40k-service-appraisal-refused");
            return;
        }
        var reserved = quote.Market == null;
        for (var attempt = 0; !reserved && attempt < 2 && quote.Market != null; attempt++)
        {
            reserved = _materialMarket.TryReserve(quote.Market, ev.Operation, quote.Token);
            if (reserved || _materialMarket.IsCurrent(quote.Market) || !TryRefreshBuybackQuote(quote, comp, out quote))
                break;
        }
        if (!reserved)
        {
            _selling.Remove(user);
            Result(uid, ev.Actor, ev.Operation, "wh40k-market-unavailable");
            return;
        }
        _quotes[user] = quote;
        _ui.ServerSendUiMessage(uid, MerchantUiKey.Key, new MerchantAppraisalState(quote.Id, quote.Product, quote.Price), ev.Actor);
        var title = Comp<MerchantItemTokenComponent>(quote.Item);
        title.Verified = false;
        title.SaleOperation = ev.Operation;
        _operations.TrackWork(SellAsync(user, quote, ev.Operation));
    }

    private bool TryRefreshBuybackQuote(Quote previous, MerchantComponent merchant, out Quote current)
    {
        current = previous;
        if (merchant.Buyback is not { } catalog || !_prototypes.TryIndex(catalog, out var valuation) ||
            !valuation.Prices.TryGetValue(new EntProtoId(previous.Product), out var referencePrice) || referencePrice is <= 0 or > 1000000)
            return false;
        var market = _materialMarket.Enabled
            ? _materialMarket.Quote([previous.Item], specialPrices: new Dictionary<EntityUid, double> { [previous.Item] = referencePrice })
            : null;
        var price = market?.Amount ?? referencePrice;
        if (price <= 0)
            return false;
        current = previous with { Price = price, Market = market, Expires = _timing.CurTime + TimeSpan.FromSeconds(30) };
        return true;
    }

    private async Task SellAsync(NetUserId user, Quote quote, Guid operation)
    {
        var generation = _operations.Generation;
        var paid = false;
        var durable = false;
        try
        {
            Wh40kMerchantSale? sale = null;
            await _operations.OnSimulationThread(() =>
            {
                SalePhaseChanged?.Invoke(MerchantSalePhase.Locked);
                var capture = _serializer.CaptureRoots([new PersistentInventorySnapshotSerializer.CaptureRoot(
                    PersistentInventoryRootKind.Hand, "merchant", quote.Item)], "Wh40kDefault", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), new());
                if (capture.IsSuccess) sale = new() { Token = quote.Token, UserId = user.UserId, Operation = operation,
                    Merchant = MetaData(quote.Merchant).EntityPrototype!.ID, Product = quote.Product, Price = quote.Price,
                    PayloadJson = JsonSerializer.Serialize(capture.Payload), CreatedAt = DateTime.UtcNow };
            });
            if (sale == null) return;
            durable = await _db.ReserveWh40kMerchantSaleAsync(sale);
            if (!durable) return;
            var valid = false;
            await _operations.OnSimulationThread(() =>
            {
                SalePhaseChanged?.Invoke(MerchantSalePhase.Reserved);
                valid = generation == _operations.Generation && !_operations.IsStopping && Exists(quote.Item) &&
                    Exists(quote.Merchant) && TryComp(quote.Merchant, out MerchantComponent? merchant) &&
                    ValidViewer(quote.Merchant, merchant, quote.Body) && _hands.IsHolding(quote.Body, quote.Item) &&
                    !HasComp<PersistentInventoryOperationComponent>(quote.Body) &&
                    !_dialogue.IsInDialogue(Comp<ActorComponent>(quote.Body).PlayerSession) &&
                    TryComp(quote.Item, out MerchantItemTokenComponent? title) && title.SaleOperation == operation;
            });
            if (valid) paid = await _db.FinishWh40kMerchantSaleAsync(user.UserId, quote.Token, operation, true);
        }
        catch (Exception error) { Log.Error($"Merchant sale {operation} requires reconciliation: {error}"); }
        finally
        {
            var confirmed = false;
            try
            {
                // Read after an ambiguous response. A failed/unconfirmed payment never authorizes item deletion.
                var stored = await _db.GetWh40kMerchantSaleAsync(quote.Token);
                paid = stored is { State: 1 };
                if (stored is { State: 0 } && stored.Operation == operation)
                    confirmed = await _db.FinishWh40kMerchantSaleAsync(user.UserId, quote.Token, operation, false);
                else confirmed = !durable || stored is { State: 1 or 2 };
            }
            catch (Exception error) { Log.Error($"Merchant item remains fenced: {error}"); }
            await _operations.OnSimulationThread(() =>
            {
                if (quote.Market != null)
                    _materialMarket.FinishReservation(operation, confirmed ? paid : null);
                if (TryComp(quote.Item, out MerchantItemTokenComponent? title) && title.SaleOperation == operation)
                {
                    title.SaleOperation = Guid.Empty;
                    if (confirmed && paid)
                    {
                        SalePhaseChanged?.Invoke(MerchantSalePhase.Paid);
                        if (quote.Market != null)
                            _materialMarket.PreserveUnsoldChildren(quote.Market);
                        QueueDel(quote.Item);
                    }
                    else if (confirmed)
                        title.Verified = true;

                    if (confirmed)
                        SalePhaseChanged?.Invoke(MerchantSalePhase.Released);
                }
                _selling.Remove(user); _quotes.Remove(user);
                Result(quote.Merchant, quote.Body, operation, confirmed ? paid ? "wh40k-service-sold" : "wh40k-service-failed" : "wh40k-service-pending");
            });
            if (paid && confirmed) await _delivery.TryDeliverForUserAsync(user);
        }
    }

    private void UpdateSaleRecovery(float frameTime)
    {
        _saleRecoveryTimer += frameTime;
        if (_saleRecoveryTimer < 1 || _operations.IsStopping) return;
        _saleRecoveryTimer = 0;
        foreach (var (user, quote) in _quotes.ToArray())
        {
            if (_selling.Contains(user))
                continue;
            if (Exists(quote.Item) && TryComp<MerchantComponent>(quote.Merchant, out var merchant) &&
                ValidViewer(quote.Merchant, merchant, quote.Body) && _hands.IsHolding(quote.Body, quote.Item) &&
                TryRefreshBuybackQuote(quote, merchant, out var updated))
            {
                _quotes[user] = updated;
                if (updated.Price != quote.Price)
                    _ui.ServerSendUiMessage(quote.Merchant, MerchantUiKey.Key,
                        new MerchantAppraisalState(updated.Id, updated.Product, updated.Price), quote.Body);
            }
            else if (quote.Expires <= _timing.CurTime)
                _quotes.Remove(user);
        }
        var query = EntityQueryEnumerator<MerchantItemTokenComponent>();
        var count = 0;
        while (query.MoveNext(out var uid, out var token))
        {
            if (token.Verified || token.SaleOperation != Guid.Empty) continue;
            if (!_checking.Add(uid)) continue;
            _operations.TrackWork(CheckTitleAsync(uid, token.Token));
            if (++count == 32) break;
        }
    }

    private async Task CheckTitleAsync(EntityUid uid, Guid token)
    {
        try
        {
            var sale = await _db.GetWh40kMerchantSaleAsync(token);
            if (sale is { State: 0 } && !await _db.FinishWh40kMerchantSaleAsync(sale.UserId, sale.Token, sale.Operation, false)) return;
            await _operations.OnSimulationThread(() =>
            {
                if (!TryComp(uid, out MerchantItemTokenComponent? marker) || marker.Token != token) return;
                if (sale is { State: 1 }) QueueDel(uid);
                else marker.Verified = true;
            });
        }
        catch (Exception error) { Log.Error($"Merchant title recovery retained {token}: {error.GetType().Name}"); }
        finally { await _operations.OnSimulationThread(() => _checking.Remove(uid)); }
    }

    public async Task ReconcileSalesAsync(NetUserId user)
    {
        var titles = new List<(EntityUid Item, Guid Token)>();
        await _operations.OnSimulationThread(() =>
        {
            var query = EntityQueryEnumerator<MerchantItemTokenComponent>();
            while (query.MoveNext(out var uid, out var token))
                if (!token.Verified && token.SaleOperation == Guid.Empty &&
                    !_selling.Contains(user) && _checking.Add(uid)) titles.Add((uid, token.Token));
        });
        foreach (var (item, token) in titles) await CheckTitleAsync(item, token);
    }
}
