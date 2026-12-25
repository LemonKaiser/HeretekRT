using System.Linq;
using Content.Client._WH40K.Quests;
using Content.Client.UserInterface.Systems.Chat;
using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Dialogue.Components;
using Content.Server._WH40K.Progression;
using Content.Server._WH40K.Quests;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Server.Cuffs;
using Content.Shared._WH40K.CharacterCreation;
using Content.Shared._WH40K.Dialogue;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.Quests;
using Content.Shared.Cuffs.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Movement.Pulling.Systems;
using Robust.Client.UserInterface;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.UnitTesting;
using CuffingAction = Content.Shared.DoAfter.DoAfter;

namespace Content.IntegrationTests.Tests._WH40K;

[TestFixture]
public sealed class SecurityQuestTest
{
    private const string QuestId = "Wh40kAct1SecQ3";

    [TestPrototypes]
    private const string ProtectionPrototype = """
        - type: entity
          id: Wh40kSecurityQuestTestProtection
          components:
          - type: ProtectedGrid
          - type: KoronusGridSafetyProfile
            profile: KoronusFootfallStationProtection
        """;

    [Test]
    public async Task BanditsCanBeCapturedAndQuestTurnedIn()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Destructive = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var quests = entities.System<Wh40kQuestSystem>();
        var dialogues = entities.System<DialogueSystem>();
        var transform = entities.System<SharedTransformSystem>();
        var damage = entities.System<DamageableSystem>();
        var cuffing = entities.System<CuffableSystem>();
        var hands = entities.System<SharedHandsSystem>();
        var pulling = entities.System<PullingSystem>();
        var player = server.PlayerMan.Sessions.Single();
        var client = pair.Client;
        DialogueOpenEvent opened = null;
        DialogueLineData line = null;
        await client.WaitPost(() =>
        {
            client.EntMan.EntityNetManager.ReceivedSystemMessage += (_, message) =>
            {
                switch (message)
                {
                    case DialogueOpenEvent ev:
                        opened = ev;
                        line = ev.Line;
                        break;
                    case DialogueLineUpdateEvent ev:
                        line = ev.Line;
                        break;
                }
            };
        });
        Task<Wh40kAccountRpgRecord> loadAccount = null;
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CVars.NetPVS, true);
            loadAccount = server.ResolveDependency<Wh40kAccountRpgManager>().LoadForExistingPreferencesAsync(
                player.UserId, Wh40kPlayerProgressSnapshot.LegacyCompleted, default);
        });
        var map = await pair.LoadTestMap(new("/Maps/_WH40K/Footfall.yml"));
        Assert.That(await loadAccount.WaitAsync(TimeSpan.FromSeconds(15)), Is.Not.Null);
        EntityUid actor = default;
        Task<bool> grant = null;
        await server.WaitAssertion(() =>
        {
            actor = entities.SpawnAttachedTo("MobHuman", new EntityCoordinates(map.Grid, -12.0f, 15.5f));
            var minds = entities.System<SharedMindSystem>();
            var mind = minds.GetMind(player.UserId) ?? minds.CreateMind(player.UserId);
            minds.TransferTo(mind, actor);
            Assert.That(player.AttachedEntity, Is.EqualTo(actor));
            grant = quests.GrantSystemQuestAsync(player.UserId, QuestId);
        });
        await pair.RunTicksSync(10);
        Assert.That(await grant.WaitAsync(TimeSpan.FromSeconds(15)), Is.True);
        EntityUid[] bandits = [];
        NetEntity[] banditNetIds = [];
        MapCoordinates nearestBanditPosition = default;
        EntityUid leader = default;
        NetEntity leaderNet = default;
        await server.WaitAssertion(() =>
        {
            bandits = entities.AllEntities<Wh40kQuestSpawnedComponent>()
                .Where(entity => entity.Comp.User == player.UserId &&
                    entities.TryGetComponent<Wh40kQuestPrivateCombatComponent>(entity, out var combat) && combat.ConvoyGroup)
                .Select(entity => entity.Owner).ToArray();
            Assert.That(bandits, Has.Length.EqualTo(3));
            banditNetIds = bandits.Select(uid => entities.GetNetEntity(uid)).ToArray();
            var actorPosition = transform.GetWorldPosition(actor);
            nearestBanditPosition = bandits.Select(uid => transform.ToMapCoordinates(entities.GetComponent<TransformComponent>(uid).Coordinates))
                .MinBy(position => (position.Position - actorPosition).LengthSquared());
            leader = bandits.Single(uid => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "MobWH40KStoryBanditLeader");
            leaderNet = entities.GetNetEntity(leader);
            Assert.That(dialogues.IsInDialogue(player), Is.False);
            Assert.That(bandits.Select(uid => entities.GetComponent<HumanoidAppearanceComponent>(uid).Age), Is.Unique);

            var inventory = entities.System<InventorySystem>();
            var uniforms = bandits.Select(uid =>
            {
                Assert.That(inventory.TryGetSlotEntity(uid, "jumpsuit", out var uniform), Is.True);
                return entities.GetComponent<MetaDataComponent>(uniform.Value).EntityPrototype!.ID;
            }).ToArray();
            Assert.That(uniforms, Is.Unique);

            EntProtoId protectionId = "Wh40kSecurityQuestTestProtection";
            var prototype = server.ResolveDependency<IPrototypeManager>().Index(protectionId);
            entities.AddComponents(map.Grid, prototype);
            var safety = entities.System<KoronusSafetyPolicySystem>();
            Assert.That(safety.IsProtectedFromNpcCombat(actor), Is.True);

            var unownedBandit = entities.SpawnAttachedTo("MobWH40KStoryBanditLeader", new EntityCoordinates(map.Grid, -8.5f, 16.5f));
            Assert.That(safety.ShouldBlockNpcTargeting(unownedBandit, actor), Is.True);
            Assert.That(safety.ShouldBlockNpcTargeting(bandits[0], actor), Is.False);
            entities.System<KoronusSafetyHazardCleanupSystem>().CleanupHostileNpcs();
            Assert.That(entities.IsQueuedForDeletion(unownedBandit), Is.True);
            Assert.That(bandits.Any(entities.IsQueuedForDeletion), Is.False, "Footfall queued the player's quest bandits for deletion.");
        });
        await pair.RunSeconds(1.5f);
        await pair.Client.WaitAssertion(() =>
        {
            var questClient = client.EntMan.System<Wh40kQuestClientSystem>();
            Assert.That(questClient.Guidances, Has.Count.EqualTo(1));
            var guidance = questClient.Guidances.Single();
            Assert.That(guidance.Markers.Select(marker => marker.Entity), Is.EquivalentTo(banditNetIds));
            Assert.That(questClient.TryGuidancePosition(guidance, out var position), Is.True);
            Assert.That(position.MapId, Is.EqualTo(nearestBanditPosition.MapId));
            Assert.That((position.Position - nearestBanditPosition.Position).Length(), Is.LessThan(0.05f));

            foreach (var id in banditNetIds)
            {
                var clientEntities = pair.Client.EntMan;
                Assert.That(clientEntities.TryGetEntity(id, out var bandit), Is.True, $"Bandit {id} is missing on the client.");
                Assert.That(clientEntities.GetComponent<MetaDataComponent>(bandit.Value).Flags.HasFlag(MetaDataFlags.Detached), Is.False);
            }
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(dialogues.IsInDialogue(player), Is.False);
            var location = entities.GetComponent<TransformComponent>(leader).Coordinates;
            transform.SetCoordinates(actor, location.Offset(new(-3.75f, 0)));
        });
        await pair.RunSeconds(0.25f);
        await server.WaitAssertion(() =>
        {
            Assert.That(dialogues.IsInDialogue(player), Is.True);
            Assert.That(entities.HasComponent<DialogueInputLockComponent>(actor), Is.True);
            Assert.That(entities.System<ActionBlockerSystem>().CanMove(actor), Is.False);
            var expected = Angle.FromWorldVec(transform.GetWorldPosition(actor) - transform.GetWorldPosition(leader));
            Assert.That(Math.Abs(Angle.ShortestDistance(transform.GetWorldRotation(leader), expected).Theta), Is.LessThan(0.3));
        });
        await client.WaitAssertion(() =>
        {
            Assert.That(opened, Is.Not.Null);
            Assert.That(opened.Target, Is.EqualTo(leaderNet));
            Assert.That(line.SceneState.ShowWindow, Is.False);
        });

        await pair.RunSeconds(7.25f);
        await server.WaitAssertion(() =>
        {
            var distance = (transform.GetWorldPosition(leader) - transform.GetWorldPosition(actor)).Length();
            Assert.That(distance, Is.LessThan(1.7f));
            Assert.That(entities.HasComponent<DialogueMovementActiveComponent>(leader), Is.False);
            Assert.That(entities.HasComponent<DialogueInputLockComponent>(actor), Is.True);
        });
        await client.WaitAssertion(() =>
        {
            Assert.That(line.SceneState.ShowWindow, Is.True);
            Assert.That(line.Text.Text.Id, Is.EqualTo("wh40k-act1-bandit-talk-01"));
            var chat = client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
            Assert.That(chat.History.Any(entry => entry.Msg.SenderEntity == leaderNet && entry.Msg.Channel == ChatChannel.Local), Is.True);
        });

        async Task AdvanceDialogueAsync()
        {
            await client.WaitPost(() => client.EntMan.EntityNetManager.SendSystemNetworkMessage(
                new DialogueAdvanceRequestEvent(opened.SessionId, revision: line.Revision)));
            await pair.RunTicksSync(5);
        }

        await AdvanceDialogueAsync();
        await AdvanceDialogueAsync();
        await client.WaitAssertion(() =>
        {
            Assert.That(line.Choices.Any(choice => choice.ChoiceIndex == 1), Is.True);
            client.EntMan.EntityNetManager.SendSystemNetworkMessage(new DialogueChoiceRequestEvent(opened.SessionId, 1, line.Revision));
        });
        await pair.RunTicksSync(5);
        await AdvanceDialogueAsync();

        EntityUid[] cuffs = [];
        await server.WaitAssertion(() =>
        {
            Assert.That(dialogues.IsInDialogue(player), Is.False);
            Assert.That(entities.HasComponent<DialogueInputLockComponent>(actor), Is.False);
            Assert.That(bandits.All(uid => entities.GetComponent<Wh40kQuestPrivateCombatComponent>(uid).Engaged));
            var strike = new DamageSpecifier();
            strike.DamageDict.Add("Blunt", 40);
            foreach (var bandit in bandits)
            {
                var location = entities.GetComponent<TransformComponent>(bandit).Coordinates;
                transform.SetCoordinates(actor, location.Offset(new(0, 0.85f)));
                damage.TryChangeDamage(bandit, strike, ignoreResistances: true, origin: actor);
                Assert.That(entities.GetComponent<Wh40kQuestPrivateCombatComponent>(bandit).Surrendered, Is.True);
            }

            cuffs = entities.AllEntities<Wh40kQuestLoanComponent>()
                .Where(loan => loan.Comp.Borrower == actor && loan.Comp.Definition.Use == Wh40kQuestLoanUse.Cuff)
                .Select(loan => loan.Owner).ToArray();
            Assert.That(cuffs, Has.Length.EqualTo(3));
        });

        for (var index = 0; index < bandits.Length; index++)
        {
            var bandit = bandits[index];
            var cuff = cuffs[index];
            CuffingAction fastening = null;
            await server.WaitAssertion(() =>
            {
                var location = entities.GetComponent<TransformComponent>(bandit).Coordinates;
                transform.SetCoordinates(actor, location.Offset(new(0, 0.85f)));
                if (!hands.IsHolding(actor, cuff, out _))
                    Assert.That(hands.TryPickupAnyHand(actor, cuff), Is.True);
            });
            await pair.RunTicksSync(2);
            await server.WaitAssertion(() =>
            {
                Assert.That(cuffing.TryCuffing(actor, bandit, cuff), Is.True);
                fastening = entities.GetComponent<DoAfterComponent>(actor).DoAfters.Values
                    .SingleOrDefault(action => action.Args.Target == bandit && action.Args.Used == cuff);
                Assert.That(fastening, Is.Not.Null, "The cuffing action did not start.");
            });
            await pair.RunSeconds(4.5f);
            await server.WaitAssertion(() =>
            {
                Assert.That(fastening.Completed, Is.True, $"Cuffing action cancelled: {fastening.Cancelled}.");
                Assert.That(cuffing.IsCuffed((bandit, entities.GetComponent<CuffableComponent>(bandit))), Is.True);
            });
        }

        await server.WaitAssertion(() =>
        {
            var dropOff = entities.EntityQuery<Wh40kQuestAnchorComponent, TransformComponent>()
                .Single(pair => pair.Item1.Id == "FootfallSecQ3Dropoff").Item2.Coordinates;
            transform.SetCoordinates(actor, dropOff);
            transform.SetCoordinates(bandits[0], dropOff.Offset(new(0, -0.75f)));
            Assert.That(pulling.TryStartPull(actor, bandits[0]), Is.True);
        });
        await pair.RunSeconds(2);

        NetEntity issuerNet = default;
        MapCoordinates issuerPosition = default;
        await server.WaitAssertion(() =>
        {
            var issuer = entities.AllEntities<Wh40kNpcIdentityComponent>()
                .Single(entity => entity.Comp.Anchor.Id == "FootfallLucanRho");
            issuerNet = entities.GetNetEntity(issuer);
            issuerPosition = transform.ToMapCoordinates(entities.GetComponent<TransformComponent>(issuer).Coordinates);
        });
        await client.WaitAssertion(() =>
        {
            var questClient = client.EntMan.System<Wh40kQuestClientSystem>();
            Assert.That(questClient.Guidances, Has.Count.EqualTo(1));
            var guidance = questClient.Guidances.Single();
            Assert.That(guidance.Markers.Single().Entity, Is.EqualTo(issuerNet));
            Assert.That(questClient.TryGuidancePosition(guidance, out var position), Is.True);
            Assert.That(position.MapId, Is.EqualTo(issuerPosition.MapId));
            Assert.That((position.Position - issuerPosition.Position).Length(), Is.LessThan(0.05f));
        });

        Task<bool> turnIn = null;
        await server.WaitAssertion(() =>
        {
            var issuer = entities.AllEntities<Wh40kNpcIdentityComponent>()
                .Single(entity => entity.Comp.Anchor.Id == "FootfallLucanRho");
            Assert.That(quests.CanTurnIn(player.UserId, issuer.Owner, QuestId), Is.True);
            var location = entities.GetComponent<TransformComponent>(issuer).Coordinates;
            transform.SetCoordinates(actor, location.Offset(new(0, -0.75f)));
            turnIn = quests.TurnInAsync(player.UserId, actor, issuer.Owner, QuestId);
        });
        await pair.RunTicksSync(6);
        Assert.That(await turnIn.WaitAsync(TimeSpan.FromSeconds(15)), Is.True);

        Task<Wh40kQuestAdminSnapshot> status = null;
        await server.WaitPost(() => status = quests.GetAdminStatusAsync(player.UserId, QuestId));
        var completed = (await status).Attempts.Single();
        Assert.That(completed.Status, Is.EqualTo(Wh40kQuestStatus.Completed));
        Assert.That(completed.Progress["capture"], Is.EqualTo(3));
        Assert.That(completed.PendingAwards, Is.Empty);

        await pair.CleanReturnAsync();
    }
}
