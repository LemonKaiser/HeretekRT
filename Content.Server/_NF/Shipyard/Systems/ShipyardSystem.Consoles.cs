using Content.Server.Access.Systems;
using Content.Server.Popups;
using Content.Server.Radio.EntitySystems;
using Content.Server._NF.Bank;
using Content.Server._NF.Shipyard.Components;
using Content.Server._NF.ShuttleRecords;
using Content.Server._Mono.SlotMachine;
using Content.Shared._NF.Bank.Components;
using Content.Shared._Mono.Traits.Physical;
using Content.Shared.Stacks;
using Content.Shared._NF.Shipyard;
using Content.Shared._NF.Shipyard.Events;
using Content.Shared._NF.Shipyard.BUI;
using Content.Shared._NF.Shipyard.Prototypes;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Chat; // Einstein Engines - Languages
using Content.Shared.Ghost;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Content.Shared.Radio;
using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StationRecords;
using Content.Server.Chat.Systems;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Server.StationRecords;
using Content.Server.StationRecords.Systems;
using Content.Shared.Database;
using Content.Shared.Preferences;
using static Content.Shared._NF.Shipyard.Components.ShuttleDeedComponent;
using Content.Server.Shuttles.Components;
using Content.Server._NF.Station.Components;
using System.Text.RegularExpressions;
using Content.Server._Mono.Grid;
using Content.Server.Shuttles.Systems;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;
using Content.Shared.Access;
using Content.Shared._NF.Bank.BUI;
using Content.Shared._NF.ShuttleRecords;
using Content.Server._Mono.Sector.Control;
using Content.Shared._Mono.Grid;
using Content.Shared.Forensics.Components;
using Robust.Server.Player;
using Content.Shared._Mono.Shipyard;
using Content.Shared._WH40K.OperationalDomain;
using Content.Shared.Tag;
using Robust.Shared.Timing;
using Content.Server._Mono.Detection;
using Content.Server._WH40K.Shipyard;
using Content.Server.Stack; // Mono
using Content.Shared._Mono.Traits.Physical; // Mono
using Content.Shared.Coordinates; // Mono
using Content.Shared.Stacks; // Mono
using Content.Server.Access.Components;
using Content.Server.CrewManifest;
using Content.Shared._Mono.Economy; // Mono
using Content.Shared._Mono.Economy.Components;
using Content.Shared.Roles; // Mono

namespace Content.Server._NF.Shipyard.Systems;

public sealed partial class ShipyardSystem : SharedShipyardSystem
{
    [Dependency] private StrategicControlSystem _strategicControl = default!;
    [Dependency] private AccessSystem _accessSystem = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IServerPreferencesManager _prefManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private IdCardSystem _idSystem = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private EntityManager _entityManager = default!;
    [Dependency] private ShuttleRecordsSystem _shuttleRecordsSystem = default!;
    [Dependency] private ShuttleConsoleLockSystem _shuttleConsoleLock = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private GridModifierSystem _hullmods = default!;
    [Dependency] private StackSystem _stackSystem = default!; // Mono
    [Dependency] private SharedCreditReceiverSystem _cash = default!; // Mono

    private static readonly Regex DeedRegex = new(@"\s*\([^()]*\)");
    private const string CreditPrototype = "Credit"; // Mono

    public void InitializeConsole()
    {

    }

