using Content.Server.Administration.Logs;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Medical.Components;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Server._WH40K.Progression;
using Content.Server._WH40K.Quests;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Body.Systems; // Shitmed Change
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Audio;

// Shitmed Change
using Content.Shared._Shitmed.Targeting;
using Content.Shared._WH40K.Synthetics;
using Content.Shared._WH40K.Quests;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;
using System.Linq;

namespace Content.Server.Medical;

public sealed partial class HealingSystem : EntitySystem
{
    private static readonly ProtoId<DamageContainerPrototype> BiologicalDamage = "Biological";
    private static readonly ProtoId<DamageTypePrototype> BloodlossDamage = "Bloodloss";

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedTargetingSystem _targetingSystem = default!; // Shitmed Change
    [Dependency] private BloodstreamSystem _bloodstreamSystem = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private _Mono.Armor.ArmorTraumaSystem _armorTrauma = default!; // Mono
    [Dependency] private StackSystem _stacks = default!;
    [Dependency] private SharedInteractionSystem _interactionSystem = default!;
    [Dependency] private MobThresholdSystem _mobThresholdSystem = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainerSystem = default!;
    [Dependency] private SharedBodySystem _bodySystem = default!; // Shitmed Change

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HealingComponent, UseInHandEvent>(OnHealingUse);
        SubscribeLocalEvent<HealingComponent, AfterInteractEvent>(OnHealingAfterInteract);
        SubscribeLocalEvent<DamageableComponent, HealingDoAfterEvent>(OnDoAfter);
    }

    private void OnDoAfter(Entity<DamageableComponent> entity, ref HealingDoAfterEvent args)
    {
        var dontRepeat = false;

        if (!TryComp(args.Used, out HealingComponent? healing))
            return;

        if (!Wh40kQuestLoanUseAttemptEvent.Check(EntityManager, args.Used.Value, args.User, entity.Owner, Wh40kQuestLoanUse.Heal))
            return;

        if (args.Handled || args.Cancelled)
            return;

        if (!CanUseTreatment(entity, healing, out var bloodOnly) ||
            bloodOnly && !NeedsBloodTreatment(entity, healing))
            return;

        var classModifier = new Wh40kClassHealingAttemptEvent(args.Used.Value, entity.Owner, completing: true);
        RaiseLocalEvent(args.User, classModifier);

        var treatedBlood = false;

        // Heal some bloodloss damage.
        if (healing.BloodlossModifier != 0)
        {
            if (!TryComp<BloodstreamComponent>(entity.Owner, out var bloodstream))
                return;
            var bleedBefore = bloodstream.BleedAmount;
            var isBleeding = bleedBefore > 0;
            _bloodstreamSystem.TryModifyBleedAmount(
                entity.Owner,
                healing.BloodlossModifier * classModifier.BloodlossMultiplier);
            if (bloodstream.BleedAmount < bleedBefore)
                treatedBlood = true;
            if (isBleeding != bloodstream.BleedAmount > 0)
            {
                if (entity.Owner == args.User)
                    _popupSystem.PopupEntity(Loc.GetString("medical-item-stop-bleeding-self"), entity, args.User);
                else
                    _popupSystem.PopupEntity(Loc.GetString("medical-item-stop-bleeding", ("target", Identity.Entity(entity.Owner, EntityManager))), entity, args.User);
            }
        }

        // Restores missing blood
        if (healing.ModifyBloodLevel != 0)
        {
            var bloodBefore = TryComp<BloodstreamComponent>(entity.Owner, out var bloodComp)
                ? _bloodstreamSystem.GetBloodLevelPercentage(entity.Owner, bloodComp)
                : 0f;
            _bloodstreamSystem.TryModifyBloodLevel(
                entity.Owner,
                healing.ModifyBloodLevel * classModifier.HealingMultiplier);
            if (bloodComp != null && _bloodstreamSystem.GetBloodLevelPercentage(entity.Owner, bloodComp) > bloodBefore)
                treatedBlood = true;
        }

        var treatmentDamage = healing.Damage;
        if (bloodOnly)
        {
            treatmentDamage = new DamageSpecifier();
            if (healing.Damage.DamageDict.TryGetValue(BloodlossDamage, out var bloodloss))
                treatmentDamage.DamageDict.Add(BloodlossDamage, bloodloss);
        }

        var healed = _damageable.TryChangeDamage(
            entity.Owner,
            treatmentDamage * classModifier.HealingMultiplier,
            true,
            origin: args.User,
            canSever: false); // Shitmed Change

        if (healed == null && !treatedBlood && healing.BloodlossModifier != 0)
            return;

        var total = healed?.GetTotal() ?? FixedPoint2.Zero;

        // Re-verify that we can heal the damage.

        if (TryComp<StackComponent>(args.Used.Value, out var stackComp))
        {
            _stacks.Use(args.Used.Value, 1, stackComp);

            if (_stacks.GetCount(args.Used.Value, stackComp) <= 0)
                dontRepeat = true;
        }
        else
        {
            QueueDel(args.Used.Value);
            dontRepeat = true;
        }

        if (entity.Owner != args.User)
        {
            _adminLogger.Add(LogType.Healed,
                $"{ToPrettyString(args.User):user} healed {ToPrettyString(entity.Owner):target} for {total:damage} damage");
        }
        else
        {
            _adminLogger.Add(LogType.Healed,
                $"{ToPrettyString(args.User):user} healed themselves for {total:damage} damage");
        }

        if (IsPrivateQuestTreatment(args.Used.Value, entity.Owner))
            _audio.PlayEntity(healing.HealingEndSound, args.User, entity.Owner);
        else
            _audio.PlayPvs(healing.HealingEndSound, entity.Owner);

        // Logic to determine the whether or not to repeat the healing action
        args.Repeat = bloodOnly
            ? !dontRepeat && NeedsBloodTreatment(entity, healing)
            : !dontRepeat && (HasDamage(entity.Comp, healing) || IsPartDamaged(args.User, entity) ||
                healing.BloodlossModifier < 0 && TryComp<BloodstreamComponent>(entity.Owner, out var repeatBleed) && repeatBleed.BleedAmount > 0 ||
                healing.ModifyBloodLevel > 0 && TryComp<BloodstreamComponent>(entity.Owner, out var repeatBlood) &&
                _bloodstreamSystem.GetBloodLevelPercentage(entity.Owner, repeatBlood) < 1f); // Shitmed Change
        if (!args.Repeat && !dontRepeat)
            _popupSystem.PopupEntity(Loc.GetString("medical-item-finished-using", ("item", args.Used)), entity.Owner, args.User);
        args.Handled = true;

        if (entity.Owner != args.User && (total != FixedPoint2.Zero || treatedBlood))
        {
            RaiseLocalEvent(new Wh40kQuestPatientTreatedEvent(args.User, entity.Owner));
        }

        if (entity.Owner != args.User && total != FixedPoint2.Zero)
        {
            RaiseLocalEvent(new Wh40kUsefulHealingCompletedEvent(
                args.User,
                entity.Owner,
                MathF.Abs(total.Float())));
        }
    }

    private bool CanUseTreatment(Entity<DamageableComponent> target, HealingComponent healing, out bool bloodOnly)
    {
        bloodOnly = false;
        if (healing.DamageContainers is not { } containers ||
            target.Comp.DamageContainerID is not { } container || containers.Contains(container))
            return true;

        bloodOnly = HasComp<Wh40kCyberneticChassisDamageComponent>(target) &&
                    containers.Contains(BiologicalDamage) && (healing.BloodlossModifier < 0 || healing.ModifyBloodLevel > 0);
        return bloodOnly;
    }

    private bool NeedsBloodTreatment(Entity<DamageableComponent> target, HealingComponent healing)
    {
        if (!TryComp<BloodstreamComponent>(target, out var bloodstream))
            return false;

        return healing.BloodlossModifier < 0 && bloodstream.BleedAmount > 0 ||
               healing.ModifyBloodLevel > 0 && _bloodstreamSystem.GetBloodLevelPercentage(target, bloodstream) < 1f ||
               healing.Damage.DamageDict.GetValueOrDefault(BloodlossDamage) < 0 &&
               target.Comp.Damage.DamageDict.GetValueOrDefault(BloodlossDamage) > 0;
    }

    private bool HasDamage(DamageableComponent component, HealingComponent healing)
    {
        var damageableDict = component.Damage.DamageDict;
        var healingDict = healing.Damage.DamageDict;
        foreach (var type in healingDict)
        {
            if (damageableDict[type.Key].Value > 0)
            {
                return true;
            }
        }

        return false;
    }

    // Shitmed Change Start
    private bool IsPartDamaged(EntityUid user, EntityUid target)
    {
        if (!TryComp(user, out TargetingComponent? targeting))
            return false;

        var (targetType, targetSymmetry) = _bodySystem.ConvertTargetBodyPart(targeting.Target);
        foreach (var part in _bodySystem.GetBodyChildrenOfType(target, targetType, symmetry: targetSymmetry))
            if (TryComp<DamageableComponent>(part.Id, out var damageable)
                && damageable.TotalDamage > part.Component.MinIntegrity)
                return true;

        return false;
    }

    // Shitmed Change End

    private void OnHealingUse(Entity<HealingComponent> entity, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (TryHeal(entity, args.User, args.User, entity.Comp))
            args.Handled = true;
    }

    private void OnHealingAfterInteract(Entity<HealingComponent> entity, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target == null)
            return;

        if (TryHeal(entity, args.User, args.Target.Value, entity.Comp))
            args.Handled = true;
    }

    private bool IsPrivateQuestTreatment(EntityUid item, EntityUid target)
        => HasComp<Wh40kQuestLoanMarkerComponent>(item) || HasComp<Wh40kQuestPatientComponent>(target);

    private bool TryHeal(EntityUid uid, EntityUid user, EntityUid target, HealingComponent component)
    {
        if (!Wh40kQuestLoanUseAttemptEvent.Check(EntityManager, uid, user, target, Wh40kQuestLoanUse.Heal))
            return false;

        if (!TryComp<DamageableComponent>(target, out var targetDamage))
            return false;

        if (!CanUseTreatment((target, targetDamage), component, out var bloodOnly))
            return false;

        if (user != target && !_interactionSystem.InRangeUnobstructed(user, target, popup: true))
            return false;

        if (TryComp<StackComponent>(uid, out var stack) && stack.Count < 1)
            return false;

        var anythingToDo = bloodOnly ? NeedsBloodTreatment((target, targetDamage), component) :
            HasDamage(targetDamage, component) ||
            IsPartDamaged(user, target) || // Shitmed Change
            component.BloodlossModifier < 0
                && TryComp<BloodstreamComponent>(target, out var bleedStream)
                && bleedStream.BleedAmount > 0 ||
            component.ModifyBloodLevel > 0 // Special case if healing item can restore lost blood...
                && TryComp<BloodstreamComponent>(target, out var bloodstream)
                && _solutionContainerSystem.ResolveSolution(target, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var bloodSolution)
                && bloodSolution.Volume < bloodSolution.MaxVolume; // ...and there is lost blood to restore.

        if (!anythingToDo)
        {
            _popupSystem.PopupEntity(Loc.GetString("medical-item-cant-use", ("item", uid)), uid, user);
            return false;
        }

        if (IsPrivateQuestTreatment(uid, target))
            _audio.PlayEntity(component.HealingBeginSound, user, uid);
        else
            _audio.PlayPvs(component.HealingBeginSound, uid);

        var isNotSelf = user != target;

        if (isNotSelf)
        {
            var msg = Loc.GetString("medical-item-popup-target", ("user", Identity.Entity(user, EntityManager)), ("item", uid));
            _popupSystem.PopupEntity(msg, target, target, PopupType.Medium);
        }

        var delay = isNotSelf
            ? component.Delay
            : component.Delay * GetScaledHealingPenalty(user, component);
        var classModifier = new Wh40kClassHealingAttemptEvent(uid, target, completing: false);
        RaiseLocalEvent(user, classModifier);
        delay *= Math.Clamp(classModifier.DelayMultiplier, 0.5f, 1f);

        var doAfterEventArgs =
            new DoAfterArgs(EntityManager, user, delay, new HealingDoAfterEvent(), target, target: target, used: uid)
            {
                // Didn't break on damage as they may be trying to prevent it and
                // not being able to heal your own ticking damage would be frustrating.
                NeedHand = true,
                BreakOnMove = true,
                BreakOnWeightlessMove = false,
            };

        _armorTrauma.ConfigureTreatment(uid, user, doAfterEventArgs); // Mono
        _doAfter.TryStartDoAfter(doAfterEventArgs);
        return true;
    }

    /// <summary>
    /// Scales the self-heal penalty based on the amount of damage taken
    /// </summary>
    /// <param name="uid"></param>
    /// <param name="component"></param>
    /// <returns></returns>
    public float GetScaledHealingPenalty(EntityUid uid, HealingComponent component)
    {
        var output = component.Delay;
        if (!TryComp<MobThresholdsComponent>(uid, out var mobThreshold) ||
            !TryComp<DamageableComponent>(uid, out var damageable))
            return output;
        if (!_mobThresholdSystem.TryGetThresholdForState(uid, MobState.Critical, out var amount, mobThreshold))
            return 1;

        var percentDamage = (float) (damageable.TotalDamage / amount);
        //basically make it scale from 1 to the multiplier.
        var modifier = percentDamage * (component.SelfHealPenaltyMultiplier - 1) + 1;
        return Math.Max(modifier, 1);
    }
}
