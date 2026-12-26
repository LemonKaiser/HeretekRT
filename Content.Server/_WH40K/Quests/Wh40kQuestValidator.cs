using System.Linq;
using Content.Server._WH40K.Progression;
using Content.Server.Body.Components;
using Content.Server.Fluids.Components;
using Content.Server.Forensics;
using Content.Server.Light.Components;
using Content.Server.Medical.Components;
using Content.Shared._WH40K.Quests;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Fluids;
using Content.Shared.Fluids.Components;
using Content.Shared.Item;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

internal static class Wh40kQuestValidator
{
    public static string? Validate(Wh40kQuestPrototype quest, IPrototypeManager prototypes, IComponentFactory components)
    {
        if (quest.Version < 1 || string.IsNullOrWhiteSpace(quest.Issuer) || quest.Stages.Count == 0 ||
            string.IsNullOrWhiteSpace(quest.Title.Id) || string.IsNullOrWhiteSpace(quest.Summary.Id) ||
            !Unique(quest.Stages.Select(stage => stage.Id)) || !Unique(quest.Rewards.Select(reward => reward.Id)) ||
            !Unique(quest.TurnIn.Receivers) || !Unique(quest.Loans.Select(loan => loan.Id)))
            return "missing metadata or duplicate IDs";

        if (quest.Team is { MinimumMembers: < 1 or > Wh40kPartyManager.MaximumMembers })
            return "invalid team size";

        if (quest.Timer is { } timer && (timer.DurationSeconds <= 0 || timer.DisconnectTimeoutSeconds <= 0 ||
            quest.Timeout == null ||
            timer.StartAtStage is { } start && quest.Stages.All(stage => stage.Id != start)))
            return "invalid timer or missing timeout outcome";

        if (quest.Timer == null && quest.Timeout != null ||
            quest.FailOn.Any(failure => string.IsNullOrWhiteSpace(failure.Target) ||
                quest.Stages.All(stage => stage.Spawns.All(spawn => spawn.Target != failure.Target))) ||
            quest.FailOn.Append(quest.Timeout).Any(failure => failure != null &&
                (string.IsNullOrWhiteSpace(failure.Outcome) || failure.ReplacementLimit < 0 || failure.RetryAfterSeconds < 0)))
            return "invalid failure rule";

        var objectives = quest.Stages.SelectMany(stage => stage.Objectives).ToArray();
        if (quest.AutoComplete && objectives.Any(goal => goal.Type is Wh40kQuestObjectiveType.Deliver or Wh40kQuestObjectiveType.DeliverDynamicItems))
            return "automatic completion cannot consume a delivery";

        if (quest.Loans.Any(loan => loan.Use == Wh40kQuestLoanUse.Interact || !ValidLoan(loan, objectives)))
            return "invalid attempt-wide loan";

        if (quest.Rewards.Any(reward => reward.Amount <= 0 || reward.Id.Length > 64 ||
            reward.Type switch
            {
                Wh40kQuestRewardType.Experience or Wh40kQuestRewardType.Currency => reward.Prototype != null,
                Wh40kQuestRewardType.Item => reward.Amount > 64 || reward.Prototype is not { } item || !prototypes.HasIndex(item),
                _ => true,
            }))
            return "invalid reward";

        foreach (var stage in quest.Stages)
        {
            if (stage.Objectives.Count == 0 || !Unique(stage.Objectives.Select(goal => goal.Id)) ||
                !Unique(stage.Spawns.Select(spawn => spawn.Id)) || !Unique(stage.Spawns.Select(spawn => spawn.Target)) ||
                !Unique(stage.Loans.Concat(quest.Loans).Select(loan => loan.Id)))
                return $"missing objectives or duplicate IDs in stage {stage.Id}";

            if (stage.Spawns.Any(spawn => spawn.Count is < 1 or > 32 || !prototypes.HasIndex(spawn.Prototype) ||
                spawn.Prototypes.Any(proto => !prototypes.HasIndex(proto)) ||
                spawn.HideRealPrototype is { } hideReal && !prototypes.HasIndex(hideReal) ||
                spawn.HideRealPrototypes.Any(p => !prototypes.HasIndex(p)) ||
                spawn.CompanionFurniture is { } companion && !prototypes.HasIndex(companion) ||
                string.IsNullOrWhiteSpace(spawn.AnchorGroup) || !spawn.SupportSpawn && stage.Objectives.Count(goal => goal.Target == spawn.Target) != 1 ||
                spawn.Outline != Wh40kQuestOutline.None && spawn.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                spawn.VisibleToBystanders && (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly || !HasPullable(spawn)) ||
                spawn.ScatterOnFloor && !spawn.ServerEntity ||
                spawn.ServerEntity && spawn.Outline == Wh40kQuestOutline.Always ||
                spawn.Visibility == Wh40kQuestVisibility.OwnerOnly && !spawn.ServerEntity && stage.Objectives.Any(goal =>
                    goal.Target == spawn.Target && goal.Type != Wh40kQuestObjectiveType.Interact) ||
                HasPrivateCombat(spawn) && (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                    stage.Objectives.All(goal => goal.Target != spawn.Target ||
                        goal.Type is not (Wh40kQuestObjectiveType.Defeat or Wh40kQuestObjectiveType.Capture))) ||
                HasPatient(spawn) && (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                    stage.Objectives.All(goal => goal.Target != spawn.Target || goal.Type != Wh40kQuestObjectiveType.Heal)) ||
                HasSurgeryPatient(spawn) && (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                    stage.Objectives.All(goal => goal.Target != spawn.Target || goal.Type != Wh40kQuestObjectiveType.Surgery)) ||
                HasFaultyConduit(spawn) && (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                    stage.Objectives.All(goal => goal.Target != spawn.Target || goal.Type != Wh40kQuestObjectiveType.RepairConduit)) ||
                stage.Objectives.Any(goal => goal.Target == spawn.Target && goal.Type == Wh40kQuestObjectiveType.HaulToPallet) &&
                    (!spawn.ServerEntity || spawn.Visibility != Wh40kQuestVisibility.OwnerOnly)))
                return $"invalid spawn in stage {stage.Id}";

            if (stage.Loans.Any(loan => !ValidLoan(loan, stage.Objectives)))
                return $"invalid loan in stage {stage.Id}";

            foreach (var goal in stage.Objectives)
            {
                if (goal.Count < 1 || goal.CountStep < 1 ||
                    (goal.MinCount != null || goal.MaxCount != null) && (goal.MinCount is not { } minC || goal.MaxCount is not { } maxC || minC < 1 || maxC < minC) ||
                    !float.IsFinite(goal.DurationSeconds) || goal.DurationSeconds < 0 ||
                    string.IsNullOrWhiteSpace(goal.Text.Id) || goal.RequiredLoan is { } loan &&
                    stage.Loans.All(value => value.Id != loan || (goal.Type, value.Use) is not
                        ((Wh40kQuestObjectiveType.Interact, Wh40kQuestLoanUse.Interact) or
                         (Wh40kQuestObjectiveType.Interact, Wh40kQuestLoanUse.DeliverParcel) or
                         (Wh40kQuestObjectiveType.CollectTrash, Wh40kQuestLoanUse.CollectTrash))))
                    return $"invalid objective {stage.Id}/{goal.Id}";

                var target = !string.IsNullOrWhiteSpace(goal.Target);
                var spawn = stage.Spawns.Find(value => value.Target == goal.Target);
                var item = goal.Prototype is { } prototype && prototypes.HasIndex(prototype);
                var valid = goal.Type switch
                {
                    Wh40kQuestObjectiveType.Interact => target && (goal.MaxCount ?? goal.Count) <= (spawn?.Count ?? 1),
                    Wh40kQuestObjectiveType.CollectTrash => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        goal.RequiredLoan != null && (goal.MaxCount ?? goal.Count) <= spawn.Count &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<ItemComponent>(out _, components) &&
                        spawn.Prototypes.All(proto => prototypes.Index(proto).TryGetComponent<ItemComponent>(out _, components)),
                    Wh40kQuestObjectiveType.ReachArea => target && spawn == null && goal.Count == 1,
                    Wh40kQuestObjectiveType.TalkTo => target && spawn == null && goal.Count == 1,
                    Wh40kQuestObjectiveType.StoryObjective => target && spawn == null && goal.Count == 1,
                    Wh40kQuestObjectiveType.ForensicScan => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        goal.Count <= spawn.Count &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<ForensicsComponent>(out _, components),
                    Wh40kQuestObjectiveType.Defeat => spawn != null
                        ? goal.Count <= spawn.Count && (spawn.Visibility == Wh40kQuestVisibility.Shared ||
                            spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } && HasPrivateCombat(spawn))
                        : item,
                    Wh40kQuestObjectiveType.Capture => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        HasPrivateCombat(spawn) && HasCuffable(spawn) && HasPullable(spawn) &&
                        !string.IsNullOrWhiteSpace(goal.CaptureDestination) && goal.CaptureDestination != goal.Target &&
                        goal.Count <= spawn.Count,
                    Wh40kQuestObjectiveType.Heal => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        HasPatient(spawn) && goal.Count <= spawn.Count &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<DamageableComponent>(out _, components) &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<BloodstreamComponent>(out _, components),
                    Wh40kQuestObjectiveType.Surgery => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        HasSurgeryPatient(spawn) && goal.Count <= spawn.Count,
                    Wh40kQuestObjectiveType.DeliverReagent => !string.IsNullOrWhiteSpace(goal.Reagent) &&
                        goal.Count >= 1 && goal.ReagentAmount >= 1 &&
                        prototypes.HasIndex<ReagentPrototype>(goal.Reagent),
                    Wh40kQuestObjectiveType.CraftDeliver => !string.IsNullOrWhiteSpace(goal.Target) && goal.Count >= 1 &&
                        (item || goal.AcceptedPrototypes.Count > 0 && goal.AcceptedPrototypes.All(p => prototypes.HasIndex(p))),
                    Wh40kQuestObjectiveType.RepairConduit => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        HasFaultyConduit(spawn) && goal.Count <= spawn.Count,
                    Wh40kQuestObjectiveType.Deliver => item && stage == quest.Stages[^1],
                    Wh40kQuestObjectiveType.DeliverDynamicItems => stage == quest.Stages[^1] &&
                        goal.DynamicPickCount >= 1 && goal.DynamicPool.Count >= goal.DynamicPickCount &&
                        goal.DynamicPool.All(e => prototypes.HasIndex(e.Prototype) && !string.IsNullOrWhiteSpace(e.Text.Id) && e.MinCount >= 1 && e.MaxCount >= e.MinCount),
                    Wh40kQuestObjectiveType.SellCargoValue => goal.Count >= 1,
                    Wh40kQuestObjectiveType.HealDamageTotal => goal.Count >= 1,
                    Wh40kQuestObjectiveType.DefeatHostileMonsters => goal.Count >= 1,
                    Wh40kQuestObjectiveType.Dispose => spawn != null && (goal.MaxCount ?? goal.Count) <= spawn.Count &&
                        (spawn.ServerEntity || spawn.Visibility == Wh40kQuestVisibility.Shared) &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<ItemComponent>(out _, components),
                    Wh40kQuestObjectiveType.Mop => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        goal.Count <= spawn.Count &&
                        prototypes.Index(spawn.Prototype).TryGetComponent<PuddleComponent>(out var puddle, components) && puddle.Isolated,
                    Wh40kQuestObjectiveType.HaulToPallet => spawn is { ServerEntity: true, Visibility: Wh40kQuestVisibility.OwnerOnly } &&
                        goal.Count <= spawn.Count && HasPullable(spawn),
                    Wh40kQuestObjectiveType.DungeonBossDefeated => !string.IsNullOrWhiteSpace(goal.Dungeon) &&
                        (goal.Credit != Wh40kQuestCredit.PartyParticipants || quest.Team != null),
                    _ => false,
                };
                if (!valid)
                    return $"invalid target for {stage.Id}/{goal.Id}";
            }
        }