    private async void OnPurchaseMessage(EntityUid shipyardConsoleUid, ShipyardConsoleComponent component, ShipyardConsolePurchaseMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (component.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        TryComp<IdCardComponent>(targetId, out var idCard);
        TryComp<ShipyardVoucherComponent>(targetId, out var voucher);
        if (idCard is null && voucher is null)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (voucher is { OwnerUserId: { } ownerUserId } &&
            (!_player.TryGetSessionByEntity(player, out var buyerSession) || buyerSession.UserId.UserId != ownerUserId))
        {
            ConsolePopup(player, Loc.GetString("wh40k-story-voucher-wrong-owner"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (HasComp<ShuttleDeedComponent>(targetId))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-already-deeded"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (TryComp<StrategicMachineComponent>(shipyardConsoleUid, out var machine) && !_strategicControl.MachineInService((shipyardConsoleUid, machine), player) ||
            TryComp<AccessReaderComponent>(shipyardConsoleUid, out var accessReaderComponent) && !_access.IsAllowed(player, shipyardConsoleUid, accessReaderComponent))
        {
            ConsolePopup(player, Loc.GetString("comms-console-permission-denied"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (!_prototypeManager.TryIndex<VesselPrototype>(args.Vessel, out var vessel))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-invalid-vessel"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (!GetAvailableShuttles(shipyardConsoleUid, targetId: targetId).available.Contains(vessel.ID))
        {
            PlayDenySound(player, shipyardConsoleUid, component);
            _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(player):player} tried to purchase a vessel that was never available.");
            return;
        }

        var name = vessel.Name;

        if (vessel.Price <= 0)
            return;

        if (!_operationalDomains.TryResolveOperationalDomain(shipyardConsoleUid, out var purchasingDomain))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-invalid-station"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (!TryComp<BankAccountComponent>(player, out var bank))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-bank"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (!_vesselPricing.TryGetPrice(vessel, out var purchasePrice))
        {
            ConsolePopup(player, Loc.GetString("wh40k-shipyard-price-unavailable"));
            PlayDenySound(player, shipyardConsoleUid, component);
            return;
        }

        if (voucher == null && args.Price != purchasePrice)
        {
            RejectChangedPurchasePrice(shipyardConsoleUid, component, player, bank.Balance, targetId, (ShipyardConsoleUiKey) args.UiKey);
            return;
        }

        // Mono - whether we use a voucher or not, we need the current balance here.
        _cash.TryGetCash(shipyardConsoleUid, out var cash, out var cashBalance);
        var voucherUsed = voucher != null;
        var cashDue = voucherUsed ? 0 : Math.Clamp(cashBalance, 0, purchasePrice);
        var remainingDebt = voucherUsed ? 0 : purchasePrice - cashDue;
        using var pending = new PendingShuttle(this);
        Action? collect = null;
        var denied = false;
        // Mono Start
        EntityUid? droneConsole = null;
        EntityUid? droneController = null;
        // Mono End

        bool AcceptPurchase()
        {
            if (!TryComp<ShipyardConsoleComponent>(shipyardConsoleUid, out var current) || current != component ||
                machine != null && !_strategicControl.MachineInService((shipyardConsoleUid, machine), player) ||
                component.TargetIdSlot.ContainerSlot?.ContainedEntity != targetId || HasComp<ShuttleDeedComponent>(targetId) ||
                !_operationalDomains.IsInOperationalDomain(shipyardConsoleUid, purchasingDomain) || !_ui.IsUiOpen(shipyardConsoleUid, args.UiKey, player) ||
                !GetAvailableShuttles(shipyardConsoleUid, targetId: targetId).available.Contains(vessel.ID) ||
                TryComp<AccessReaderComponent>(shipyardConsoleUid, out var reader) && !_access.IsAllowed(player, shipyardConsoleUid, reader))
                return false;

            return TryPrepareShuttle(purchasingDomain.Owner, vessel.ShuttlePath, pending, Settle);
        }

        bool Settle(EntityUid grid)
        {
            // Mono Start
            if (args.PreferredDock is { } preferred)
            {
                if (!TryGetEntity(preferred, out var dock) || !TryComp<DockingComponent>(dock, out var port) ||
                    !IsPurchaseDock(shipyardConsoleUid, purchasingDomain.Owner, (dock.Value, port), out var xform))
                {
                    denied = true;
                    ConsolePopup(player, Loc.GetString("shipyard-console-dock-unavailable"));
                    return false;
                }

                pending.Target = xform.GridUid!.Value;
                pending.PreferredDock = (dock.Value, xform.LocalPosition);
            }

            if (!_dronePoints.TryPreparePurchase(pending.Target, grid, out droneConsole, out droneController))
            {
                denied = true;
                ConsolePopup(player, Loc.GetString("drone-point-link-unavailable"));
                return false;
            }
            // Mono End

            var ev = new AttemptShipyardShuttlePurchaseEvent(grid, player, vessel);
            RaiseLocalEvent(ref ev);
            if (ev.Cancelled)
            {
                denied = true;
                ConsolePopup(player, Loc.GetString(ev.CancelReason));
                return false;
            }

            if (TryComp<ShipyardListingComponent>(shipyardConsoleUid, out var listing) && listing.Hullmods.Count > 0)
                _hullmods.ModifyGrid(grid, [.. listing.Hullmods]);

            if (!_vesselPricing.TryGetPrice(vessel, grid, out var actualPrice) || voucher == null && actualPrice != purchasePrice)
            {
                denied = true;
                RejectChangedPurchasePrice(shipyardConsoleUid, component, player, bank.Balance, targetId, (ShipyardConsoleUiKey) args.UiKey);
                return false;
            }

            if (voucher != null)
            {
                var remainingTime = voucher.NextBuyAt - _timing.CurTime;
                if (remainingTime > TimeSpan.Zero)
                {
                    denied = true;
                    ConsolePopup(player, Loc.GetString("ship-voucher-cooldown-active", ("remainingTime", Math.Ceiling(remainingTime.TotalMinutes))));
                    return false;
                }
                voucher.NextBuyAt = _timing.CurTime + voucher.Cooldown;
                if (voucher.RedemptionsLeft <= 0)
                {
                    denied = true;
                    ConsolePopup(player, Loc.GetString("shipyard-console-no-voucher-redemptions"));
                    if (voucher.DestroyOnEmpty)
                        Del(targetId);
                    return false;
                }
                voucher.RedemptionsLeft--;
                return true;
            }

            return cashDue == 0 || _cash.TryPrepareCashPayment(shipyardConsoleUid, cash?.Owner, cashBalance, cashDue, out collect);
        }

        if (!await _bank.TryPurchaseAsync(player, remainingDebt, AcceptPurchase))
        {
            if (!Deleted(player) && !Deleted(shipyardConsoleUid))
            {
                if (!denied)
                    ConsolePopup(player, Loc.GetString("cargo-console-insufficient-funds", ("cost", purchasePrice)));
                PlayDenySound(player, shipyardConsoleUid, component);
            }
            return;
        }

        collect?.Invoke();
        SetVesselPrototype(pending.Grid!.Value, vessel); // Mono
        var shuttleUid = LaunchShuttle(purchasingDomain.Owner, vessel.ShuttlePath, pending);
        // Mono Start
        if (droneConsole is { } console && droneController is { } controller)
            _dronePoints.LinkPurchase(console, controller);
        // Mono End
        cashBalance = _cash.GetCashBalance(shipyardConsoleUid);

        // Add company information to the shuttle from the ID card or voucher
        string? companyName = null;

        // First try to get company from ID card
        if (TryComp<IdCardComponent>(targetId, out var idCardCompany) &&
            !string.IsNullOrEmpty(idCardCompany.CompanyName))
        {
            companyName = idCardCompany.CompanyName;
        }
        // If no ID card company, try to get from voucher
        else if (TryComp<ShipyardVoucherComponent>(targetId, out var voucherCompany) &&
                 !string.IsNullOrEmpty(voucherCompany.CompanyName))
        {
            companyName = voucherCompany.CompanyName;
        }

        // Mono Start
        var shuttleStation = InitializeVesselLaunch(shuttleUid, vessel, companyName);
        if (shuttleStation is { } launchedStation)
            name = Name(launchedStation);
        // Mono End

        if (TryComp<AccessComponent>(targetId, out var newCap))
        {
            var newAccess = newCap.Tags.ToList();
            newAccess.AddRange(component.NewAccessLevels);
            _accessSystem.TrySetTags(targetId, newAccess, newCap);
        }

        var shuttleOwner = Name(player).Trim();
        var deedShuttle = BindShuttleDeed(shuttleUid, targetId, name, shuttleOwner, voucherUsed);

        if (!voucherUsed)
        {
            if (!string.IsNullOrEmpty(component.NewJobTitle))
                _idSystem.TryChangeJobTitle(targetId, component.NewJobTitle, idCard, player);
        }

        if (shuttleStation is { } destination &&
            TryComp<StationRecordKeyStorageComponent>(targetId, out var keyStorage) &&
            keyStorage.Key is { } recordKey)
        {
            if (_records.TryGetRecord<GeneralStationRecord>(recordKey, out var record))
            {
                _records.AddRecordEntry(destination, record);
            }
            else if (_mind.TryGetMind(player, out _, out var mind) &&
                     _prefManager.GetPreferencesOrNull(mind.UserId)?.SelectedCharacter is HumanoidCharacterProfile profile &&
                     TryComp<FingerprintComponent>(player, out var fingerprint) &&
                     TryComp<DnaComponent>(player, out var dna) &&
                     TryComp<StationRecordsComponent>(destination, out var records))
            {
                _records.CreateGeneralRecord(destination, targetId, profile.Name, profile.Age, profile.Species,
                    profile.Gender, "Captain", fingerprint.Fingerprint, dna.DNA, profile, records);
            }
        }
        if (shuttleStation is { } newStation)
            _records.Synchronize(newStation);
        if (purchasingDomain.Kind == OperationalDomainKind.Station)
            _records.Synchronize(purchasingDomain.Owner);

        ApplyVesselLaunchComponents(shuttleUid, vessel, Transform(shipyardConsoleUid).GridUid);
        // Mono End

        _vesselPricing.RecordPurchase(shuttleUid, voucherUsed ? 0 : purchasePrice);

        var sellValue = 0;
        if (!voucherUsed)
        {
            // Get the price of the ship
            sellValue = CalculateShipResaleValue((shipyardConsoleUid, component), shuttleUid);
        }

        SendPurchaseMessage(shipyardConsoleUid, player, name, component.ShipyardChannel, secret: false);
        if (component.SecretShipyardChannel is { } secretChannel)
            SendPurchaseMessage(shipyardConsoleUid, player, name, secretChannel, secret: true);

        _operationalDomains.TryMarkVesselDomain(shuttleUid);
        PlayConfirmSound(player, shipyardConsoleUid, component);
        if (voucherUsed)
            _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low, $"{ToPrettyString(player):actor} used {ToPrettyString(targetId)} to purchase shuttle {ToPrettyString(shuttleUid)} with a voucher via {ToPrettyString(shipyardConsoleUid)}");
        else
            _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low, $"{ToPrettyString(player):actor} used {ToPrettyString(targetId)} to purchase shuttle {ToPrettyString(shuttleUid)} for {purchasePrice} credits via {ToPrettyString(shipyardConsoleUid)}");

        // Adding the record to the shuttle records system makes them eligible to be copied.
        // Can be set on the component of the shipyard.
        if (component.CanTransferDeed)
        {
            _shuttleRecordsSystem.AddRecord(
                new ShuttleRecord(
                    name: deedShuttle.ShuttleName ?? "",
                    suffix: deedShuttle.ShuttleNameSuffix ?? "",
                    ownerName: shuttleOwner,
                    entityUid: _entityManager.GetNetEntity(shuttleUid),
                    purchasedWithVoucher: voucherUsed,
                    purchasePrice: (uint)purchasePrice
                )
            );
        }

        CompleteVesselLaunch(shuttleUid, player); // Mono
        RefreshState(shipyardConsoleUid, bank.Balance, cashBalance, true, name, sellValue, targetId, (ShipyardConsoleUiKey)args.UiKey, voucherUsed); // Mono
    }

    private void TryParseShuttleName(ShuttleDeedComponent deed, string name)
    {
        // The logic behind this is: if a name part fits the requirements, it is the required part. Otherwise it's the name.
        // This may cause problems but ONLY when renaming a ship. It will still display properly regardless of this.
        var nameParts = name.Split(' ');

        var hasSuffix = nameParts.Length > 1 && nameParts.Last().Length < MaxSuffixLength && nameParts.Last().Contains('-');
        deed.ShuttleNameSuffix = hasSuffix ? nameParts.Last() : null;
        deed.ShuttleName = String.Join(" ", nameParts.SkipLast(hasSuffix ? 1 : 0));
    }

    public async void OnSellMessage(EntityUid uid, ShipyardConsoleComponent component, ShipyardConsoleSellMessage args)
    {
        if (args.Actor is not { Valid: true } player ||
            TryComp<StrategicMachineComponent>(uid, out var machine) && !_strategicControl.MachineInService((uid, machine), player))
            return;

        if (component.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        TryComp<IdCardComponent>(targetId, out var idCard);
        TryComp<ShipyardVoucherComponent>(targetId, out var voucher);
        if (idCard is null && voucher is null)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (voucher != null &&
            voucher.OwnerUserId is { } ownerId &&
            (!TryComp<Robust.Shared.Player.ActorComponent>(player, out var sellActor) ||
             sellActor.PlayerSession.UserId.UserId != ownerId))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (!TryComp<ShuttleDeedComponent>(targetId, out var deed) || deed.ShuttleUid is not { Valid: true } shuttleUid)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-deed"));
            PlayDenySound(player, uid, component);
            return;
        }

        bool voucherUsed = deed.PurchasedWithVoucher;

        if (!TryComp<BankAccountComponent>(player, out var bank))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-bank"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (_station.GetOwningStation(uid) is not { Valid: true } stationUid)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-invalid-station"));
            PlayDenySound(player, uid, component);
            return;
        }

        var shuttleName = ToPrettyString(shuttleUid); // Grab the name before it gets 1984'd

        // Check for shipyard blacklisting components
        var disableSaleQuery = GetEntityQuery<ShipyardSellConditionComponent>();
        var xformQuery = GetEntityQuery<TransformComponent>();
        var disableSaleMsg = FindDisableShipyardSaleObjects(shuttleUid, (ShipyardConsoleUiKey)args.UiKey, disableSaleQuery, xformQuery);
        if (disableSaleMsg != null)
        {
            ConsolePopup(player, Loc.GetString(disableSaleMsg));
            PlayDenySound(player, uid, component);
            return;
        }

        var saleResult = CheckShuttleSale(stationUid, shuttleUid);
        if (saleResult.Error != ShipyardSaleError.Success)
        {
            switch (saleResult.Error)
            {
                case ShipyardSaleError.Undocked:
                    ConsolePopup(player, Loc.GetString("shipyard-console-sale-not-docked"));
                    break;
                case ShipyardSaleError.OrganicsAboard:
                    ConsolePopup(player, Loc.GetString("shipyard-console-sale-organic-aboard", ("name", saleResult.OrganicName ?? "Somebody")));
                    break;
                case ShipyardSaleError.InvalidShip:
                    ConsolePopup(player, Loc.GetString("shipyard-console-sale-invalid-ship"));
                    break;
                default:
                    ConsolePopup(player, Loc.GetString("shipyard-console-sale-unknown-reason", ("reason", saleResult.Error.ToString())));
                    break;
            }
            PlayDenySound(player, uid, component);
            return;
        }

        var appraisal = GetShipSaleValue(shuttleUid, component);
        var bill = CalculateSaleProceeds(appraisal, component);
        var physical = HasComp<IronmanComponent>(player);
        bool AcceptSale()
        {
            return TryComp<ShipyardConsoleComponent>(uid, out var current) && current == component &&
                   (machine == null || _strategicControl.MachineInService((uid, machine), player)) &&
                   _ui.IsUiOpen(uid, args.UiKey, player) && component.TargetIdSlot.ContainerSlot?.ContainedEntity == targetId &&
                   TryComp<ShuttleDeedComponent>(targetId, out var attached) && attached == deed &&
                   attached.ShuttleUid == shuttleUid && !EntityManager.IsQueuedForDeletion(shuttleUid) &&
                   _station.GetOwningStation(uid) == stationUid &&
                   CheckShuttleSale(stationUid, shuttleUid).Error == ShipyardSaleError.Success &&
                   FindDisableShipyardSaleObjects(shuttleUid, (ShipyardConsoleUiKey) args.UiKey,
                       GetEntityQuery<ShipyardSellConditionComponent>(), GetEntityQuery<TransformComponent>()) == null &&
                   GetShipSaleValue(shuttleUid, component) == appraisal &&
                   _vesselPricing.ApproveMaterialSale(shuttleUid, () => true);
        }

        var approved = !voucherUsed && !physical && bill > 0
            ? await _bank.TryCreditAsync(player, bill, AcceptSale)
            : AcceptSale();
        if (!approved)
        {
            if (!Deleted(player) && !Deleted(uid))
            {
                ConsolePopup(player, Loc.GetString("wh40k-shipyard-sale-credit-failed"));
                PlayDenySound(player, uid, component);
            }
            return;
        }

        if (_station.GetOwningStation(shuttleUid) is { Valid: true } shuttleStation
            && TryComp<StationRecordKeyStorageComponent>(targetId, out var keyStorage)
            && keyStorage.Key != null
            && keyStorage.Key.Value.OriginStation == shuttleStation
            && _records.TryGetRecord<GeneralStationRecord>(keyStorage.Key.Value, out var record))
        {
            //_records.RemoveRecord(keyStorage.Key.Value);
            _records.AddRecordEntry(stationUid, record);
            _records.Synchronize(stationUid);
        }

        CompleteShuttleSale(stationUid, shuttleUid, uid, appraisal);
        RemComp<ShuttleDeedComponent>(targetId);

        if (!voucherUsed)
        {
            bill = ApplySaleTerms(appraisal, component);

            if (physical && bill > 0) // Mono start - Ironman players cannot access their bank, so they need physical money
            {
                //spawn the cash stack for Ironman players
                _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low, $"{ToPrettyString(player):actor} withdrew {bill} from {ToPrettyString(uid)}");
                var stackPrototype = _prototypeManager.Index<StackPrototype>(CreditPrototype);
                _stackSystem.Spawn(bill, stackPrototype, Transform(uid).Coordinates);
            }
            else
            {
                PlayConfirmSound(player, uid, component);
            } // Mono end
        }

        var name = GetFullName(deed);
        SendSellMessage(uid, deed.ShuttleOwner!, name, component.ShipyardChannel, player, secret: false);
        if (component.SecretShipyardChannel is { } secretChannel)
            SendSellMessage(uid, deed.ShuttleOwner!, name, secretChannel, player, secret: true);

        EntityUid? refreshId = targetId;

        if (voucherUsed)
            _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low, $"{ToPrettyString(player):actor} used {ToPrettyString(targetId)} to sell {shuttleName} (purchased with voucher) via {ToPrettyString(uid)}");
        else
            _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low, $"{ToPrettyString(player):actor} used {ToPrettyString(targetId)} to sell {shuttleName} for {bill} credits via {ToPrettyString(uid)}");

        // No uses on the voucher left, destroy it.
        if (voucher != null
            && voucher!.RedemptionsLeft <= 0
            && voucher!.DestroyOnEmpty)
        {
            QueueDel(targetId);
            refreshId = null;
        }

        RefreshState(uid, bank.Balance, _cash.GetCashBalance(uid), true, null, 0, refreshId, (ShipyardConsoleUiKey)args.UiKey, voucherUsed); // Mono
    }

    /// <summary>
    /// Checks if a player is currently on the unassign cooldown and returns the remaining time.
    /// </summary>
    private TimeSpan? GetRemainingCooldownTime(EntityUid player)
    {
        if (!TryComp<ShipyardUnassignCooldownComponent>(player, out var cooldown))
            return null;

        var currentTime = _timing.CurTime;
        if (currentTime >= cooldown.NextUnassignTime)
            return null;

        return cooldown.NextUnassignTime - currentTime;
    }

    private void OnConsoleUIOpened(EntityUid uid, ShipyardConsoleComponent component, BoundUIOpenedEvent args)
    {
        if (!component.Initialized)
            return;

        // kind of cursed. We need to update the UI when an Id is entered, but the UI needs to know the player characters bank account.
        if (!TryComp<ActivatableUIComponent>(uid, out var uiComp) || uiComp.Key == null)
            return;

        if (args.Actor is not { Valid: true } player)
            return;

        //      mayhaps re-enable this later for HoS/SA
        //        var station = _station.GetOwningStation(uid);

        if (!TryComp<BankAccountComponent>(player, out var bank))
            return;

        var targetId = component.TargetIdSlot.ContainerSlot?.ContainedEntity;

        if (TryComp<ShuttleDeedComponent>(targetId, out var deed))
        {
            if (Deleted(deed!.ShuttleUid))
            {
                RemComp<ShuttleDeedComponent>(targetId!.Value);
                return;
            }
        }

        var voucherUsed = HasComp<ShipyardVoucherComponent>(targetId);

        int sellValue = 0;
        if (deed?.ShuttleUid != null)
        {
            sellValue = CalculateShipResaleValue((uid, component), deed.ShuttleUid.Value);
        }

        var fullName = deed != null ? GetFullName(deed) : null;

        // If the player is on cooldown, disable the unassign button
        var remainingCooldown = GetRemainingCooldownTime(player);
        if (remainingCooldown.HasValue)
        {
            // TODO: Update UI to show cooldown time on button
            // For now we'll just let them see the cooldown message when they try to use it
        }

        RefreshState(uid, bank.Balance, _cash.GetCashBalance(uid), true, fullName, sellValue, targetId, (ShipyardConsoleUiKey)args.UiKey, voucherUsed); // Mono
    }

    private void ConsolePopup(EntityUid uid, string text)
    {
        _popup.PopupEntity(text, uid);
    }

    private void SendPurchaseMessage(EntityUid uid, EntityUid player, string name, string shipyardChannel, bool secret)
    {
        var channel = _prototypeManager.Index<RadioChannelPrototype>(shipyardChannel);

        if (secret)
        {
            _chat.TrySendInGameICMessage(uid, Loc.GetString("shipyard-console-docking-secret"), InGameICChatType.Speak, true);
        }
        else
        {
            _radio.SendRadioMessage(uid, Loc.GetString("shipyard-console-docking", ("owner", player), ("vessel", name)), channel, uid);
            _chat.TrySendInGameICMessage(uid, Loc.GetString("shipyard-console-docking", ("owner", player!), ("vessel", name)), InGameICChatType.Speak, true);
        }
    }

    private void SendSellMessage(EntityUid uid, string? player, string name, string shipyardChannel, EntityUid seller, bool secret)
    {
        var channel = _prototypeManager.Index<RadioChannelPrototype>(shipyardChannel);

        if (secret)
        {
            _chat.TrySendInGameICMessage(uid, Loc.GetString("shipyard-console-leaving-secret"), InGameICChatType.Speak, true);
        }
        else
        {
            _radio.SendRadioMessage(uid, Loc.GetString("shipyard-console-leaving", ("owner", player!), ("vessel", name!), ("player", seller)), channel, uid);
            _chat.TrySendInGameICMessage(uid, Loc.GetString("shipyard-console-leaving", ("owner", player!), ("vessel", name!), ("player", seller)), InGameICChatType.Speak, true);
        }
    }

    private void PlayDenySound(EntityUid playerUid, EntityUid consoleUid, ShipyardConsoleComponent component)
    {
        _audio.PlayEntity(component.ErrorSound, playerUid, consoleUid);
    }

    private void PlayConfirmSound(EntityUid playerUid, EntityUid consoleUid, ShipyardConsoleComponent component)
    {
        _audio.PlayEntity(component.ConfirmSound, playerUid, consoleUid);
    }

    private void OnItemSlotChanged(EntityUid uid, ShipyardConsoleComponent component, ContainerModifiedMessage args)
    {
        if (!component.Initialized)
            return;

        if (args.Container.ID != component.TargetIdSlot.ID &&
            (!_cash.TryGetCashSlot(uid, out var slot) || args.Container.ID != slot.ContainerSlot?.ID))
            return;

        // kind of cursed. We need to update the UI when an Id is entered, but the UI needs to know the player characters bank account.
        if (!TryComp<ActivatableUIComponent>(uid, out var uiComp) || uiComp.Key == null)
            return;

        var uiUsers = _ui.GetActors(uid, uiComp.Key);

        foreach (var user in uiUsers)
        {
            if (user is not { Valid: true } player)
                continue;

            if (!TryComp<BankAccountComponent>(player, out var bank))
                continue;

            var targetId = component.TargetIdSlot.ContainerSlot?.ContainedEntity;

            if (TryComp<ShuttleDeedComponent>(targetId, out var deed))
            {
                if (Deleted(deed!.ShuttleUid))
                {
                    RemComp<ShuttleDeedComponent>(targetId!.Value);
                    continue;
                }
            }

            var voucherUsed = HasComp<ShipyardVoucherComponent>(targetId);

            int sellValue = 0;
            if (deed?.ShuttleUid != null)
            {
                sellValue = CalculateShipResaleValue((uid, component), deed.ShuttleUid.Value);
            }

            _cash.TryGetCash(uid, out _, out var cashBalance);

            var fullName = deed != null ? GetFullName(deed) : null;
            RefreshState(uid,
                bank.Balance,
                cashBalance, // Mono
                true,
                fullName,
                sellValue,
                targetId,
                (ShipyardConsoleUiKey)uiComp.Key,
                voucherUsed);

        }
    }

    /// <summary>
    /// Looks for a living, sapient being aboard a particular entity.
    /// </summary>
    /// <param name="uid">The entity to search (e.g. a shuttle, a station)</param>
    /// <param name="mobQuery">A query to get the MobState from an entity</param>
    /// <param name="xformQuery">A query to get the transform component of an entity</param>
    /// <returns>The name of the sapient being if one was found, null otherwise.</returns>
    public string? FoundOrganics(EntityUid uid, EntityQuery<MobStateComponent> mobQuery, EntityQuery<TransformComponent> xformQuery)
    {
        var xform = xformQuery.GetComponent(uid);
        var childEnumerator = xform.ChildEnumerator;

        while (childEnumerator.MoveNext(out var child))
        {
            // Ghosts don't stop a ship sale.
            if (HasComp<GhostComponent>(child))
                continue;

            // Check if we have a player entity that's either still around or alive and may come back
            if (_player.TryGetSessionByEntity(child, out var session)
                || _mind.TryGetMind(child, out var mind, out var mindComp)
                    && !_mind.IsCharacterDeadPhysically(mindComp))
            {
                return Name(child);
            }
            else
            {
                var charName = FoundOrganics(child, mobQuery, xformQuery);
                if (charName != null)
                    return charName;
            }
        }

        return null;
    }

    /// <summary>
    /// Looks for any entities marked as preventing sale on a shuttle
    /// </summary>
    /// <param name="shuttle">The entity to search (e.g. a shuttle, a station)</param>
    /// <param name="key">The UI key of the current shipyard console. Used to see if the shipyard should ignore this check</param>
    /// <param name="disableSaleQuery">A query to get any marked objects from an entity</param>
    /// <param name="xformQuery">A query to get the transform component of an entity</param>
    /// <returns>The reason that a shuttle should be blocked from sale, null otherwise.</returns>
    public string? FindDisableShipyardSaleObjects(EntityUid shuttle, ShipyardConsoleUiKey key, EntityQuery<ShipyardSellConditionComponent> disableSaleQuery, EntityQuery<TransformComponent> xformQuery)
    {
        if (EntityManager.System<SlotMachineSystem>().HasCabinetFunds(shuttle))
            return "casino-reserve-aboard";

        var xform = xformQuery.GetComponent(shuttle);
        var childEnumerator = xform.ChildEnumerator;

        while (childEnumerator.MoveNext(out var child))
        {
            if (disableSaleQuery.TryGetComponent(child, out var disableSale)
                && disableSale.BlockSale is true
                && !disableSale.AllowedShipyardTypes.Contains(key))
            {
                return disableSale.Reason ?? "shipyard-console-fallback-prevent-sale";
            }
        }

        return null;
    }

    private struct IDShipAccesses
    {
        public IReadOnlyCollection<ProtoId<AccessLevelPrototype>> Tags;
        public IReadOnlyCollection<ProtoId<AccessGroupPrototype>> Groups;
    }

    /// <summary>
    ///   Returns all shuttle prototype IDs the given shipyard console can offer.
    /// </summary>
    public (List<string> available, List<string> unavailable) GetAvailableShuttles(EntityUid uid, ShipyardConsoleUiKey? key = null,
        ShipyardListingComponent? listing = null, EntityUid? targetId = null)
    {
        var available = new List<string>();
        var unavailable = new List<string>();

        if (key == null && TryComp<UserInterfaceComponent>(uid, out var ui))
        {
            // Try to find a ui key that is an instance of the shipyard console ui key
            foreach (var (k, v) in ui.Actors)
            {
                if (k is ShipyardConsoleUiKey shipyardKey)
                {
                    key = shipyardKey;
                    break;
                }
            }
        }

        if (key != null && TryComp<StrategicMachineComponent>(uid, out var machine) && machine.Company != null &&
            !_prototypeManager.EnumeratePrototypes<VesselPrototype>().Any(v => v.Group == key))
            key = ShipyardConsoleUiKey.Shipyard;

        // No listing provided, try to get the current one from the console being used as a default.
        if (listing is null)
            TryComp(uid, out listing);

        IDShipAccesses accesses;
        bool initialHasAccess = true;
        var voucherAllowed = new HashSet<ProtoId<VesselPrototype>>(); // Mono - this line and everything related
        // Construct access set from input type (voucher or ID card)
        if (TryComp<ShipyardVoucherComponent>(targetId, out var voucher))
        {
            voucherAllowed = voucher.Vessels;
            accesses.Tags = new HashSet<ProtoId<AccessLevelPrototype>>();
            accesses.Groups = new HashSet<ProtoId<AccessGroupPrototype>>();
            initialHasAccess = false;
        }

        else if (TryComp<AccessComponent>(targetId, out var accessComponent))
        {
            accesses.Tags = accessComponent.Tags;
            accesses.Groups = accessComponent.Groups;
        }
        else
        {
            accesses.Tags = new HashSet<ProtoId<AccessLevelPrototype>>();
            accesses.Groups = new HashSet<ProtoId<AccessGroupPrototype>>();
        }

        foreach (var vessel in _prototypeManager.EnumeratePrototypes<VesselPrototype>())
        {
            var listedExplicitly = listing?.Shuttles.Contains(vessel.ID) ?? false;
            var listedByGroup = listing?.Groups is { } groups
                ? groups.Contains(vessel.Group)
                : key != null && key != ShipyardConsoleUiKey.Custom && vessel.Group == key;
            var voucherBypass = voucherAllowed.Contains(vessel.ID);

            if (!voucherBypass &&
                ((!listedExplicitly && !listedByGroup) ||
                 (listing?.ExcludedShuttles.Contains(vessel.ID) ?? false)))
                continue;

            bool hasAccess = initialHasAccess;
            // If the vessel needs access to be bought, check the user's access.
            if (!string.IsNullOrEmpty(vessel.Access))
            {
                hasAccess = false;
                // Check tags
                if (accesses.Tags.Contains(vessel.Access))
                    hasAccess = true;

                // Check each group if we haven't found access already.
                if (!hasAccess)
                {
                    foreach (var groupId in accesses.Groups)
                    {
                        var groupProto = _prototypeManager.Index(groupId);
                        if (groupProto?.Tags.Contains(vessel.Access) ?? false)
                        {
                            hasAccess = true;
                            break;
                        }
                    }
                }
            }

            // If not purchasable, only allow it if the voucher says so.
            if (vessel.Purchasable && hasAccess || voucherAllowed.Contains(vessel.ID))
                available.Add(vessel.ID);
            else
                unavailable.Add(vessel.ID);
        }

        return (available, unavailable);
    }

    private void RefreshState(EntityUid uid, int balance, int cashBalance, bool access, string? shipDeed, int shipSellValue, EntityUid? targetId, ShipyardConsoleUiKey uiKey, bool freeListings) // Mono
    {
        var vessels = GetAvailableShuttles(uid, uiKey, targetId: targetId);
        var prices = new Dictionary<string, int>();
        foreach (var id in vessels.available.Concat(vessels.unavailable))
        {
            if (_prototypeManager.TryIndex<VesselPrototype>(id, out var vessel) &&
                vessel.Price > 0 && _vesselPricing.TryGetPrice(vessel, out var price))
                prices[id] = price;
        }

        var sellRate = CalculateSellRate(uid);
        if (TryComp<ShuttleDeedComponent>(targetId, out var deed) &&
            TryComp<ShipyardResaleComponent>(deed.ShuttleUid, out var resale) && resale.PurchasePrice > 0)
            sellRate = (float) shipSellValue / resale.PurchasePrice;

        var newState = new ShipyardConsoleInterfaceState(
            balance,
            cashBalance, // Mono
            access,
            shipDeed,
            shipSellValue,
            targetId.HasValue,
            ((byte)uiKey),
            vessels,
            uiKey.ToString(),
            freeListings,
            sellRate,
            prices);

        _ui.SetUiState(uid, uiKey, newState);
    }

    #region Deed Assignment
    public ShuttleDeedComponent BindShuttleDeed(
        EntityUid shuttleUid,
        EntityUid targetId,
        string name,
        string shuttleOwner,
        bool purchasedWithVoucher)
    {
        var voucherUid = purchasedWithVoucher ? targetId.ToString() : null;
        var deed = EnsureComp<ShuttleDeedComponent>(targetId);
        AssignShuttleDeedProperties(deed, shuttleUid, name, shuttleOwner, purchasedWithVoucher, voucherUid);
        deed.DeedHolder = targetId;

        var shuttleDeed = EnsureComp<ShuttleDeedComponent>(shuttleUid);
        AssignShuttleDeedProperties(shuttleDeed, shuttleUid, name, shuttleOwner, purchasedWithVoucher, voucherUid);

        // Add ship access control
        AddShipAccessToEntities(shuttleUid, targetId);
        return shuttleDeed;
    }

    public void AssignShuttleDeedProperties(
        ShuttleDeedComponent deed,
        EntityUid? shuttleUid,
        string? shuttleName,
        string? shuttleOwner,
        bool purchasedWithVoucher,
        string? purchaseVoucherUid = null)
    {
        deed.ShuttleUid = shuttleUid;
        TryParseShuttleName(deed, shuttleName!);
        deed.ShuttleOwner = shuttleOwner;
        deed.PurchasedWithVoucher = purchasedWithVoucher;
        deed.PurchaseVoucherUid = purchaseVoucherUid;
    }

    private void OnInitDeedSpawner(EntityUid uid, StationDeedSpawnerComponent component, MapInitEvent args)
    {
        if (!HasComp<IdCardComponent>(uid)) // Test if the deed on an ID
            return;

        var xform = Transform(uid); // Get the grid the card is on
        if (xform.GridUid == null)
            return;

        if (!TryComp<ShuttleDeedComponent>(xform.GridUid.Value, out var shuttleDeed) || !TryComp<ShuttleComponent>(xform.GridUid.Value, out var shuttle) || !HasComp<TransformComponent>(xform.GridUid.Value) || shuttle == null || ShipyardMap == null)
            return;

        var output = DeedRegex.Replace($"{shuttleDeed.ShuttleOwner}", ""); // Removes content inside parentheses along with parentheses and a preceding space
        _idSystem.TryChangeFullName(uid, output); // Update the card with owner name

        var deedID = EnsureComp<ShuttleDeedComponent>(uid);
        AssignShuttleDeedProperties(deedID, shuttleDeed.ShuttleUid, shuttleDeed.ShuttleName, shuttleDeed.ShuttleOwner, shuttleDeed.PurchasedWithVoucher, shuttleDeed.PurchaseVoucherUid);
    }
    #endregion

    #region Ship Pricing
    private void RejectChangedPurchasePrice(EntityUid uid, ShipyardConsoleComponent component, EntityUid player, int balance, EntityUid targetId, ShipyardConsoleUiKey uiKey)
    {
        ConsolePopup(player, Loc.GetString("wh40k-shipyard-price-changed"));
        PlayDenySound(player, uid, component);
        RefreshState(uid, balance, _cash.GetCashBalance(uid), true, null, 0, targetId, uiKey, false);
    }

    // Calculates the sell rate of a given shipyard console
    private float CalculateSellRate(Entity<ShipyardConsoleComponent?> console)
    {
        if (!Resolve(console, ref console.Comp))
            return 0.0f;

        var taxRate = 0.0f;
        foreach (var taxAccount in console.Comp.TaxAccounts)
        {
            taxRate += taxAccount.Value;
        }
        taxRate = 1.0f - taxRate;  // Return the value minus the taxes

        if (console.Comp.IgnoreBaseSaleRate)
            return taxRate;
        else
            return _baseSaleRate * taxRate;
    }

    private int CalculateShipResaleValue(Entity<ShipyardConsoleComponent?> console, EntityUid shuttle)
    {
        if (!Resolve(console, ref console.Comp))
            return 0;

        return CalculateSaleProceeds(GetShipSaleValue(shuttle, console.Comp), console.Comp);
    }

    // Calculates total sales tax over all accounts.
    private int CalculateTotalSalesTax(ShipyardConsoleComponent component, int sellValue)
    {
        int salesTax = 0;
        foreach (var (account, taxCoeff) in component.TaxAccounts)
            salesTax += CalculateSalesTax(sellValue, taxCoeff);
        return salesTax;
    }

    // Calculates sales tax for a particular account.
    private int CalculateSalesTax(int sellValue, float taxRate)
    {
        if (float.IsFinite(taxRate) && taxRate > 0f)
            return (int)(sellValue * taxRate);
        return 0;
    }
    #endregion Ship Pricing

    public void OnRenameMessage(EntityUid uid, ShipyardConsoleComponent component, ShipyardConsoleRenameMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (component.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (TryComp<ShipyardVoucherComponent>(targetId, out var renameVoucher) &&
            renameVoucher.OwnerUserId is { } renameOwnerId &&
            (!TryComp<Robust.Shared.Player.ActorComponent>(player, out var renameActor) ||
             renameActor.PlayerSession.UserId.UserId != renameOwnerId))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (!TryComp<ShuttleDeedComponent>(targetId, out var deed) || deed.ShuttleUid == null)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-deed"));
            PlayDenySound(player, uid, component);
            return;
        }

        // Validate the new name
        var newName = args.NewName.Trim();
        if (string.IsNullOrEmpty(newName))
        {
            ConsolePopup(player, "Ship name cannot be empty.");
            PlayDenySound(player, uid, component);
            return;
        }

        if (newName.Length > ShuttleDeedComponent.MaxNameLength)
        {
            ConsolePopup(player, $"Ship name cannot exceed {ShuttleDeedComponent.MaxNameLength} characters.");
            PlayDenySound(player, uid, component);
            return;
        }

        // Get the old name for logging
        var oldName = GetFullName(deed);

        // Preserve the original sell value from the current UI state
        int originalSellValue = 0;
        if (_ui.TryGetUiState<ShipyardConsoleInterfaceState>(uid, (ShipyardConsoleUiKey)args.UiKey, out var currentState))
        {
            originalSellValue = currentState.ShipSellValue;
        }

        // Rename the ship using the existing method
        if (TryRenameShuttle(targetId, deed, newName, deed.ShuttleNameSuffix))
        {
            ConsolePopup(player, $"Ship renamed to '{GetFullName(deed)}'");
            PlayConfirmSound(player, uid, component);

            // Get the player's balance or use 0 if they don't have a bank account
            int balance = 0;
            if (TryComp<BankAccountComponent>(player, out var bank))
                balance = bank.Balance;

            // Update the UI with the new ship name, preserving the original sell value
            var fullName = GetFullName(deed);
            RefreshState(uid, balance, _cash.GetCashBalance(uid), true, fullName, originalSellValue, targetId, (ShipyardConsoleUiKey)args.UiKey, false); // Mono

            _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low,
                $"{ToPrettyString(player):actor} renamed ship from '{oldName}' to '{GetFullName(deed)}' via {ToPrettyString(uid)}");
        }
        else
        {
            ConsolePopup(player, "Failed to rename ship.");
            PlayDenySound(player, uid, component);
        }
    }

    public void OnUnassignDeedMessage(EntityUid uid, ShipyardConsoleComponent component, ShipyardConsoleUnassignDeedMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (component.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (TryComp<ShipyardVoucherComponent>(targetId, out var renameVoucher) &&
            renameVoucher.OwnerUserId is { } renameOwnerId &&
            (!TryComp<Robust.Shared.Player.ActorComponent>(player, out var renameActor) ||
             renameActor.PlayerSession.UserId.UserId != renameOwnerId))
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-idcard"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (!TryComp<ShuttleDeedComponent>(targetId, out var deed) || deed.ShuttleUid == null)
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-deed"));
            PlayDenySound(player, uid, component);
            return;
        }

        if (TryComp<ShipyardVoucherComponent>(targetId, out var voucher) && voucher.CanBeUnassigned != true) // Mono: If voucher is not allowed to unassign deeds, fail.
        {
            ConsolePopup(player, Loc.GetString("shipyard-console-no-unassign"));
            PlayDenySound(player, uid, component);
            return;
        } // end mono

        // Check if the player is on cooldown
        var cooldown = EnsureComp<ShipyardUnassignCooldownComponent>(player);
        var currentTime = _timing.CurTime;

        if (currentTime < cooldown.NextUnassignTime)
        {
            // Calculate remaining time
            var timeRemaining = cooldown.NextUnassignTime - currentTime;
            var minutesRemaining = Math.Ceiling(timeRemaining.TotalMinutes);

            // Display cooldown message
            var cooldownMessage = Loc.GetString(
                "shipyard-console-unassign-cooldown",
                ("minutes", minutesRemaining)
            );
            ConsolePopup(player, cooldownMessage);
            PlayDenySound(player, uid, component);
            return;
        }

        // Get the name of the ship before we remove the component
        var shipName = GetFullName(deed);

        // Remove the deed component from the ID card
        RemComp<ShuttleDeedComponent>(targetId);

        // Set the cooldown
        cooldown.NextUnassignTime = currentTime + cooldown.CooldownDuration;

        ConsolePopup(player, Loc.GetString("shipyard-console-deed-unassigned"));
        PlayConfirmSound(player, uid, component);

        // Get the player's balance or use 0 if they don't have a bank account
        int balance = 0;
        if (TryComp<BankAccountComponent>(player, out var bank))
            balance = bank.Balance;

        // Update the UI
        RefreshState(uid, balance, _cash.GetCashBalance(uid), true, null, 0, targetId, (ShipyardConsoleUiKey)args.UiKey, false); // Mono

        _adminLogger.Add(LogType.ShipYardUsage, LogImpact.Low,
            $"{ToPrettyString(player):actor} unassigned deed for ship '{shipName}' from {ToPrettyString(targetId)} via {ToPrettyString(uid)}");
    }
}