        bool HasPrivateCombat(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<Wh40kQuestPrivateCombatComponent>(out _, components);
        bool HasCuffable(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<CuffableComponent>(out _, components);
        bool HasPullable(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<PullableComponent>(out _, components);
        bool HasPatient(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<Wh40kQuestPatientComponent>(out _, components);
        bool HasSurgeryPatient(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<Wh40kQuestSurgeryPatientComponent>(out _, components);
        bool HasFaultyConduit(Wh40kQuestSpawn spawn) =>
            prototypes.Index(spawn.Prototype).TryGetComponent<Wh40kQuestFaultyConduitComponent>(out _, components);

        bool ValidLoan(Wh40kQuestLoan loan, IEnumerable<Wh40kQuestObjective> goals)
        {
            if (!prototypes.TryIndex(loan.Prototype, out var item) ||
                !item.TryGetComponent<ItemComponent>(out _, components) ||
                loan.Use is not (Wh40kQuestLoanUse.Utility or Wh40kQuestLoanUse.CollectTrash) &&
                    !item.TryGetComponent<LightReplacerComponent>(out _, components) &&
                    !item.TryGetComponent<SprayComponent>(out _, components) && (item.TryGetComponent<StackComponent>(out _, components) ||
                    item.TryGetComponent<ContainerManagerComponent>(out _, components)) ||
                loan.UseArea != null && string.IsNullOrWhiteSpace(loan.UseArea))
                return false;

            return loan.Use switch
            {
                Wh40kQuestLoanUse.Interact => (loan.UseArea != null || loan.AllowStorage) && goals.Any(goal => goal.RequiredLoan == loan.Id),
                Wh40kQuestLoanUse.CollectTrash => loan.AllowStorage &&
                    item.TryGetComponent<StorageComponent>(out _, components) && goals.Any(goal =>
                        goal.Type == Wh40kQuestObjectiveType.CollectTrash && goal.RequiredLoan == loan.Id),
                Wh40kQuestLoanUse.Cuff => item.TryGetComponent<HandcuffComponent>(out _, components) &&
                    !string.IsNullOrWhiteSpace(loan.Target) && goals.Any(goal =>
                        goal.Type == Wh40kQuestObjectiveType.Capture && goal.Target == loan.Target),
                Wh40kQuestLoanUse.Heal => item.TryGetComponent<HealingComponent>(out _, components) &&
                    !string.IsNullOrWhiteSpace(loan.Target) && goals.Any(goal =>
                        goal.Type == Wh40kQuestObjectiveType.Heal && goal.Target == loan.Target),
                Wh40kQuestLoanUse.Mop => item.TryGetComponent<AbsorbentComponent>(out _, components) &&
                    !string.IsNullOrWhiteSpace(loan.Target) && goals.Any(goal =>
                        goal.Type == Wh40kQuestObjectiveType.Mop && goal.Target == loan.Target),
                Wh40kQuestLoanUse.Melee => item.TryGetComponent<MeleeWeaponComponent>(out _, components) &&
                    !string.IsNullOrWhiteSpace(loan.Target) && goals.Any(goal =>
                        goal.Type is Wh40kQuestObjectiveType.Capture or Wh40kQuestObjectiveType.Defeat && goal.Target == loan.Target),
                Wh40kQuestLoanUse.DeliverParcel => !string.IsNullOrWhiteSpace(loan.Target) &&
                    goals.Any(goal => goal.Type == Wh40kQuestObjectiveType.Interact && goal.Target == loan.Target) &&
                    (loan.DeliveryDialogue == null || prototypes.HasIndex(loan.DeliveryDialogue.Value)),
                Wh40kQuestLoanUse.Utility => loan.AllowStorage,
                _ => false,
            };
        }

        return Visit(quest, prototypes, new(), new()) ? null : "missing or cyclic prerequisites";
    }

    private static bool Unique(IEnumerable<string> ids)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return ids.All(id => !string.IsNullOrWhiteSpace(id) && seen.Add(id));
    }

    private static bool Visit(Wh40kQuestPrototype quest, IPrototypeManager prototypes, HashSet<string> path,
        HashSet<string> complete)
    {
        if (complete.Contains(quest.ID))
            return true;
        if (!path.Add(quest.ID) || quest.RequiresCompleted.Any(id =>
            !prototypes.TryIndex(id, out var previous) || !Visit(previous, prototypes, path, complete)))
            return false;

        path.Remove(quest.ID);
        complete.Add(quest.ID);
        return true;
    }
}
