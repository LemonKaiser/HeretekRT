wh40k-quest-location-footfall-administration = Footfall, Administration
wh40k-quest-act1-meet-maris-title = First Footing on Footfall
wh40k-quest-act1-meet-maris-summary = Father Declan told you to head to Administration first and check in with Maris Veyra. She keeps the ledger on everyone who wakes from stasis.
wh40k-quest-act1-meet-maris-goal = Speak with Maris Veyra

wh40k-quest-act1-meet-janitor-title = Meet the Janitor
wh40k-quest-act1-meet-janitor-summary = Maris Veyra granted permanent access to the janitor office and sent you to Garren Kell. Go talk to him and see what help he needs on the decks.
wh40k-quest-act1-meet-janitor-location = Footfall, janitor office
wh40k-quest-act1-meet-janitor-receiver = Garren Kell
wh40k-quest-act1-meet-janitor-obj-talk = Speak with Garren Kell

wh40k-story-voucher-aquila-name = personal Aquila shuttle voucher
wh40k-story-voucher-aquila-desc = A single-use Footfall administration shipyard voucher for an Aquila-pattern assault shuttle. Bound to its owner and cannot be sold.
ent-Wh40kStoryStarterShipVoucher = { wh40k-story-voucher-aquila-name }
    .desc = { wh40k-story-voucher-aquila-desc }
    .suffix = WH40K, Story, Personal
wh40k-story-voucher-wrong-owner = This voucher is issued to a different owner. The shipyard console rejected it.
wh40k-story-voucher-personal-examine = The seal reads: valid only for the named bearer.

ent-MobWH40KStoryPrivateMaris = { wh40k-footfall-npc-marisveyra-name }
    .desc = { wh40k-footfall-npc-marisveyra-desc }
    .suffix = WH40K, Story, Private cutscene

wh40k-act1-maris-p1-01 = [action]Maris sets her pen down and looks you over.[/action]
    Father Declan sent word you were coming. At least you can stand on your own feet. Sit, or stay standing. We need to figure out who you are.
wh40k-act1-maris-p1-02 = The stasis ledger for your pod is completely blank. Tell me in your own words: who are you, how did you reach Footfall, and how did you end up in the lower cell?
wh40k-act1-maris-p1-02-c1 = Honestly, I remember nothing. Not who I am, not how I got into that pod.
wh40k-act1-maris-p1-02-r1 = [action]Maris narrows her eyes slightly.[/action]
    Convenient answer, though in Declan's older cells it happens more often than I like. Fine, we will take this one step at a time.
wh40k-act1-maris-p1-02-c2 = Only fragments. A dark corridor, voices, a strange echo, and then the cryo pod.
wh40k-act1-maris-p1-02-r2 = Echoes and fever dreams after a long freeze. Half the people we thaw spend a full day piecing their heads back together. What matters is that you are lucid now.
wh40k-act1-maris-p1-02-c3 = Could you tell me where I am first? All I remember is cold and bright light.
wh40k-act1-maris-p1-02-r3 = You are on [strong]Footfall[/strong], at the edge of the Koronus Expanse. I am Maris Veyra, and I keep this administration running. Now answer my questions.
wh40k-act1-maris-p1-03 = Let us see what actually survived the thaw. Is your head spinning? Do you at least recognize your own name?
wh40k-act1-maris-p1-04 = The name feels like mine, it came back the moment I woke up. Everything before the pod is just gone, leaving scraps and a ringing in my ears.
wh40k-act1-maris-p1-05 = Then someone stuffed you into an old pod without proper neural stabilization. Those units preserve the body, while treating memory like scrap.
wh40k-act1-maris-p1-06 = Does the Koronus Expanse mean anything to you? Have you been out here before, sailed under a warrant, or served in the fleet?
wh40k-act1-maris-p1-06-c1 = The name Koronus sounds familiar, though I cannot recall a single face or ship.
wh40k-act1-maris-p1-06-r1 = That is something at least. You are no stray passenger, your head is just buried under frost.
wh40k-act1-maris-p1-06-c2 = Nothing solid. Just a gut feeling I have walked out of worse trouble than this.
wh40k-act1-maris-p1-06-r2 = On Footfall, that counts as a qualification. Soft people do not last long here.
wh40k-act1-maris-p1-06-c3 = Nothing at all. Even the station's name sounds completely new to me.
wh40k-act1-maris-p1-06-r3 = Then you are starting from scratch. Do not worry, Footfall teaches its rules quickly.
wh40k-act1-maris-p1-07 = Did you have any papers on you? Tags, employer seals, an old transit chit, anything at all?
wh40k-act1-maris-p1-08 = Nothing. I woke up empty-handed. Even these clothes and this PDA came from Father Declan's locker.
wh40k-act1-maris-p1-09 = [action]Maris studies your face for a few quiet seconds, then gives a short nod.[/action]
    You do not look like a saboteur. Besides, Declan never wastes my time with strays.
wh40k-act1-maris-p1-10 = Your story is full of holes, yet I am inclined to believe you. Only one formality left.
wh40k-act1-maris-p1-10-c1 = What formality? Check the ledgers and let me walk?
wh40k-act1-maris-p1-10-r1 = If the books are clean, you can walk out right now. Still, books on Footfall are rarely clean.
wh40k-act1-maris-p1-10-c2 = Does that mean you might actually find out who I am?
wh40k-act1-maris-p1-10-r2 = Our archive remembers plenty of things people would rather forget. Let us find out.
wh40k-act1-maris-p1-10-c3 = And what happens if those books turn up something ugly?
wh40k-act1-maris-p1-10-r3 = Then we handle it by station law. Facts first, conclusions after.
wh40k-act1-maris-p1-11 = Wait right here. By regulation I have to run your name through the internal administration logs. Let me check with Tobias.
wh40k-act1-maris-scene-wait = [action]Maris stands up from her desk and walks over to the accounting terminal.[/action]

wh40k-act1-maris-scene-01 = Tobias, run {$name} through the archive. I need the full record.
wh40k-act1-maris-scene-origin-commander = Found it. Former Astra Militarum officer, commanded a regimental company.
wh40k-act1-maris-scene-origin-commissar = Found it. Listed as an Officio Prefectus Commissar posted to the frontier.
wh40k-act1-maris-scene-origin-crime-lord = Found it. Old dossiers flag this name as an underworld syndicate boss.
wh40k-act1-maris-scene-origin-priest = Found it. Registered as an Ecclesiarchy missionary on the outer lanes.
wh40k-act1-maris-scene-origin-navy = Found it. Former Imperial Navy officer, struck from the active roster.
wh40k-act1-maris-scene-origin-noble = Found it. Scion of a noble house, cut off from stipends and retinue.
wh40k-act1-maris-scene-origin-psyker = Found it. Sanctioned psyker, logged in an old transit manifest.
wh40k-act1-maris-scene-origin-arbitrator = Found it. Former Adeptus Arbites officer, file sealed in the archive.
wh40k-act1-maris-scene-origin-default = Found an old file card. Details are thin, though the name is on record.
wh40k-act1-maris-scene-02 = Assets written off. The reason for stasis is blank. No seal, either.
wh40k-act1-maris-scene-03 = First entry here. Port fee for the pod, one hundred and fifteen throne gelts.
wh40k-act1-maris-scene-04 = Latest statement, with interest and payments. Still owed, { $debt } thrones.
wh40k-act1-maris-scene-paid = Odd. The archive says outstanding, but the bank sent a receipt. Paid in full.
wh40k-act1-maris-scene-offline = Lost the bank link. I can only certify the archive copy.
wh40k-act1-maris-scene-05 = File the notice, Tobias. I will break the news myself.

wh40k-act1-maris-p3-01 = [action]Maris settles back into her chair and folds her hands on the desk.[/action]
    { $origin ->
        [astra-militarum-commander] An Astra Militarum officer. According to the archive you lost a company, yet an old port tab waited patiently for you.
        [commissar] An Officio Prefectus Commissar. Funny how fast Imperial accounting puts people on their knees without firing a shot.
        [crime-lord] An underworld boss. Your contacts are gone, yet a hundred fifteen throne gelts outlived every creditor you had.
        [ministorum-priest] A servant of the Ecclesiarchy. Prayers, sadly, do not waive stasis storage penalties.
        [navy-officer] Former Imperial Navy officer. Your ship is off the roster, and your port debt is still right here.
        [noble] A noble scion without stipends or retinue. Names weigh very little in our books, while numbers weigh a great deal.
        [sanctioned-psyker] A sanctioned psyker. Honestly, the warp is easier to reason with than Footfall late fees.
        [arbitrator] A former Arbitrator. Then you know better than to argue with administration ledgers.
       *[other] There is your record. One hundred fifteen throne gelts left sitting in the ledger for far too long.
    }
wh40k-act1-maris-p3-01b = [thought]{ $origin ->
        [astra-militarum-commander] A company, orders, a front line. I remember none of it. The debt feels real enough.
        [commissar] A Commissar. If I remembered that life, I would not be sitting here with empty pockets.
        [crime-lord] A syndicate boss. Still woke up broke at the edge of the sector.
        [ministorum-priest] A missionary. I wonder who I was praying to inside that box.
        [navy-officer] The Navy. Maybe that is why the hum in these bulkheads feels familiar.
        [noble] A noble house. Sounds grand, though nobody is rushing to pay my tab.
        [sanctioned-psyker] A psyker. That explains the ringing behind my eyes.
        [arbitrator] A former Arbitrator. Not a great sign when I cannot recall my own sentence.
       *[other] No mention of who put me in that pod. Every invoice filed in perfect order.
    }[/thought]
wh40k-act1-maris-p3-02 = Wait. What are all these late fees for? I was in stasis the whole time.
wh40k-act1-maris-p3-03 = Pod maintenance, power draw, storage fees, and late penalties. In Imperial accounting, interest never sleeps, even when the debtor does.
wh40k-act1-maris-p3-04 = { $debt ->
        [0] [action]Maris checks the dates on both slips.[/action] Except the bank has already cleared the debt. The ink is still wet.
       *[other] [action]Maris traces the last line with a fingernail.[/action] That leaves [strong]{ $debt } thrones[/strong] to pay. Until the balance clears, the terminals only take deposits.
    }
wh40k-act1-maris-p3-05 = [action]I turn the statement over. A thumbprint stands in place of a signature.[/action] What happens now?
wh40k-act1-maris-p3-06 = { $debt ->
        [0] I can clear you for departure now. Or do you want work on the station? Five department seals will earn you a shuttle.
       *[other] This slip needs a receipt stamp. Can you settle up with the port?
    }
wh40k-act1-maris-p3-06-c-paid = Clear me for departure. The bank has confirmed payment.
wh40k-act1-maris-p3-06-c-debt = What sort of work have you got?

wh40k-act1-maris-speedrun-01 = [action]Maris raises an eyebrow and lets out a dry laugh.[/action]
    Bold joke. Still, I will check directly on my terminal.
wh40k-act1-maris-speedrun-02 = [action]Maris scrolls through the bank ledger on her screen, freezes for a moment, and checks the line a second time.[/action]
wh40k-act1-maris-speedrun-03 = Well. Your account really is clear. Either you have remarkably generous friends, or you move faster than half the brokers on Footfall.
wh40k-act1-maris-speedrun-04 = Then the administration has no further claim on you. I am clearing your debtor status, opening working department accesses across the station, and issuing you a personal shipyard voucher for an [strong]Aquila[/strong] assault shuttle. Guard it well: only you can redeem it, it cannot be sold, and I will not issue a second one.
wh40k-act1-maris-speedrun-05 = Since you settle business that quickly, feel free to visit the department heads directly. They have paid daily work waiting for reliable hands. Good luck in the Expanse.

wh40k-act1-maris-main-01 = [action]Maris pulls a stack of requisitions from the drawer. Blotting sand spills off the top sheet.[/action] Here. Been waiting since the morning watch.
wh40k-act1-maris-main-02 = { $debt ->
        [0] Five departments. Each head will give you a signed report. Bring them back one at a time and I will open the next door for you.
       *[other] Five departments. Each signed report cuts a fifth off what you still owe. The last seal clears the balance in full.
    }
wh40k-act1-maris-main-03 = Bring me all five and I will issue an Aquila voucher in your name. Small shuttle. Once you give the order to cast off, nobody on this pier can keep you here.
wh40k-act1-maris-main-04 = We start small. A request just came in from our senior janitor, [strong]Garren Kell[/strong]. He needs an extra pair of hands on the decks.
wh40k-act1-maris-main-05 = I have already written permanent janitor access onto your card so the airlock lets you through. Go introduce yourself to Garren and show me what you can do.
wh40k-act1-maris-main-06 = So you do not get lost, open your PDA. Under [em]Programs[/em] you will find the [em]Quests[/em] app, where the administration posts every active task and marker. Off you go.

wh40k-act1-maris-during-intro = [action]Maris looks up from her ledger.[/action]
    Still here? That debt will not clear itself, and Garren Kell hates waiting.
wh40k-act1-maris-during-menu = Anything else about the job, or do you need directions around the station?
wh40k-act1-maris-during-garren-choice = Remind me where to find Garren Kell?
wh40k-act1-maris-during-garren-reply = The janitor office on the hab deck. Your card already has access, and the exact marker is in your PDA under [em]Programs[/em] and [em]Quests[/em].
wh40k-act1-maris-during-debt-choice = Check how much is left on my account.
wh40k-act1-maris-during-debt-reply = { $debt ->
        [0] Well, the ledger reads zero. Come back when you are ready, we have things to discuss.
       *[other] Your current statement shows [strong]{ $debt }[/strong] thrones owed. Finish department tasks and I will write it down in chunks.
    }
wh40k-act1-maris-during-pay-choice = Can I just pay off the debt at a bank terminal?
wh40k-act1-maris-during-pay-reply = You can. Any ATM accepts deposits while your balance is negative. Still, working through the departments beats scraping loose change together for a hundred thousand thrones.
wh40k-act1-maris-during-farewell = Do not linger. The sooner you finish the first department, the sooner that ledger line shrinks.

wh40k-act1-tobias-debt-intro = [action]Tobias adjusts his glasses and gives you a brief glance.[/action]
    Ah, our famous debtor. Do not worry, fresh interest only posts once a cycle.
wh40k-act1-tobias-debt-menu = If you need archive notes or dry arithmetic, ask away. Comforting people is not in my pay grade.
wh40k-act1-tobias-interest-choice = How did one hundred fifteen throne gelts become a hundred thousand?
wh40k-act1-tobias-interest-reply = Compound interest, pod power draw, annual seal inspections, and late-appearance penalties. Leave a mug unpaid long enough and the ledger turns it into a battleship.
wh40k-act1-tobias-dossier-choice = What else was left on my old file card?
wh40k-act1-tobias-dossier-reply = [action]Tobias lazily flips through a dusty register on his terminal.[/action]
    { $origin ->
        [astra-militarum-commander] Company number struck out in black ink, no commendations listed. Only a note: departed the front line without a filed report.
        [commissar] Sealed with wax. All I can read is the rank and an old transfer order to the sector frontier.
        [crime-lord] Half the pages were replaced with seizure notices. Sounds like the lower hives knew you better than administration did.
        [ministorum-priest] A mission entry for the outer systems and three unpaid candle requisitions. The Ecclesiarchy wrote them off as losses.
        [navy-officer] Struck from the roster after losing contact, departure date smudged. No captain ever confirmed picking you back up.
        [noble] Crest sheared off, stipends frozen by house decree. Standard file for anyone who stays away too long.
        [sanctioned-psyker] Transit oversight stamp and a line reading: no unescorted access to core sectors. Footfall stopped caring years ago.
        [arbitrator] A closed warrant with no judge's signature. Papers like that are either lost on purpose or buried on purpose.
       *[other] Almost a blank sheet. No guarantors, no return address, just a name and an old port receipt.
    }
wh40k-act1-tobias-balance-choice = What does your screen show for my debt right now?
wh40k-act1-tobias-balance-reply = { $debt ->
        [0] Zero. An unusually empty field. If I were prone to surprise, I would be surprised.
       *[other] Exactly [strong]{ $debt }[/strong] thrones in the red. Once Maris signs off on a department, I enter the write-off.
    }
wh40k-act1-tobias-debt-farewell = Do not lose your PDA. Unlike memory, at least it can be tracked on an inventory sheet.

wh40k-act1-tobias-cleared-intro = [action]Tobias stares at the green line on his monitor and shakes his head.[/action]
    A hundred years in accounting, and a debt cleared to zero still looks like a miracle.
wh40k-act1-tobias-cleared-menu = Need something from the old file, or just admiring the clean column?
wh40k-act1-tobias-cleared-farewell = Good luck in the Expanse. Try not to open any new balances this quarter.

wh40k-footfall-dialogue-garrenkell-intro = [action]Garren leans back in his chair beside his mop cart with an easy grin.[/action]
    Hey, a fresh face! Come on in, do not be shy, nothing in here bites except the rusty bucket.
wh40k-footfall-dialogue-garrenkell-service = If Maris sent you about my request, I am just sorting out where to start. Got a minute?
wh40k-footfall-dialogue-garrenkell-work-choice = What kind of work do you actually deal with down here?
wh40k-footfall-dialogue-garrenkell-work-reply = A bit of everything. Shift trash, local pranksters painting around Security, and old pipes that always burst the exact second I pour my coffee.
wh40k-footfall-dialogue-garrenkell-farewell = Alright, take it easy. Swing back whenever you are ready to get your hands dirty.


wh40k-story-quest-anchor-name = story quest anchor
wh40k-story-quest-anchor-desc = Hidden zone marker for a Footfall story assignment.
ent-MarkerWH40KStoryQuestAnchor = { wh40k-story-quest-anchor-name }
    .desc = { wh40k-story-quest-anchor-desc }
    .suffix = WH40K, Story, Quest anchor

wh40k-story-janitor-trashbag-name = Garren's trash bag
wh40k-story-janitor-trashbag-desc = Use the bag on the assigned litter to collect it. Garren takes the bag back at the end of the job.
ent-Wh40kQuestLoanTrashBag = { wh40k-story-janitor-trashbag-name }
    .desc = { wh40k-story-janitor-trashbag-desc }
    .suffix = WH40K, Story, Quest loan

wh40k-story-janitor-cleaner-name = graffiti solvent bottle
wh40k-story-janitor-cleaner-desc = Garren's spray bottle for marked graffiti on the deck. Hold it in your hand and click a tag to scrub it clean.
ent-Wh40kQuestLoanGraffitiCleaner = { wh40k-story-janitor-cleaner-name }
    .desc = { wh40k-story-janitor-cleaner-desc }
    .suffix = WH40K, Story, Quest loan

wh40k-story-janitor-mop-name = Garren's mop
wh40k-story-janitor-mop-desc = An old but stubbornly durable mop with a high-capacity head. Built to survive a burst main pipe.
ent-Wh40kQuestLoanMop = { wh40k-story-janitor-mop-name }
    .desc = { wh40k-story-janitor-mop-desc }
    .suffix = WH40K, Story, Quest loan

wh40k-story-janitor-trash-chips-name = crumpled chips bag
wh40k-story-janitor-trash-chocolate-name = chocolate bar wrapper
wh40k-story-janitor-trash-energy-name = empty ration bar wrapper
wh40k-story-janitor-trash-boritos-name = torn snack packet
wh40k-story-janitor-trash-candy-name = wadded candy bag
wh40k-story-janitor-trash-desc = Litter dropped on the deck. Hold the janitor trash bag in your hand to clear it.
ent-Wh40kQuestTrashChips = { wh40k-story-janitor-trash-chips-name }
    .desc = { wh40k-story-janitor-trash-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestTrashChocolate = { wh40k-story-janitor-trash-chocolate-name }
    .desc = { wh40k-story-janitor-trash-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestTrashEnergy = { wh40k-story-janitor-trash-energy-name }
    .desc = { wh40k-story-janitor-trash-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestTrashBoritos = { wh40k-story-janitor-trash-boritos-name }
    .desc = { wh40k-story-janitor-trash-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestTrashCandy = { wh40k-story-janitor-trash-candy-name }
    .desc = { wh40k-story-janitor-trash-desc }
    .suffix = WH40K, Story, Cleanup

wh40k-story-janitor-graffiti-name = fresh graffiti
wh40k-story-janitor-graffiti-desc = Sloppy vandalism left by local punks. Hold the graffiti solvent in your hand to scrub it clean.
wh40k-story-janitor-graffiti-blasto-name = Arbites caricature
wh40k-story-janitor-graffiti-blasto-desc = A crooked Security helmet with captions best not read aloud near a patrol. Scrub with Garren's solvent.
wh40k-story-janitor-graffiti-clandestine-name = underdeck gang mark
wh40k-story-janitor-graffiti-clandestine-desc = A skull-and-wrench stencil sprayed hastily in cheap dye. Scrub with Garren's solvent.
wh40k-story-janitor-graffiti-cyber-name = docker shift tag
wh40k-story-janitor-graffiti-cyber-desc = A jagged cog and tangled wire marking the hold night shift. Scrub with Garren's solvent.
wh40k-story-janitor-graffiti-diablo-name = port fee mockery
wh40k-story-janitor-graffiti-diablo-desc = Sarcastic scrawl aimed at tariffs and greedy clerks. Scrub with Garren's solvent.
wh40k-story-janitor-graffiti-gib-name = crude lower-deck slogan
wh40k-story-janitor-graffiti-gib-desc = Loud paint, a lopsided skull, and a couple of unprintable words. Scrub with Garren's solvent.
ent-Wh40kQuestGraffitiBlasto = { wh40k-story-janitor-graffiti-blasto-name }
    .desc = { wh40k-story-janitor-graffiti-blasto-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestGraffitiClandestine = { wh40k-story-janitor-graffiti-clandestine-name }
    .desc = { wh40k-story-janitor-graffiti-clandestine-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestGraffitiCyber = { wh40k-story-janitor-graffiti-cyber-name }
    .desc = { wh40k-story-janitor-graffiti-cyber-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestGraffitiDiablo = { wh40k-story-janitor-graffiti-diablo-name }
    .desc = { wh40k-story-janitor-graffiti-diablo-desc }
    .suffix = WH40K, Story, Cleanup
ent-Wh40kQuestGraffitiGib = { wh40k-story-janitor-graffiti-gib-name }
    .desc = { wh40k-story-janitor-graffiti-gib-desc }
    .suffix = WH40K, Story, Cleanup

wh40k-story-janitor-puddle-name = dirty pipe puddle
wh40k-story-janitor-puddle-desc = Murky runoff from a burst deck pipe. Mop it up with Garren's mop.
ent-Wh40kQuestPipePuddle = { wh40k-story-janitor-puddle-name }
    .desc = { wh40k-story-janitor-puddle-desc }
    .suffix = WH40K, Story, Cleanup

wh40k-story-janitor-paper-name = reference note from Garren Kell
wh40k-story-janitor-paper-desc = A crumpled administration slip covered in the senior janitor's bold handwriting and signed at the bottom left.
ent-Wh40kQuestJanitorReferencePaper = { wh40k-story-janitor-paper-name }
    .desc = { wh40k-story-janitor-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-quest-act1-janitor-receiver = Garren Kell
wh40k-quest-act1-janitor-q1-title = Deep Clean by the Bar
wh40k-quest-act1-janitor-q1-summary = Garren Kell handed you a bottomless trash bag and asked you to pick up litter in the dorms, bar, dining hall, and Chef Bastian's kitchen. Collect 8 piles and report back.
wh40k-quest-act1-janitor-q1-location = Footfall, dorms, bar, and dining hall
wh40k-quest-act1-janitor-q1-obj-trash = Bag the litter in the dorms, bar, kitchen, and dining hall

wh40k-quest-act1-janitor-q2-title = Vandals Outside Security
wh40k-quest-act1-janitor-q2-summary = Local troublemakers tagged the corridors surrounding the Security department. Take Garren's solvent and scrub 6 graffiti tags in the outer corridors around Security.
wh40k-quest-act1-janitor-q2-location = Footfall, corridors outside Security
wh40k-quest-act1-janitor-q2-obj-graffiti = Scrub graffiti in corridors outside Security

wh40k-quest-act1-janitor-q3-title = Full Deck Sweep
wh40k-quest-act1-janitor-q3-summary = Garren's final test: pick up 6 piles of trash in the abandoned workshop, scrub 5 graffiti tags in the trade zone walkways, and mop 5 puddles from the burst pipe near arrivals.
wh40k-quest-act1-janitor-q3-location = Footfall, workshop, market, and arrival pipes
wh40k-quest-act1-janitor-q3-obj-trash = Bag the litter in the abandoned workshop
wh40k-quest-act1-janitor-q3-obj-graffiti = Scrub graffiti in the trade zone
wh40k-quest-act1-janitor-q3-obj-puddles = Mop puddles by the burst pipe

wh40k-quest-act1-report-janitor-title = Report to Maris Veyra
wh40k-quest-act1-report-janitor-summary = Garren Kell is happy with your work and wrote a signed reference note. Head back to Administration and talk to Maris Veyra to clear part of your debt.
wh40k-quest-act1-report-janitor-receiver = Maris Veyra
wh40k-quest-act1-report-janitor-obj-talk = Report back to Maris Veyra

wh40k-act1-garren-restart-choice = My cleanup got stuck or I misplaced my gear. Can we restart this job?
wh40k-act1-garren-restart-reply = No sweat, happens to everyone. I will reset the sweep and hand you fresh tools. Go give it another shot.
wh40k-act1-garren-back-choice = All good, I am heading back to finish it.

wh40k-act1-garren-intro-01 = [action]Garren sets his mug on the table edge and grins widely.[/action]
    Hey, so you are the one Maris sent over! Step inside, do not block the doorway or the draft will freeze my boots.
wh40k-act1-garren-intro-02 = Hey. I came about your help request at Administration. Maris said you are swamped, and I need to work off a debt.
wh40k-act1-garren-intro-03 = Oof, owing Maris is practically a Footfall rite of passage. Half the station owes her thrones, and the other half hides around corners. You are in good hands.
wh40k-act1-garren-intro-04 = { $origin ->
        [noble] Call me Garren. Honest question: will blue blood survive trading a wine glass for a trash bag?
        [commissar] Call me Garren. Funny sight, a Commissar commanding a mop instead of a regiment.
        [astra-militarum-commander] Call me Garren. Heard you led a company once. Let us see how you handle our bar.
        [navy-officer] Call me Garren. Straight from a warship bridge to my brooms. Fate has a sense of humor.
        [sanctioned-psyker] Call me Garren. Fair warning: the warp will not mop floors, you need elbow grease.
        [arbitrator] Call me Garren. Used to enforce the law, now you get to scrub caricatures of your old colleagues.
        [ministorum-priest] Call me Garren. Cleanliness sits close to piety, so count this as service to the station.
        [crime-lord] Call me Garren. You used to run bigger jobs, sure, though on Footfall even bosses start with a bag.
       *[other] Call me Garren. Straight question without fancy talk: are you scared of dirty work?
    }
wh40k-act1-garren-intro-04-c1 = Do not worry, I am not afraid of dirty work. Point me at the mess.
wh40k-act1-garren-intro-04-r1 = Now that is what I like to hear! Give me someone who does not flinch at a trash bag any day. We will get along just fine.
wh40k-act1-garren-intro-04-c2 = I barely remember my past, though I can definitely handle a trash bag.
wh40k-act1-garren-intro-04-r2 = Ha, long freeze does that to folks. Look on the bright side: less junk in your head makes it easier to learn the decks.
wh40k-act1-garren-intro-04b = [thought]{ $origin ->
        [noble] If my house saw me in a janitor closet, they would faint faster than Maris can stamp a bill.
        [commissar] A Commissar with a trash bag. Still, order starts with a clean floor.
        [astra-militarum-commander] It cannot possibly be worse than trench mud.
        [navy-officer] Fair enough. Even on a flagship, somebody has to swab the decks.
        [sanctioned-psyker] As long as this rag does not start whispering from the warp.
        [arbitrator] Footfall has a cruel sense of humor. First a warrant, then a bucket.
        [ministorum-priest] Humility is tested near a greasy kitchen, not inside a chapel.
        [crime-lord] Starting at the bottom again. Somehow it feels familiar.
       *[other] It does not matter who I was before. Right now I need to clear my first department.
    }[/thought]
wh40k-act1-garren-intro-05 = Here is the deal. The night shift and the bar crowd trashed the place again. The dorms, the bar, the dining hall, and Chef [strong]Bastian Rook's[/strong] kitchen are full of wrappers.
wh40k-act1-garren-intro-06 = I will lend you my trusty bottomless bag. Hold it in your hand and clear [strong]eight piles[/strong] across those rooms. Do not expect arrows to every wrapper, your eyes work better than a scanner.
wh40k-act1-garren-intro-07 = And remember one handy trick, for me and the other department heads too. If anything goes sideways or you drop your gear, just come back and I will reset the job. Deal?
wh40k-act1-garren-intro-07-c1 = Got it. Eight piles across the dorms, bar, kitchen, and dining hall, right?
wh40k-act1-garren-intro-07-r1 = Spot on! There is extra clutter lying around, so hitting eight will be a breeze.
wh40k-act1-garren-intro-07-c2 = So I skip the hallways and just check the rooms themselves?
wh40k-act1-garren-intro-07-r2 = Yep, I already swept the corridors myself. Check the dorms, bar, dining hall, and Bastian's kitchen.
wh40k-act1-garren-intro-08 = Here is the bag. Once you hit eight, the leftovers clear right out and your [em]PDA marker[/em] will guide you straight back. Go get them!

wh40k-act1-garren-q1-active-01 = [action]Garren turns on his chair holding a rag.[/action]
    How are the dorms, bar, and kitchen looking? Still got clutter left? If anything jammed up, we can start fresh.
wh40k-act1-garren-q1-where-choice = Remind me where to look for the trash?
wh40k-act1-garren-q1-where-reply = Head straight up out of this closet: [strong]Bastian Rook's[/strong] kitchen first, dining hall above it, bar to the left, and four dorm rooms along the top. Need eight piles.
wh40k-act1-garren-q1-active-bye = Alright then, go get them. Come straight back once you hit eight.

wh40k-act1-garren-q1-turnin-01 = [action]Garren peeks inside the bag, lets out a low whistle, and nods warmly.[/action]
    Nice and clean! You knocked that out fast without a single complaint.
wh40k-act1-garren-q1-turnin-02 = Easy enough. What is next on your list?
wh40k-act1-garren-q1-turnin-03 = You handle the basics well, so let us turn it up a notch. Local punks got bold and plastered graffiti all over the corridors right outside Security.
wh40k-act1-garren-q1-turnin-04 = Do not go inside Security itself, the locks would stop you anyway. All their masterpieces are out in the perimeter hallways. Think you can scrub them off?
wh40k-act1-garren-q1-turnin-04-c1 = Tagging right under Security's nose takes nerve. Hand over the solvent, I will handle it.
wh40k-act1-garren-q1-turnin-04-r1 = Right? Big scary Arbites inside, and kids doodling faces outside their doors. Hey, keeps us busy.
wh40k-act1-garren-q1-turnin-04-c2 = Please tell me the paint is not toxic at least.
wh40k-act1-garren-q1-turnin-04-r2 = Just chalk and cheap bilge dye. Won't hurt your skin, and my solvent melts it off in two seconds.
wh40k-act1-garren-q1-turnin-05 = Keep the spray bottle in your hand, walk up to the graffiti, and scrub away. Clear [strong]six tags[/strong] along the outer corridors around Security.
wh40k-act1-garren-q1-turnin-06 = Go get them. Once six tags are gone, swing right back here.

wh40k-act1-garren-q2-active-01 = How are the Security corridors looking? Need six tags scrubbed, stay outside the checkpoint doors. Run into trouble?
wh40k-act1-garren-q2-where-choice = Remind me where those corridors are?
wh40k-act1-garren-q2-where-reply = Northeast wing, outer ring around the Security checkpoints. Look for colored tags on the deck outside the airlocks: six will do it.
wh40k-act1-garren-q2-active-bye = Fair enough, I will let you work. Scrub them clean and come back.

wh40k-act1-garren-q2-turnin-01 = [action]Garren nods happily and takes back the solvent bottle.[/action]
    Solid work! Now I can walk past Security without half the deck betting on when I get chewed out.
wh40k-act1-garren-q2-turnin-02 = Keep this pace up and you will make Senior Deck Scrubber in no time. Ha, just kidding, relax! That glorious title is still mine for now.
wh40k-act1-garren-q2-turnin-03 = Since you actually pull your weight, there is one last sweep left for today. Tougher job, but finish it and I will write you a glowing note for Maris.
wh40k-act1-garren-q2-turnin-03-c1 = Lay it on me. What broke loose on the station this time?
wh40k-act1-garren-q2-turnin-03-r1 = Straight to business, I respect that. This round covers three spots across the deck.
wh40k-act1-garren-q2-turnin-03-c2 = Please do not tell me someone blew the sewage main again.
wh40k-act1-garren-q2-turnin-03-r2 = Close! Utility water pipe this time, smells tolerable, though it flooded the whole stretch.
wh40k-act1-garren-q2-turnin-04 = Remember all three spots. First, the abandoned workshop needs [strong]six piles[/strong] bagged. Second, scrub [strong]five graffiti tags[/strong] out in the trade zone walkways.
wh40k-act1-garren-q2-turnin-05 = Third, by arrivals right below Administration, a water pipe burst. Take my mop and clear [strong]five puddles[/strong]. If your hands are full, extra gear lands in your pack or at your feet.
wh40k-act1-garren-q2-turnin-06 = Clear all three zones and come back. I will sign your reference slip for Maris and let you off my shift. Good luck!

wh40k-act1-garren-q3-active-01 = [action]Garren squints at your gear.[/action]
    Back already? The workshop, trade zone, and arrival pipes are still waiting. Need me to reset the sweep?
wh40k-act1-garren-q3-where-choice = Remind me where all three spots are?
wh40k-act1-garren-q3-where-reply = [strong]Workshop[/strong] to the north (6 trash piles), [strong]trade zone[/strong] to the south (5 graffiti tags in the walkways), and [strong]puddles[/strong] right below Administration near arrivals (5 total).
wh40k-act1-garren-q3-active-bye = Get back out there then. Come report once all three spots are clean.

wh40k-act1-garren-q3-turnin-01 = [action]Garren bursts out laughing and slaps the table happily.[/action]
    Look at you! Cleared the workshop, the market, and a burst pipe solo, faster than my last partners managed in three shifts.
wh40k-act1-garren-q3-turnin-02 = Good way to stretch my legs after everything. At least Maris cannot say I was slacking.
wh40k-act1-garren-q3-turnin-03 = No chance of that! Maris loves her paperwork, so I am writing everything down properly, plus a few honest jokes to crack her poker face.
wh40k-act1-garren-q3-turnin-04 = [action]Garren pulls out a slightly creased slip, scratches across it with a broad pen, and signs the bottom with a flourish.[/action]
wh40k-act1-garren-q3-turnin-05 = Here you go! Give it a read on the walk back. Do not sweat it if you misplace the sheet, I already pinged Maris on the deck ledger that you nailed the shift.
wh40k-act1-garren-q3-turnin-06 = Head over to Administration and talk to Maris Veyra so she knocks the first chunk off your debt. Drop by anytime just to chat!

wh40k-act1-garren-post-intro = [action]Garren recognizes you and gives a lazy wave from his chair.[/action]
    Oh, look who is back! Miss the mop and my jokes already?
wh40k-act1-garren-post-menu = Need anything from sanitation, or just stopping by to say hello?
wh40k-act1-garren-post-paper-choice = What did you actually write in that note for Maris?
wh40k-act1-garren-post-paper-reply = Only the truth! That Bastian finally saw the real floor color, and if she refuses to wipe your debt, I am hiring you permanently. Go watch her face.
wh40k-act1-garren-post-decks-choice = How are the decks holding up?
wh40k-act1-garren-post-decks-reply = While you make the rounds, I am holding the line outside the kitchen. The pipes are quiet for now, though I drink my coffee fast just in case.
wh40k-act1-garren-post-farewell = Good luck with the other departments. Swing by if you ever get bored!

wh40k-act1-bastian-janitor-q1-choice = Garren Kell sent me to clear the litter in the kitchen.
wh40k-act1-bastian-janitor-q1-reply = [action]Bastian wipes his hands on his apron with a tired grin.[/action]
    About time! Dockers drop so many wrappers every shift I forgot what color this tile actually is. Clear this spot and the dining hall and I owe you one.
wh40k-act1-bastian-janitor-done-choice = How is the floor looking after the sweep?
wh40k-act1-bastian-janitor-done-reply = [action]Bastian looks down at his boots and nods.[/action]
    Turns out it really is grey! Thought we had painted it over in grease. I will tell Garren to put in a good word with Maris.

wh40k-act1-garren-paper-content = FOOTFALL SANITATION SERVICE REFERENCE

    To: Maris Veyra, Footfall Administration
    From: Garren Kell, Senior Deck Janitor

    Maris, official report: your new debtor worked this shift like a machine.
    1. The dorms, bar, kitchen, and dining hall are so clean that Chef Bastian saw the actual floor color for the first time this month.
    2. Every graffiti tag around Security is gone, even the Arbites caricature that I was honestly sad to lose.
    3. The abandoned workshop, trade zone walkways, and burst pipe by arrivals are spotless without a single complaint.

    Verdict: steady hands, strong stomach, fully qualified for Senior Deck Scrubber on the first try. If you change your mind about writing off their debt, transfer them to my closet permanently and I will even buy a second bucket.

    Signed: Garren Kell


ent-MobWH40KStoryPrivateFizzo = { wh40k-footfall-npc-fizzo-name }
    .desc = { wh40k-footfall-npc-fizzo-desc }
    .suffix = WH40K, Story, Private cutscene

wh40k-story-cargo-parcel-sticker-name = { $base } (for: { $recipient })
wh40k-story-cargo-parcel-1-name = quarantine parcel
wh40k-story-cargo-parcel-2-name = archive box
wh40k-story-cargo-parcel-3-name = personal parcel
wh40k-story-cargo-parcel-4-name = supply box
wh40k-story-cargo-parcel-5-name = parts parcel
wh40k-story-cargo-parcel-6-name = lighting box
wh40k-story-cargo-parcel-desc = A sealed box from Khres Van's supply depot. A sticker on top lists the recipient's name. Hand it directly to them.
ent-Wh40kQuestParcel1 = { wh40k-story-cargo-parcel-1-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel
ent-Wh40kQuestParcel2 = { wh40k-story-cargo-parcel-2-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel
ent-Wh40kQuestParcel3 = { wh40k-story-cargo-parcel-3-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel
ent-Wh40kQuestParcel4 = { wh40k-story-cargo-parcel-4-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel
ent-Wh40kQuestParcel5 = { wh40k-story-cargo-parcel-5-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel
ent-Wh40kQuestParcel6 = { wh40k-story-cargo-parcel-6-name }
    .desc = { wh40k-story-cargo-parcel-desc }
    .suffix = WH40K, Story, Cargo parcel

wh40k-story-cargo-crate-eng-name = sealed engineering crate
wh40k-story-cargo-crate-sec-name = sealed security crate
wh40k-story-cargo-crate-med-name = sealed medical crate
wh40k-story-cargo-crate-desc = A heavy sealed supply container. Drag it onto a cargo sales pallet.
ent-Wh40kQuestCargoCrateEngineering = { wh40k-story-cargo-crate-eng-name }
    .desc = { wh40k-story-cargo-crate-desc }
    .suffix = WH40K, Story, Cargo crate
ent-Wh40kQuestCargoCrateSecurity = { wh40k-story-cargo-crate-sec-name }
    .desc = { wh40k-story-cargo-crate-desc }
    .suffix = WH40K, Story, Cargo crate
ent-Wh40kQuestCargoCrateMedical = { wh40k-story-cargo-crate-med-name }
    .desc = { wh40k-story-cargo-crate-desc }
    .suffix = WH40K, Story, Cargo crate

wh40k-story-cargo-fizzo-box-name = tabletop games parcel
wh40k-story-cargo-fizzo-box-desc = A neatly tied set of chessboards, playing cards, and dice tagged: Casey's Casino, personal for Fizzo.
ent-Wh40kQuestFizzoGameBox = { wh40k-story-cargo-fizzo-box-name }
    .desc = { wh40k-story-cargo-fizzo-box-desc }
    .suffix = WH40K, Story, Cargo parcel
wh40k-story-cargo-parcel-wrong-recipient = This parcel is addressed to someone else: {$recipient}.

wh40k-story-cargo-paper-name = reference note from Khres Van
wh40k-story-cargo-paper-desc = A tidy supply form filled with a warm endorsement, signed by Khres Van and stamped with the red Quartermaster seal.
ent-Wh40kQuestCargoReferencePaper = { wh40k-story-cargo-paper-name }
    .desc = { wh40k-story-cargo-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-quest-act1-meet-cargo-title = Meet the Quartermaster
wh40k-quest-act1-meet-cargo-summary = Maris Veyra wrote off the first chunk of your debt, granted permanent Cargo access, and sent you to Khres Van. Head over to the Cargo bay and talk to him.
wh40k-quest-act1-meet-cargo-location = Footfall, Cargo department
wh40k-quest-act1-meet-cargo-receiver = Khres Van
wh40k-quest-act1-meet-cargo-obj-talk = Speak with Khres Van

wh40k-quest-act1-cargo-receiver = Khres Van
wh40k-quest-act1-cargo-q1-title = Urgent Parcel Run
wh40k-quest-act1-cargo-q1-summary = Khres Van handed you six labeled parcels. Deliver each box to its named recipient across Footfall and return to Cargo.
wh40k-quest-act1-cargo-q1-location = Footfall, public decks
wh40k-quest-act1-cargo-q1-obj-1 = Deliver parcel to the quarantine officer
wh40k-quest-act1-cargo-q1-obj-2 = Deliver the archive box to the resident with receipts in the Administration lobby
wh40k-quest-act1-cargo-q1-obj-3 = Deliver parcel to the resident near Arrivals
wh40k-quest-act1-cargo-q1-obj-4 = Deliver parcel to the guest in the dining corridor
wh40k-quest-act1-cargo-q1-obj-5 = Deliver parcel to the shopper in the trade zone
wh40k-quest-act1-cargo-q1-obj-6 = Deliver parcel to the watcher by the viewport

wh40k-quest-act1-cargo-q2-title = Haul to the Sales Pallet
wh40k-quest-act1-cargo-q2-summary = Two sealed containers are waiting on the Cargo warehouse floor. Drag both crates onto the cargo sales pallet in the trade bay and report back to Khres Van.
wh40k-quest-act1-cargo-q2-location = Footfall, Cargo warehouse and trade pallet
wh40k-quest-act1-cargo-q2-obj-crates = Drag sealed crates onto the sales pallet

wh40k-quest-act1-cargo-q3-title = Parcel for Fizzo at the Casino
wh40k-quest-act1-cargo-q3-summary = Khres Van asked you to deliver a box of tabletop games to Casey's Casino. Catch the station transit shuttle, hand the parcel to Fizzo, and return to Khres.
wh40k-quest-act1-cargo-q3-location = Casey's Casino (shuttle from Footfall)
wh40k-quest-act1-cargo-q3-obj-fizzo = Deliver the games parcel to Fizzo at Casey's Casino

wh40k-quest-act1-report-cargo-title = Report to Maris on Cargo
wh40k-quest-act1-report-cargo-summary = Khres Van signed your reference slip and stamped it with the official Quartermaster seal. Return to Maris Veyra in Administration.
wh40k-quest-act1-report-cargo-receiver = Maris Veyra
wh40k-quest-act1-report-cargo-obj-talk = Report back to Maris Veyra

wh40k-act1-cargo-q1-thanks-1 = Quarantine has been waiting for this. Thanks for the delivery!
wh40k-act1-cargo-q1-thanks-2 = The archive box! Thought the warehouse lost it. Appreciate it.
wh40k-act1-cargo-q1-thanks-3 = Fast service for Arrivals. Give Khres my thanks!
wh40k-act1-cargo-q1-thanks-4 = Supplies right before dinner. Thanks, this helps!
wh40k-act1-cargo-q1-thanks-5 = Parts arrived without a dent. Khres picked a sharp courier!
wh40k-act1-cargo-q1-thanks-6 = My lights! Thank you, it gets pitch dark by the viewport.

wh40k-act1-maris-after-janitor-01 = [action]Maris takes Garren Kell's note from you, scans the page, and lets out an involuntary soft laugh.[/action]
wh40k-act1-maris-after-janitor-02 = Well now. Garren claims Chef Bastian saw the actual floor color for the first time this month, and that you qualify for Senior Deck Scrubber on the first try. Quite the comedian, our janitor.
wh40k-act1-maris-after-janitor-03 = More importantly, he confirmed everything in the station log. Three clean sweeps without a single complaint. How are you holding up?
wh40k-act1-maris-after-janitor-03-c1 = Dusty work, though I know these corridors better than any deck map now.
wh40k-act1-maris-after-janitor-03-r1 = Exactly why I start newcomers with sanitation. Nobody gets lost after a shift with Garren.
wh40k-act1-maris-after-janitor-03-c2 = Keep this up and I really will end up as senior janitor.
wh40k-act1-maris-after-janitor-03-r2 = Do not rush it, Garren is not giving up his bucket anytime soon. Besides, you are needed elsewhere.
wh40k-act1-maris-after-janitor-04 = A deal is a deal. I just processed your write-off in the bank ledger: your remaining debt is reduced by [strong]twenty percent[/strong]. Good work, though you still have a ways to go.
wh40k-act1-maris-after-janitor-04b = [thought]{ $debt ->
        [0] Zero? Somehow I cleared the whole debt before even finishing the first department.
       *[other] A bank ping lights up on the PDA: [strong]{ $debt }[/strong] thrones left. Long road ahead, but the number is moving.
    }[/thought]
wh40k-act1-maris-after-janitor-05 = Capable, reliable hands like yours are sorely needed in the Cargo department right now. They are swamped with deliveries and outgoing freight.
wh40k-act1-maris-after-janitor-06 = Quartermaster [strong]Khres Van[/strong] runs the bay. Good-hearted old man, fair and steady, though he takes his manifests seriously. Ready for the next department?
wh40k-act1-maris-after-janitor-06-c1 = Ready. Is Cargo access open for me already?
wh40k-act1-maris-after-janitor-06-r1 = Writing it onto your card right now, permanently. The Cargo airlock will let you straight in.
wh40k-act1-maris-after-janitor-06-c2 = Parcels and crates already sound nicer than burst pipes.
wh40k-act1-maris-after-janitor-06-r2 = Let us see if you still say that after hauling heavy containers. Still, Khres treats good workers well.
wh40k-act1-maris-after-janitor-07 = [action]Maris taps your record into her console, and a new clearance clicks onto your card.[/action]
    Permanent Cargo access is registered.
wh40k-act1-maris-after-janitor-08 = Head down to Cargo and introduce yourself to Khres Van. The marker is already in your PDA. Good shift.

wh40k-act1-khres-restart-choice = Something went wrong with the parcels or crates. Could we restart this job?
wh40k-act1-khres-restart-reply = No worries, happens to everyone. Let me rewrite the manifest and issue a fresh batch.
wh40k-act1-khres-back-choice = All good, I will finish it up shortly.

wh40k-act1-khres-intro-01 = [action]The elderly quartermaster sets his manifest aside, adjusts his glasses, and smiles warmly.[/action]
    Come on in. Maris sent word she was sending a helper my way.
wh40k-act1-khres-intro-02 = Good day. Administration sent me over to work down my debt to Footfall.
wh40k-act1-khres-intro-03 = { $origin ->
        [noble] Noble blood? On the warehouse floor, counts and loaders lift the exact same crates. Still, I crawled out of port debts myself once, so I will not pile nonsense on you.
        [commissar] A Commissar in Cargo. Never thought I would live to see that. Do not worry, our manifests are stricter than regulations, so we will get along.
        [astra-militarum-commander] An officer? Then you know the value of good logistics. Guns stay quiet without ammo, and stations stop without crates.
        [navy-officer] Imperial Navy? Always glad to see someone who knows the difference between a manifest and scrap paper.
        [sanctioned-psyker] A psyker. Just do me a favor and do not move the boxes with your mind; the seals hate surprises.
        [arbitrator] An Arbitrator. Relax, there is no contraband in these boxes. Mostly.
        [ministorum-priest] A servant of the faith. Count this delivery as a good deed; folks need supplies just as much as sermons.
        [crime-lord] From the underworld? Call it an honest shift; even the manifests are signed properly here.
       *[other] Heh, I understand completely. Back in my youth I barely crawled out of port debts myself, I know how heavy that weighs. I will not pile nonsense on you.
    }
wh40k-act1-khres-intro-04 = We really are behind schedule today. My crew is buried in the back warehouse, and [strong]six small parcels[/strong] urgently need delivering across Footfall. Could you help an old man out?
wh40k-act1-khres-intro-04-c1 = Of course, Khres. Hand over the boxes, I will get them delivered fast.
wh40k-act1-khres-intro-04-r1 = That is the spirit! No wonder Garren spoke so highly of you.
wh40k-act1-khres-intro-04-c2 = How do I know which parcel goes to whom?
wh40k-act1-khres-intro-04-r2 = I stuck a name label on every box, and your PDA arrows point to everyone waiting. Hold each box in your hand and click its owner.
wh40k-act1-khres-intro-04b = [thought]{ $origin ->
        [noble] First a trash bag, now parcels. My house name only seems to grow my debts.
        [commissar] Forms, tags, recipients. In a way, it almost feels like headquarters.
        [astra-militarum-commander] Easier than feeding a company on the front line. Just do not mix them up.
        [navy-officer] Standard supply run. Just without a ship.
        [sanctioned-psyker] At least the parcels stay quiet and do not hum.
        [arbitrator] Clean manifest, clear recipients. Solid work.
        [ministorum-priest] Simple service to the crew. And it trims the debt too.
        [crime-lord] For once nobody is asking me to hide what is inside.
       *[other] Looks like I am Footfall's official courier today.
    }[/thought]
wh40k-act1-khres-intro-05 = The boxes are light and sealed by manifest. Some land in your hands and pockets, and the rest in your pack or at your feet, so make sure you grab them all.
wh40k-act1-khres-intro-06 = Deliver all six and come right back. If a box ever goes missing, just swing by and I will reset the batch. Safe walking!

wh40k-act1-khres-q1-active-01 = [action]Khres peeks over a stack of clipboards.[/action]
    Still delivering those six parcels? Every box has a name sticker on it. If anything went missing, just tell me and we will start fresh.
wh40k-act1-khres-q1-where-choice = Remind me how the recipient markers work?
wh40k-act1-khres-q1-where-reply = Open your PDA: [strong]all remaining recipients[/strong] are marked. Hold the matching parcel in your hand and click directly on the person named on its sticker.
wh40k-act1-khres-q1-active-bye = Good, take your time. Come right back once all six are delivered.

wh40k-act1-khres-q1-turnin-01 = [action]Khres nods warmly and ticks a neat checkmark in his ledger.[/action]
    Well done! All six folks already pinged back that their parcels arrived safe and on time.
wh40k-act1-khres-q1-turnin-02 = Honestly, I did not want to overwork you, but an urgent dispatch just bumped up its departure and my loaders are still out on the docks.
wh40k-act1-khres-q1-turnin-03 = Right here on the warehouse floor are [strong]two sealed crates[/strong]: engineering and medical. They need to be dragged onto the cargo sales pallet in the trade bay. Up for it?
wh40k-act1-khres-q1-turnin-03-c1 = No problem. Just drag them onto the sales pallet?
wh40k-act1-khres-q1-turnin-03-r1 = Yep, the second a crate touches the pallet, the bay logs it and clears it out. You cannot miss them, they are bright colored and sealed.
wh40k-act1-khres-q1-turnin-03-c2 = Are they going to slow me down much?
wh40k-act1-khres-q1-turnin-03-r2 = Oiled the casters myself this morning, they glide smooth. And they will not bump passersby in the hallways.
wh40k-act1-khres-q1-turnin-04 = I updated your PDA tracker. While empty-handed, the arrow leads to the crates here; once you grab one, it points straight to the sales pallet.
wh40k-act1-khres-q1-turnin-05 = No need to open them, they are bolted shut anyway. Just haul both over to the pallet until the counter clears.
wh40k-act1-khres-q1-turnin-06 = You are a lifesaver. Come right back to my counter once both are loaded.

wh40k-act1-khres-q2-active-01 = How is the hauling going, both crates on the sales pallet yet? They are right back on our warehouse floor. Need me to reset them?
wh40k-act1-khres-q2-where-choice = Where exactly do I drag those crates?
wh40k-act1-khres-q2-where-reply = Grab a crate below my counter and pull it west to the [strong]trade zone[/strong]. Once you are pulling a crate, your PDA arrow points straight to the nearest sales pallet.
wh40k-act1-khres-q2-active-bye = Alright, watch your back out there. Swing by once both are cleared.

wh40k-act1-khres-q2-turnin-01 = [action]Khres beams beneath his mustache and wipes his brow with a handkerchief.[/action]
    Marvelous! The pallet chime just went off, whole shipment cleared right on schedule. You saved my neck today.
wh40k-act1-khres-q2-turnin-02 = Only one last errand left, nice and easy, gives you a breath of fresh air too. I have a box of brand-new tabletop games here: chess, cards, and dice.
wh40k-act1-khres-q2-turnin-03 = My old pal [strong]Fizzo[/strong] ordered it, he runs Casey's Casino. The station transit shuttle runs right out there from Footfall. Mind hopping aboard and handing it to him personally?
wh40k-act1-khres-q2-turnin-03-c1 = Sure, I have wanted to see that casino anyway. Where do I catch the shuttle?
wh40k-act1-khres-q2-turnin-03-r1 = Your PDA arrow will guide you straight to the [strong]western station transit shuttle dock[/strong]. Once you land at the casino, it points right to Fizzo.
wh40k-act1-khres-q2-turnin-03-c2 = Fizzo? I heard some wild stories about him on the decks.
wh40k-act1-khres-q2-turnin-03-r2 = Ha, you will see soon enough! Unusual host, sure, yet more honest than half the merchants on Footfall. Do not be surprised if he chats your ear off.
wh40k-act1-khres-q2-turnin-04 = Just hand the box right to Fizzo. The moment he takes it, the delivery counts as done, and you can either stay to hear his story or head straight back.
wh40k-act1-khres-q2-turnin-05 = Keep an eye on that box, those carved dice mean the world to him. Placed it in your hands or pack.
wh40k-act1-khres-q2-turnin-06 = Fly out to Casey's Casino, drop off the games, and come back. I will stamp you a reference sheet so crisp Maris will not know what hit her!

wh40k-act1-khres-q3-active-01 = Still have not caught the shuttle to Casey's Casino for Fizzo? It boards at the western transit dock. If the games box vanished, I can issue another.
wh40k-act1-khres-q3-where-choice = Remind me where the shuttle boards?
wh40k-act1-khres-q3-where-reply = Far [strong]west dock of Footfall[/strong], right beside the arrival display. Your PDA arrow leads straight to the boarding door, and straight to Fizzo at the casino.
wh40k-act1-khres-q3-active-bye = Safe trip out there, give Fizzo old Khres's regards.

wh40k-act1-khres-q3-turnin-01 = [action]Khres claps his hands cheerfully.[/action]
    Welcome back! So, how is our Fizzo doing? Scared half the room with that laugh of his again?
wh40k-act1-khres-q3-turnin-02 = Delivered the box, and yeah, hard to forget meeting him.
wh40k-act1-khres-q3-turnin-02-c1 = He told me how he bought Casey's Casino. Solid host, hooves and all.
wh40k-act1-khres-q3-turnin-02-r1 = That is right! Out here on Footfall we judge folks by whether they keep their word, not by their hooves. Fizzo always does.
wh40k-act1-khres-q3-turnin-02-c2 = Did not stay long to chat, though he seemed thrilled with the games.
wh40k-act1-khres-q3-turnin-02-r2 = That is what counts! Means his tables will be lively tonight.
wh40k-act1-khres-q3-turnin-03 = Alright, listen to me rambling. You worked off your Cargo turn properly, faster than my own regulars.
wh40k-act1-khres-q3-turnin-04 = [action]Khres pulls a crisp form, writes a few neat lines with a sly smile, signs his name, and presses down the red Quartermaster stamp with a solid thump.[/action]
wh40k-act1-khres-q3-turnin-05 = Here you go. Signature is there, real Quartermaster seal right beside it. Do not worry if you misplace it, I already sent Maris the ledger copy, though it is worth a read.
wh40k-act1-khres-q3-turnin-06 = Head up to Administration and see Maris Veyra. And drop by whenever you want extra work or just a chat with an old man. Good luck out there!

wh40k-act1-khres-post-intro = [action]Khres nods warmly from behind his manifest counter.[/action]
    Ah, my finest courier! Still running errands for Administration?
wh40k-act1-khres-post-menu = Need warehouse supplies, or just stopping by to say hello?
wh40k-act1-khres-post-paper-choice = What did you write to Maris in that endorsement?
wh40k-act1-khres-post-paper-reply = Only the facts! Six parcels, two heavy crates, and Casey's Casino with zero new roulette debts. Plus a red stamp so she cannot argue.
wh40k-act1-khres-post-status-choice = How are the bay and Fizzo holding up?
wh40k-act1-khres-post-status-reply = Things are quiet here, and Fizzo already sent word thanking us for the new dice. Says his first evening ran without a single brawl.
wh40k-act1-khres-post-farewell = Take care in the other departments. Cargo's doors are always open to you!

wh40k-act1-maris-during-cargo-intro = [action]Maris looks up from a freight manifest.[/action]
    How is work with Khres going? He values tidy manifests almost as much as I do.
wh40k-act1-maris-during-cargo-where-choice = Remind me where to find Khres Van?
wh40k-act1-maris-during-cargo-where-reply = Eastern bay of Footfall, past the Cargo airlock. Access is already on your card, and the exact marker is live in your [em]PDA[/em].

wh40k-act1-khres-paper-content = FOOTFALL CARGO DEPARTMENT ENDORSEMENT

    To: Maris Veyra, Footfall Administration
    From: Khres Van, Quartermaster

    Maris, reporting in proper form and with the official seal, just the way you like it.
    Your debtor delivered six parcels across the decks faster than my loaders finished their tea, hauled two heavy containers onto the sales pallet, and even took the shuttle to Casey's Casino for Fizzo, coming back with all limbs intact and zero new roulette debts.

    Endorsement: reliable hands, never drops a crate, never mixes up a manifest. Write off their share of the debt with a clear conscience. If the other departments do not appreciate them, I am hiring them as my chief courier.

    Signed: Khres Van
    Quartermaster Seal of Footfall

wh40k-act1-fizzo-01 = [action]Fizzo deftly catches the tabletop games box and squints happily at the warehouse tag.[/action]
    Well look at that, old Khres actually sent my new sets! And with a brand-new courier too. Welcome to Casey's Casino.
wh40k-act1-fizzo-02 = [thought]{ $origin ->
        [noble] A talking horse in a proprietor's suit. Nobody warned me about this at finishing school.
        [commissar] A hooved mutant running a gambling house. My internal manual just froze.
        [astra-militarum-commander] I have seen strange things in this sector, but a talking horse behind the desk is new.
        [navy-officer] The void holds plenty of oddities, yet this one dresses sharper than our boatswain.
        [sanctioned-psyker] Checking if this is a hallucination. Nope, completely real talking horse.
        [arbitrator] No violations at first glance. Aside from the proprietor being a horse.
        [ministorum-priest] Footfall confessions are definitely going to run long.
        [crime-lord] I respect the style. Nobody expects the casino boss to be a horse.
       *[other] You stare at the casino owner and briefly lose your words: standing before you is a talking horse in a suit.
    }[/thought]
wh40k-act1-fizzo-02-c1 = Forgive me, I have to ask. Are you really a talking horse running a casino?
wh40k-act1-fizzo-02-r1 = Ha! I love honest guests who do not pretend they hand chessboards to a hooved casino owner every morning.
wh40k-act1-fizzo-02-c2 = Khres warned me you were unusual, yet I still was not quite ready for this.
wh40k-act1-fizzo-02-r2 = Sneaky old Khres! Always sends newcomers out here without warning just to watch their jaws drop.
wh40k-act1-fizzo-scene-wait = [action]Fizzo glances dramatically left and right, swings back toward you, and bursts into a booming horse laugh.[/action]
wh40k-act1-fizzo-scene-laugh = Neigh-ha-ha! You should see your face!
wh40k-act1-fizzo-04 = Whew, needed that. Relax, parcel received, you can report right back to Khres that delivery is complete. If you are in a hurry to catch the shuttle back, I will not hold you. Or if you have a minute, I can tell you how I ended up running this place.
wh40k-act1-fizzo-04-c-story = Tell me. How does a mutant like you not only survive in the Imperium, but own a casino?
wh40k-act1-fizzo-04-c-leave = Thanks, though Khres is waiting on my report. I will stop by to chat another time.
wh40k-act1-fizzo-leave-01 = Fair enough, work comes first. Give Khres my best, and once your errands settle down, swing back to Casey's Casino just to unwind. Brand-new dice mean fresh luck!
wh40k-act1-fizzo-05 = [action]Fizzo sets the box on the edge of the table and turns thoughtful for a moment.[/action]
    On any core Imperial world they would have thrown me on a pyre before I ever learned to count cards.
wh40k-act1-fizzo-06 = Nobody remembers where I came from anymore. An old gene-vat mishap on a frontier barge, a runaway menagerie, or a cruel joke of the void, pick whichever story you prefer. What matters is that years ago I washed up half-dead in Footfall's cargo holds.
wh40k-act1-fizzo-07 = I figured somebody would put a bolt in me that very first night. Yet Footfall is a strange kind of haven. Out here on the edge of Koronus, folks do not care about hooves as long as you haul your weight and never cheat your neighbors.
wh40k-act1-fizzo-08 = Started out hauling crates for Khres Van himself, then worked the floor, broke up drunken void-hand brawls, and fixed half the old tables. When old Casey decided to retire, he sold the lease to me instead of the highborn sharks from the upper decks.
wh40k-act1-fizzo-09 = I kept his sign up above the door. Guests remember the road to Casey's, and a good host never forces regulars to relearn the entrance. Folks come here because the house plays fair, nobody gets shot in the back, and nobody points fingers at someone who does not match a recruitment poster.
wh40k-act1-fizzo-10 = [action]Fizzo gives you a warm nod.[/action]
    So Footfall took me in, and I keep the lights warm and the games honest in return. Thanks for hauling the parcel out here. Head back to Khres for your stamped slip, and stop by anytime!

# ===== Part 5: Sera Holt (Medbay) =====

wh40k-story-med-bed-name = ward medical bed
wh40k-story-med-bed-desc = An assigned medbay ward bed holding an injured patient.
ent-Wh40kQuestMedicalBed = { wh40k-story-med-bed-name }
    .desc = { wh40k-story-med-bed-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-optable-name = operating table
wh40k-story-med-optable-desc = A prepared surgical operating table in Footfall's medbay.
ent-Wh40kQuestOperatingTable = { wh40k-story-med-optable-name }
    .desc = { wh40k-story-med-optable-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-chemdispenser-name = training chemical dispenser
wh40k-story-med-chemdispenser-desc = An automated reagent dispenser loaded with full cartridges of Silicon, Carbon, Oxygen, and Phosphorus.
ent-Wh40kQuestChemDispenser = { wh40k-story-med-chemdispenser-name }
    .desc = { wh40k-story-med-chemdispenser-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-patient-brute-name = wounded loader
wh40k-story-med-patient-brute-desc = A dock worker with puncture wounds, cuts, and active bleeding. Scan with the health analyzer and bandage up.
ent-MobWH40KStoryPatientBrute = { wh40k-story-med-patient-brute-name }
    .desc = { wh40k-story-med-patient-brute-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-patient-burn-name = burned technician
wh40k-story-med-patient-burn-desc = A technician suffering heavy thermal burns and electric shock. Needs regenerative mesh.
ent-MobWH40KStoryPatientBurn = { wh40k-story-med-patient-burn-name }
    .desc = { wh40k-story-med-patient-burn-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-patient-poison-name = poisoned deckhand
wh40k-story-med-patient-poison-desc = A crewman suffering toxic poisoning and oxygen deprivation. Needs anti-toxin and asphyxiation treatment.
ent-MobWH40KStoryPatientPoison = { wh40k-story-med-patient-poison-name }
    .desc = { wh40k-story-med-patient-poison-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-patient-combo-name = injured docker
wh40k-story-med-patient-combo-desc = A docker with bruises, burns, and bleeding after a deck accident. Scan and treat completely.
ent-MobWH40KStoryPatientCombo = { wh40k-story-med-patient-combo-name }
    .desc = { wh40k-story-med-patient-combo-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-pen-dylovene-name = dylovene autoinjector
wh40k-story-med-pen-dylovene-desc = A single-use medical autoinjector filled with anti-toxin for treating poison.
ent-Wh40kQuestMedipenDylovene = { wh40k-story-med-pen-dylovene-name }
    .desc = { wh40k-story-med-pen-dylovene-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-pen-dexalin-name = dexalin autoinjector
wh40k-story-med-pen-dexalin-desc = A single-use medical autoinjector that rapidly relieves oxygen loss and asphyxiation.
ent-Wh40kQuestMedipenDexalin = { wh40k-story-med-pen-dexalin-name }
    .desc = { wh40k-story-med-pen-dexalin-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-analyzer-name = medbay health analyzer
wh40k-story-med-analyzer-desc = A portable medical scanner issued by Doctor Sera Holt. Reveals a patient's exact damage types.
ent-Wh40kQuestLoanHealthAnalyzer = { wh40k-story-med-analyzer-name }
    .desc = { wh40k-story-med-analyzer-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-triage-kit-name = duty triage medkit
wh40k-story-med-triage-kit-desc = A stocked medical kit containing gauze, bruise packs, regenerative mesh, and dylovene and dexalin autoinjectors.
ent-Wh40kQuestLoanTriageMedkit = { wh40k-story-med-triage-kit-name }
    .desc = { wh40k-story-med-triage-kit-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-burned-lungs-name = scorched lungs
wh40k-story-med-burned-lungs-desc = Severely burned lungs ruined by superheated steam. Must be removed.
ent-Wh40kQuestBurnedLungs = { wh40k-story-med-burned-lungs-name }
    .desc = { wh40k-story-med-burned-lungs-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-healthy-lungs-name = healthy donor lungs
wh40k-story-med-healthy-lungs-desc = Prepared healthy human lungs ready for urgent transplant.
ent-Wh40kQuestHealthyLungs = { wh40k-story-med-healthy-lungs-name }
    .desc = { wh40k-story-med-healthy-lungs-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-surgery-patient-name = steam-burned worker
wh40k-story-med-surgery-patient-desc = A boiler deck casualty strapped to the operating table. Requires an immediate lung transplant.
ent-MobWH40KStorySurgeryPatient = { wh40k-story-med-surgery-patient-name }
    .desc = { wh40k-story-med-surgery-patient-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-surgery-kit-name = Sera Holt's surgical kit
wh40k-story-med-surgery-kit-desc = A complete sterile thoracic surgery kit packed alongside healthy donor lungs.
ent-Wh40kQuestLoanSurgeryKit = { wh40k-story-med-surgery-kit-name }
    .desc = { wh40k-story-med-surgery-kit-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-beaker-name = medbay laboratory beaker
wh40k-story-med-beaker-desc = A clean graduated beaker for reagent synthesis in the chemistry lab.
ent-Wh40kQuestLoanBeaker = { wh40k-story-med-beaker-name }
    .desc = { wh40k-story-med-beaker-desc }
    .suffix = WH40K, Story, Medical

wh40k-story-med-recipe-paper-name = Dermaline synthesis instructions
wh40k-story-med-recipe-paper-desc = Clear step-by-step directions from Doctor Sera Holt on synthesizing Dermaline.
ent-Wh40kQuestChemRecipePaper = { wh40k-story-med-recipe-paper-name }
    .desc = { wh40k-story-med-recipe-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-story-med-paper-name = evaluation from Doctor Sera Holt
wh40k-story-med-paper-desc = A crisp medical record bearing a dry commendation, Doctor Sera Holt's signature, and the blue Chief Medical Officer seal.
ent-Wh40kQuestMedicalReferencePaper = { wh40k-story-med-paper-name }
    .desc = { wh40k-story-med-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-quest-act1-meet-med-title = Meet the Chief Medical Officer
wh40k-quest-act1-meet-med-summary = Maris Veyra wrote off another chunk of your debt, granted permanent Medical and Chemistry access, and sent you to Doctor Sera Holt. Head to her office in Medbay and report in.
wh40k-quest-act1-meet-med-location = Footfall, Medbay (Chief Medical Officer's office)
wh40k-quest-act1-med-receiver = Doctor Sera Holt
wh40k-quest-act1-meet-med-obj-talk = Speak with Doctor Sera Holt

wh40k-quest-act1-med-q1-title = Ward Triage
wh40k-quest-act1-med-q1-summary = Four injured patients are waiting on the ward beds with different kinds of trauma. Scan each one with the health analyzer, apply the right supplies from the medkit, and heal all four completely.
wh40k-quest-act1-med-q1-obj-patients = Heal the patients on the ward beds

wh40k-quest-act1-med-q2-title = Emergency Lung Transplant
wh40k-quest-act1-med-q2-summary = A worker with scorched lungs is on the operating table. You have five minutes: open the ribcage, remove only the scorched lungs, implant the healthy donor lungs, and close the incision. The surgeon beside the table will guide each step.
wh40k-quest-act1-med-q2-obj-surgery = Replace the scorched lungs and close the incision

wh40k-quest-act1-med-q3-title = Dermaline Synthesis in Chemistry
wh40k-quest-act1-med-q3-summary = Prepare at least 30u of Dermaline in the chemistry lab using Sera Holt's recipe (Silicon + Carbon -> Kelotane, then + Oxygen + Phosphorus -> Dermaline) and take the filled beaker.
wh40k-quest-act1-med-q3-obj-dermaline = Synthesize at least 30u of Dermaline

wh40k-quest-act1-report-med-title = Report to Maris on Medbay
wh40k-quest-act1-report-med-summary = Doctor Sera Holt signed your medical evaluation and stamped it with the Chief Medical Officer seal. Return to Maris Veyra in Administration.
wh40k-quest-act1-report-med-receiver = Maris Veyra
wh40k-quest-act1-report-med-obj-talk = Report back to Maris Veyra

wh40k-act1-surgeon-hint-0 = The patient is on the table and the clock is ticking! Take the scalpel from the kit and click the patient to open the surgery menu. Select "Open Incision" on the torso: scalpel, then retractor, then hemostat.
wh40k-act1-surgeon-hint-1 = Incision is open and clamped, good! Next run "Open Ribcage": use the electric bone saw, then the retractor.
wh40k-act1-surgeon-hint-2 = The ribcage is open. Select "Remove Lungs" and use the hemostat to clamp the internal bleeders, then use it again to remove the lungs. Leave the other organs alone!
wh40k-act1-surgeon-hint-3 = The scorched lungs are out and the pulse is holding! Select "Insert Lungs", hold the donor lungs from your kit to insert them, then use the cautery to secure them.
wh40k-act1-surgeon-hint-4 = Donor lungs are seated! Finish up with "Close Incision": retractor to close the bones, bone gel, and cautery to seal the cut.

wh40k-act1-maris-cargo-01 = [action]Maris takes Khres Van's form from you, inspects the neat red Quartermaster seal, and reads through the lines with an amused smile.[/action]
wh40k-act1-maris-cargo-02 = Classic Khres. He writes that you delivered parcels faster than his loaders, never dropped a single crate, and even visited Fizzo at the casino without racking up a new roulette debt.
wh40k-act1-maris-cargo-03 = He even added a postscript offering to hire you as his chief courier if the other departments fail to appreciate you. How was working with the old man and taking that trip?
wh40k-act1-maris-cargo-03-c1 = Khres is a great boss, though Fizzo's laugh is going to echo in my head for a while.
wh40k-act1-maris-cargo-03-r1 = Once you hear Fizzo laugh, you never mistake it for anyone else. Glad everything went cleanly.
wh40k-act1-maris-cargo-03-c2 = Straightforward work, real stamp. Where does my debt stand now?
wh40k-act1-maris-cargo-03-r2 = I appreciate getting straight to business. Let me enter it into the bank ledger.
wh40k-act1-maris-cargo-04 = [action]Maris enters the credit on her terminal, and a confirmation flashes on the screen.[/action]
    Another [strong]twenty percent[/strong] off your remaining balance. Solid progress.
wh40k-act1-maris-cargo-04b = [thought]{ $debt ->
        [0] Zero? Looks like the debt is completely cleared.
       *[other] The PDA pings again: [strong]{ $debt }[/strong] thrones left. Steady progress.
    }[/thought]
wh40k-act1-maris-cargo-05 = Your next assignment calls less for brute strength and more for steady hands and discipline. Our Chief Medical Officer, Doctor [strong]Sera Holt[/strong], is desperately short on help.
wh40k-act1-maris-cargo-06 = Fair warning: Sera is strict and sharp-tongued, because half of Footfall's lives rest on her shoulders. I am writing permanent Medical and Chemistry access onto your card now.
wh40k-act1-maris-cargo-07 = Sera Holt's office sits just past the main Medbay airlock. The marker is already in your PDA. Do not keep her waiting.

wh40k-act1-sera-restart-choice = Something went wrong or I lost the supplies. Can we restart this task?
wh40k-act1-sera-restart-reply = In medicine it is always better to redo things cleanly than clean up the wreckage later. Resetting the setup and issuing a fresh kit. Focus and start over.
wh40k-act1-sera-back-choice = Everything is under control, heading back to work.

wh40k-act1-sera-intro-01 = [action]The Chief Medical Officer lifts her gaze from a clipboard, sizes you up with a sharp clinical stare, and cuts straight to the point.[/action] So. You are the debtor Maris Veyra sent over?
wh40k-act1-sera-intro-02 = Yes, Doctor Holt. Maris said you were short on hands in the ward.
wh40k-act1-sera-intro-03 = I am short on trained medicae, not random deckhands off the promenade. { $origin ->
        [astra-militarum-commander] Your file lists [strong]Astra Militarum[/strong]. You know field triage; I will teach the rest.
        [commissar] Your file lists [strong]Commissar[/strong] service. A steady nerve helps in here.
        [navy-officer] Your file lists [strong]Imperial Navy[/strong]. Hull burns and decompression are nothing new to you.
        [sanctioned-psyker] A [strong]sanctioned psyker[/strong]. Keep your thoughts out of my telemetry; we use scalpels here.
        [ministorum-priest] A [strong]Ministorum priest[/strong]. Prayers are fine, yet gauze stops the bleeding.
        [noble] Noble blood buys nothing in a triage bay, though steady hands still count.
        [crime-lord] A dark record, though at least you have probably seen blood before.
        [arbitrator] Former [strong]Arbitrator[/strong]. Good, that means you follow procedures.
       *[other] Still, on Footfall you work with what you get: if I wait for certified doctors, patients will not make it till morning.
    } Do blood and wounds bother you?
wh40k-act1-sera-intro-03-c1 = My hands are steady and I learn fast. Tell me what needs doing.
wh40k-act1-sera-intro-03-r1 = We will see soon enough. Good intentions never stabilized anyone's pulse.
wh40k-act1-sera-intro-03-c2 = I am no doctor, yet I will follow every instruction to the letter.
wh40k-act1-sera-intro-03-r2 = I respect honesty. Improvisation in a medbay kills faster than xenos ever could.
wh40k-act1-sera-intro-03b = [thought]{ $origin ->
        [astra-militarum-commander] Blood and antiseptic. Feels almost like a field aid post.
        [navy-officer] Monitor pings and cramped bulkheads. Just like sickbay on a ship.
        [sanctioned-psyker] Steady mind. This takes instruments, not the warp.
       *[other] Stay calm. Read the analyzer, read the labels, touch nothing extra.
    }[/thought]
wh40k-act1-sera-intro-04 = We start with basics: triage. In the next ward, four beds hold casualties with different trauma profiles: punctures and bleeding, thermal burns, toxin poisoning, and mixed injuries.
wh40k-act1-sera-intro-05 = I am issuing you a health analyzer and a duty medkit stocked with extra supplies: gauze and bruise packs for brute wounds, regenerative mesh, dylovene autoinjectors for toxins, and dexalin for oxygen loss.
wh40k-act1-sera-intro-06 = Scan each patient first so you know their exact injuries, heal all four back to full health, and report back here. Move.

wh40k-act1-sera-q1-active-01 = [action]Sera Holt keeps one eye on the vitals wall.[/action] Those four patients in the ward are still waiting. Scan them with the analyzer and match the right treatment to each injury. Tell me immediately if you misplaced the kit.
wh40k-act1-sera-q1-guide-choice = Remind me briefly which item treats which injury.
wh40k-act1-sera-q1-guide-reply = Gauze stops bleeding, bruise packs treat brute damage, regenerative mesh heals burns, dylovene clears toxins, dexalin restores oxygen. All of it is in the kit.
wh40k-act1-sera-q1-active-bye = Good. Do not stall, two of them are bleeding.

wh40k-act1-sera-q1-turnin-01 = [action]Sera checks the telemetry panel on her wall and gives a crisp nod.[/action] All four stabilized, clean readings across the board. I admit, I braced for far worse.
wh40k-act1-sera-q1-turnin-02 = No time for praise. They just hauled in a boiler deck worker in critical condition: a burst superheated steam line completely scorched his lungs.
wh40k-act1-sera-q1-turnin-03 = We are counting minutes now, five minutes tops while life support keeps him breathing. My hands are tied on emergency triage, so you are taking the operating table. Can you handle it?
wh40k-act1-sera-q1-turnin-03-c1 = I have never transplanted lungs before, yet I will do everything to save him.
wh40k-act1-sera-q1-turnin-03-r1 = Listen to the assistant beside the table, he will call out every tool step by step. Stay calm and do not pull out the wrong organ.
wh40k-act1-sera-q1-turnin-03-c2 = Five minutes for thoracic surgery? Give me the kit, I am already moving.
wh40k-act1-sera-q1-turnin-03-r2 = That is the pace I need. The duty surgeon is already standing by to talk you through every stage.
wh40k-act1-sera-q1-turnin-04 = Take this sterile surgical kit: scalpel, retractor, hemostat, electric bone saw, cautery, bone gel, and a pair of healthy donor lungs.
wh40k-act1-sera-q1-turnin-05 = Remember strictly: open the torso, spread the ribs, remove [strong]ONLY[/strong] the scorched lungs, implant the healthy donor lungs, and seal the incision completely. Remove any other organ or run out of time and we lose him.
wh40k-act1-sera-q1-turnin-06 = Run to the operating theatre just left of my office! The assistant is waiting at the table.

wh40k-act1-sera-q2-active-01 = Why are you standing here? There is a patient on the operating table and the timer is running! If you lost tools or tangled the steps, I can reset the procedure right now.
wh40k-act1-sera-q2-guide-choice = Remind me of the lung transplant sequence.
wh40k-act1-sera-q2-guide-reply = Incision on the torso, clamp bleeders, retract skin, saw the ribcage. Remove only the scorched lungs, implant the healthy donor lungs, and close up following the assistant's cues.
wh40k-act1-sera-q2-active-bye = Get back to the operating theatre and follow the assistant's cues!

wh40k-act1-sera-q2-failed-01 = [action]Sera exhales sharply and silences the flatline buzzer.[/action] We lost him. Either the clock ran out or you touched the wrong organ. Catch your breath, we are resetting the theatre so you can run the transplant cleanly.
wh40k-act1-sera-q2-retry-choice = Understood my mistake. Let me try the surgery again.
wh40k-act1-sera-q2-retry-reply = Good attitude. Tools and donor lungs are refreshed, patient is strapped to the table. Follow every single prompt from the assistant and watch your forceps.
wh40k-act1-sera-q2-later-choice = I need a moment, I will be back shortly.
wh40k-act1-sera-q2-later-reply = Alright. Just do not take long, the theatre cannot sit idle forever.

wh40k-act1-sera-q2-turnin-01 = [action]Sera looks up from the theatre telemetry, and for the first time genuine respect softens her voice.[/action] Donor lungs took hold, steady breathing, clean suture line. You just pulled a man back from the brink.
wh40k-act1-sera-q2-turnin-02 = Truth be told, half my interns drop their hemostat during their first organ swap. You beat the clock and never nicked a stray vessel.
wh40k-act1-sera-q2-turnin-03 = One last task left, no blood this time, just a clear head. Today's burn cases wiped out our Dermaline stock. Ever used a chemical dispenser before?
wh40k-act1-sera-q2-turnin-03-c1 = Mostly in theory. Give me the exact formula and I will get it mixed.
wh40k-act1-sera-q2-turnin-03-r1 = I wrote every step out on a sheet, takes two minutes at most. Just keep the ratios exact.
wh40k-act1-sera-q2-turnin-03-c2 = Chemistry is a mystery to me, though I can follow a written recipe.
wh40k-act1-sera-q2-turnin-03-r2 = Nothing intimidating about it, two clean reactions in one beaker. Everything is written down for you.
wh40k-act1-sera-q2-turnin-04 = There is a training chemical dispenser in the chemistry lab already loaded with the reagents you need: Silicon, Carbon, Oxygen, and Phosphorus. Your card opens the lab.
wh40k-act1-sera-q2-turnin-05 = Take this recipe sheet and two clean lab beakers. Mix at least thirty units of pure Dermaline and bring it back to me.
wh40k-act1-sera-q2-turnin-06 = If a ratio goes sideways, come straight back and we will reset the batch. Get to it.

wh40k-act1-sera-chem-recipe-content = SYNTHESIS RECIPE: DERMALINE (Severe Burn Treatment)
    Author: Doctor Sera Holt

    Goal: produce at least 30u of Dermaline inside a laboratory beaker.

    Step 1. Go to the training chemical dispenser in the chemistry lab and insert one of your lab beakers.
    Step 2. Dispense 10u Silicon and 10u Carbon into the beaker.
        They react immediately to form 20u Kelotane.
    Step 3. Into the same beaker, dispense 20u Oxygen and 20u Phosphorus.
        The reaction produces 60u of pure Dermaline.
    Step 4. Remove the filled beaker from the dispenser into your hands and return to Doctor Sera Holt.

    Note: if you mix the wrong reagents, talk to Sera Holt to restart the task.

wh40k-act1-sera-q3-active-01 = [action]Sera glances at the lab log.[/action] No Dermaline yet? Check the recipe note, at least 30 units in the beaker. Need me to reset the task?
wh40k-act1-sera-q3-guide-choice = Remind me of the Dermaline formula briefly.
wh40k-act1-sera-q3-guide-reply = One beaker: 10u Silicon and 10u Carbon for Kelotane, then 20u Oxygen and 20u Phosphorus. That yields 60u of pure Dermaline.
wh40k-act1-sera-q3-active-bye = Alright. Waiting on that beaker of Dermaline.

wh40k-act1-sera-q3-turnin-01 = [action]Sera holds the beaker up to the lamp to check its clarity and allows herself a rare, understated smile.[/action] Pure Dermaline, zero contamination. I did not expect that level of precision on a first run.
wh40k-act1-sera-q3-turnin-02 = Listen to me. Footfall is crawling with loudmouths who promise miracles until they see blood or lab glass and bolt for the door. You handled triage, surgery, and chemistry without complaining once.
wh40k-act1-sera-q3-turnin-03 = How does a real Medicae shift feel now that it is over?
wh40k-act1-sera-q3-turnin-03-c1 = Tense, especially in surgery, though I am glad we pulled him through.
wh40k-act1-sera-q3-turnin-03-r1 = Good answer. The day you stop worrying about the person on your table is the day you leave medicine.
wh40k-act1-sera-q3-turnin-03-c2 = At least now I finally know what half these bottles and scalpels do.
wh40k-act1-sera-q3-turnin-03-r2 = That knowledge might save your own life one day, or the person standing next to you.
wh40k-act1-sera-q3-turnin-04 = [action]Doctor Holt takes an official form, jots down several brisk, immaculate lines, signs her name, and presses down the blue Chief Medical Officer seal with a crisp click.[/action]
wh40k-act1-sera-q3-turnin-05 = Here is your evaluation for Maris Veyra, complete with my signature and the Chief Medical Officer stamp. I wrote exactly what I think, even went a little easier than usual.
wh40k-act1-sera-q3-turnin-06 = Take it to Administration. Do not fret if you misplace the sheet, Maris already has the log copy. And stay out of trouble, I would rather not see you back here on my operating table.

wh40k-act1-sera-post-report-01 = [action]Sera gives a brief nod without looking up from her clipboard.[/action] You still need to bring that evaluation to Maris Veyra.
wh40k-act1-sera-post-report-c1 = How is the boiler deck worker doing?
wh40k-act1-sera-post-report-r1 = Awake and steady saturation. As long as he stays off steam valves for a week, he will walk out fine.
wh40k-act1-sera-post-report-c2 = Did Maris definitely get the copy?
wh40k-act1-sera-post-report-r2 = Sent over the internal line right after stamping. Still, hang onto the original; Maris likes neat paperwork.
wh40k-act1-sera-post-report-bye = Heading to Maris now.

wh40k-act1-maris-during-med-01 = [action]Maris looks up from her ledger.[/action] Sera Holt has not sent your evaluation yet. Need something?
wh40k-act1-maris-during-med-c1 = Remind me where Doctor Holt's office is.
wh40k-act1-maris-during-med-r1 = Medbay lies west off the main corridor. The Chief Medical Officer's office sits just past the reception airlock.
wh40k-act1-maris-during-med-c2 = How much debt is left?
wh40k-act1-maris-during-med-r2 = { $debt ->
        [0] Zero. Your debt is completely cleared.
       *[other] The ledger currently lists [strong]{ $debt }[/strong] thrones. Finish Medbay and we cut another twenty percent.
    }
wh40k-act1-maris-during-med-c3 = What is life like on Footfall?
wh40k-act1-maris-during-med-r3 = Loud, cramped, and expensive. Keep your head down and your hands out of other people's pockets and you will survive the shift.
wh40k-act1-maris-during-med-bye-choice = Heading back to Medbay.
wh40k-act1-maris-during-med-bye = Good luck. Do not keep Sera waiting.

wh40k-act1-sera-paper-content = MEDICAL EVALUATION AND ENDORSEMENT

    To: Maris Veyra, Footfall Administration
    From: Doctor Sera Holt, Chief Medical Officer

    Be advised that the debtor assigned by your office has completed full Medicae department duties.
    Assessment summary:
    1. Ward Triage: all four casualties stabilized, proper treatments chosen without a single attempt to wrap a burn in a bandage.
    2. Operating Theatre: emergency lung transplant completed inside five minutes. Steady pulse, steady hands, zero extra organs removed from the patient (already placing this trainee ahead of half our previous applicants).
    3. Chemistry Lab: synthesized pure Dermaline with zero explosions, fires, or calls to the crematorium.

    Verdict: rare example of a competent pair of hands. Apply their debt reduction without delay.

    Signed: Doctor Sera Holt
    { "[Chief Medical Officer Seal of Footfall]" }

# ===== Part 6: Omicron-7 Khepra (Engineering) =====

wh40k-story-eng-techfab-name = Khepra's calibration techfab
wh40k-story-eng-techfab-desc = A dedicated engineering techfab loaded strictly with the schematics required for Magos Omicron-7 Khepra's work order.
ent-Wh40kQuestEngineeringTechFab = { wh40k-story-eng-techfab-name }
    .desc = { wh40k-story-eng-techfab-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-steel-name = stamped requisition steel
wh40k-story-eng-steel-desc = Engineering steel sheets bearing the Mechanicus cog stamp. Accepted only by Khepra's calibration techfab.
ent-Wh40kQuestSteelStack = { wh40k-story-eng-steel-name }
    .desc = { wh40k-story-eng-steel-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-glass-name = stamped requisition glass
wh40k-story-eng-glass-desc = Technical glass sheets bearing the Mechanicus cog stamp. Accepted only by Khepra's calibration techfab.
ent-Wh40kQuestGlassStack = { wh40k-story-eng-glass-name }
    .desc = { wh40k-story-eng-glass-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-plastic-name = stamped requisition plastic
wh40k-story-eng-plastic-desc = Polymer plastic sheets bearing the Mechanicus cog stamp. Accepted only by Khepra's calibration techfab.
ent-Wh40kQuestPlasticStack = { wh40k-story-eng-plastic-name }
    .desc = { wh40k-story-eng-plastic-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-broken-light-name = burned-out Kasballica fixture
wh40k-story-eng-broken-light-desc = A shattered, flickering wall lamp inside the Kasballica quarters. Replace it using your issued light replacer.
ent-Wh40kQuestBrokenLight = { wh40k-story-eng-broken-light-name }
    .desc = { wh40k-story-eng-broken-light-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-light-replacer-name = ritual light replacer
wh40k-story-eng-light-replacer-desc = An Adeptus Mechanicus light replacer loaded with consecrated tubes for restoring illumination in Kasballica.
ent-Wh40kQuestLoanLightReplacer = { wh40k-story-eng-light-replacer-name }
    .desc = { wh40k-story-eng-light-replacer-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-conduit-name = sparking distribution conduit
wh40k-story-eng-conduit-desc = An unstable power node with an agitated Machine Spirit. Repair sequence: screwdriver, wirecutter, multitool.
ent-Wh40kQuestFaultyConduit = { wh40k-story-eng-conduit-name }
    .desc = { wh40k-story-eng-conduit-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-belt-name = Mechanicus acolyte utility belt
wh40k-story-eng-belt-desc = An engineering belt stocked with a screwdriver, wirecutter, multitool, wrench, crowbar, and welder for conduit calibration.
ent-Wh40kQuestLoanEngiBelt = { wh40k-story-eng-belt-name }
    .desc = { wh40k-story-eng-belt-desc }
    .suffix = WH40K, Story, Engineering

wh40k-story-eng-paper-name = technical certificate from Omicron-7 Khepra
wh40k-story-eng-paper-desc = A perforated Adeptus Mechanicus slip bearing a technical assessment, Magos Omicron-7 Khepra's signature, and the gold Chief Engineer seal.
ent-Wh40kQuestEngineeringReferencePaper = { wh40k-story-eng-paper-name }
    .desc = { wh40k-story-eng-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-quest-act1-meet-eng-title = Audience with Magos Khepra
wh40k-quest-act1-meet-eng-summary = Maris Veyra wrote off another chunk of your debt, granted permanent Engineering and Atmospherics access, and directed you to Magos Omicron-7 Khepra. Report to Engineering.
wh40k-quest-act1-meet-eng-location = Footfall, Engineering bay
wh40k-quest-act1-eng-receiver = Magos Omicron-7 Khepra
wh40k-quest-act1-meet-eng-obj-talk = Speak with Omicron-7 Khepra

wh40k-quest-act1-eng-q1-title = Techfab Production Order
wh40k-quest-act1-eng-q1-summary = Load the issued materials into the calibration techfab beside Engineering, fabricate all 10 items, and hand them to Magos Omicron-7 Khepra (by clicking items on him or handing in via dialogue).
wh40k-quest-act1-eng-q1-obj-airtank = Hand in air tanks
wh40k-quest-act1-eng-q1-obj-toolbox = Hand in toolbox (emergency or mechanical)
wh40k-quest-act1-eng-q1-obj-wrench = Hand in wrench
wh40k-quest-act1-eng-q1-obj-crowbar = Hand in green crowbar
wh40k-quest-act1-eng-q1-obj-screwdriver = Hand in screwdriver
wh40k-quest-act1-eng-q1-obj-ledtube = Hand in LED light tubes

wh40k-quest-act1-eng-q2-title = Restore Lighting in Kasballica
wh40k-quest-act1-eng-q2-summary = Five wall lights have failed inside the Kasballica quarters. Use the issued light replacer on all five broken fixtures and return to Omicron-7 Khepra.
wh40k-quest-act1-eng-q2-location = Footfall, Kasballica quarters
wh40k-quest-act1-eng-q2-obj-lights = Replace broken lights inside Kasballica

wh40k-quest-act1-eng-q3-title = Appease the Machine Spirits
wh40k-quest-act1-eng-q3-summary = Five distinct units are failing across Engineering and Atmospherics: a shield relay, an RTG unit, a power control box, a thermomachine, and a gas condenser. Follow each unit's prompts to repair them.
wh40k-quest-act1-eng-q3-obj-shield-relay = Repair the shield relay (west Engineering)
wh40k-quest-act1-eng-q3-obj-rtg-unit = Repair the RTG power unit (east, north bay)
wh40k-quest-act1-eng-q3-obj-power-control = Repair the power control box (east, south bay)
wh40k-quest-act1-eng-q3-obj-atmos-thermo = Repair the thermomachine (Atmospherics)
wh40k-quest-act1-eng-q3-obj-atmos-condenser = Repair the gas condenser (gas mixing bay)

wh40k-quest-act1-report-eng-title = Report to Maris on Engineering
wh40k-quest-act1-report-eng-summary = Magos Omicron-7 Khepra signed your technical certificate and stamped it with the Chief Engineer seal. Return to Maris Veyra in Administration.
wh40k-quest-act1-report-eng-receiver = Maris Veyra
wh40k-quest-act1-report-eng-obj-talk = Report back to Maris Veyra

wh40k-story-eng-shield-relay-name = faulty shield relay
wh40k-story-eng-shield-relay-desc = A distribution relay for the shield grid with a burnt contact. Needs a screwdriver, wirecutters, and a multitool.
wh40k-story-eng-rtg-unit-name = damaged RTG unit
wh40k-story-eng-rtg-unit-desc = A backup thermoelectric generator with a cracked casing and drifted calibration. Needs a crowbar, welder, and multitool.
wh40k-story-eng-power-control-name = loose power control box
wh40k-story-eng-power-control-desc = A power-line controller rattling off its bolts with bus noise. Needs a wrench, screwdriver, and multitool.
wh40k-story-eng-atmos-thermo-name = faulty thermomachine
wh40k-story-eng-atmos-thermo-desc = An atmospheric heater with a hissing seam and loose flange. Needs a screwdriver, welder, and wrench.
wh40k-story-eng-atmos-condenser-name = jammed gas condenser
wh40k-story-eng-atmos-condenser-desc = A mixing-line condenser with a stuck cover and a shorted sensor lead. Needs a crowbar, wirecutters, and wrench.

ent-Wh40kQuestFaultyShieldRelay = { wh40k-story-eng-shield-relay-name }
    .desc = { wh40k-story-eng-shield-relay-desc }
    .suffix = WH40K, Story, Engineering
ent-Wh40kQuestFaultyRtgUnit = { wh40k-story-eng-rtg-unit-name }
    .desc = { wh40k-story-eng-rtg-unit-desc }
    .suffix = WH40K, Story, Engineering
ent-Wh40kQuestFaultyPowerControl = { wh40k-story-eng-power-control-name }
    .desc = { wh40k-story-eng-power-control-desc }
    .suffix = WH40K, Story, Engineering
ent-Wh40kQuestFaultyAtmosThermo = { wh40k-story-eng-atmos-thermo-name }
    .desc = { wh40k-story-eng-atmos-thermo-desc }
    .suffix = WH40K, Story, Engineering
ent-Wh40kQuestFaultyAtmosCondenser = { wh40k-story-eng-atmos-condenser-name }
    .desc = { wh40k-story-eng-atmos-condenser-desc }
    .suffix = WH40K, Story, Engineering

wh40k-act1-khepra-q1-accept-item = Component logged into the Omnissiah's ledger. Calibration within tolerance.
wh40k-act1-khepra-q1-handin-choice = Crafted items are in my inventory. Log them against the order.
wh40k-act1-khepra-q1-handin-empty = [action]The scanner goes dark.[/action] No new parts logged. Check the order on your PDA. Keep the parts in your hands, pockets, backpack or belt.
wh40k-act1-khepra-q1-handin-reply = [action]The magos's mechadendrite flashes with a brief scan pulse.[/action] Scan complete. Accepted components have been logged to the work order. Check your PDA for remaining units.

wh40k-act1-conduit-need-screwdriver = The housing is sealed and sparking. Open the panel with a screwdriver first.
wh40k-act1-conduit-need-wirecutter = Housing is open with a shorted lead inside. Snip the damaged wire with wirecutters.
wh40k-act1-conduit-need-multitool = Wiring is clear, yet the signal is drifting. Finish calibration with a multitool.
wh40k-act1-conduit-step-1 = Panel opened! Now cut the shorted wire with wirecutters.
wh40k-act1-conduit-step-2 = Short cleared! Now calibrate the Machine Spirit with a multitool.
wh40k-act1-conduit-step-3 = Machine Spirit appeased! Distribution conduit stabilized.

wh40k-act1-eng-shield-need-1 = The shield relay is sealed. Remove the cover with a screwdriver.
wh40k-act1-eng-shield-need-2 = A jumper inside is scorched. Cut the shorted lead with wirecutters.
wh40k-act1-eng-shield-need-3 = Line is clear, yet the phase drifts. Calibrate the relay with a multitool.
wh40k-act1-eng-shield-done-1 = Cover removed. Now snip the shorted lead with wirecutters.
wh40k-act1-eng-shield-done-2 = Short cleared! Balance the phase with a multitool.
wh40k-act1-eng-shield-done-3 = Shield relay online! Grid load is holding steady.

wh40k-act1-eng-rtg-need-1 = The RTG casing is warped from heat. Pry it open with a crowbar.
wh40k-act1-eng-rtg-need-2 = There is a crack in the housing. Weld the seam (wear the goggles from your belt).
wh40k-act1-eng-rtg-need-3 = Casing is sealed, output is off-spec. Calibrate it with a multitool.
wh40k-act1-eng-rtg-done-1 = Casing open. Weld the damaged seam shut.
wh40k-act1-eng-rtg-done-2 = Seam welded! Finish calibration with a multitool.
wh40k-act1-eng-rtg-done-3 = RTG humming steadily! Power indicator is green.

wh40k-act1-eng-ctrl-need-1 = The control box rattled loose. Tighten the bolts with a wrench.
wh40k-act1-eng-ctrl-need-2 = Housing is anchored; open the terminal block with a screwdriver.
wh40k-act1-eng-ctrl-need-3 = Terminals are clear, controller is faulted. Reset it with a multitool.
wh40k-act1-eng-ctrl-done-1 = Control box secured. Open the terminal block with a screwdriver.
wh40k-act1-eng-ctrl-done-2 = Terminal block open. Reset the controller with a multitool.
wh40k-act1-eng-ctrl-done-3 = Power control box synced! All buses are green.

wh40k-act1-eng-thermo-need-1 = The thermomachine service panel is screwed shut. Open it with a screwdriver.
wh40k-act1-eng-thermo-need-2 = A heat exchanger seam is leaking. Weld it shut (wear eye protection).
wh40k-act1-eng-thermo-need-3 = Seam is tight, flange is loose. Bolt it down with a wrench.
wh40k-act1-eng-thermo-done-1 = Panel open. Weld the leaking seam.
wh40k-act1-eng-thermo-done-2 = Leak welded! Tighten the flange with a wrench.
wh40k-act1-eng-thermo-done-3 = Thermomachine back at operating temperature!

wh40k-act1-eng-cond-need-1 = The condenser hood is jammed. Pry it open with a crowbar.
wh40k-act1-eng-cond-need-2 = A sensor lead is pinched. Snip the shorted wire with wirecutters.
wh40k-act1-eng-cond-need-3 = Wiring is clear; tighten the line coupling with a wrench.
wh40k-act1-eng-cond-done-1 = Hood removed. Cut the pinched sensor lead with wirecutters.
wh40k-act1-eng-cond-done-2 = Lead cleared! Tighten the condenser coupling with a wrench.
wh40k-act1-eng-cond-done-3 = Gas condenser stabilized! Flow is nominal.

wh40k-act1-kasballica-officer-eng-q2-01 = [action]The Kasballica officer eyes the light replacer in your hand.[/action] Khepra send you? Lights have been dying for days. Do your job and keep out from behind the counter.
wh40k-act1-kasballica-officer-eng-q2-c1 = Just the five burnt fixtures, no extra questions.
wh40k-act1-kasballica-officer-eng-q2-r1 = Good. Keep it clean and nobody gets in your way.
wh40k-act1-kasballica-officer-eng-q2-c2 = Do the fixtures go out here often?
wh40k-act1-kasballica-officer-eng-q2-r2 = Everything on Footfall is old. Long as the tech-priest honors the contract, we pay and stay quiet.

wh40k-act1-shieldcoreattendant-eng-q3-chat = The shield relay by the west SMES is sparking again. Fix it before the field drops.
wh40k-act1-atmoscylindertech-eng-q3-chat = The thermomachine and condenser in Atmospherics need work. Bring a welder and wrench.

wh40k-act1-maris-med-01 = [action]Maris accepts the crisp medical evaluation, glances at the blue Chief Medical Officer seal, and lets out a pleased smile.[/action]
wh40k-act1-maris-med-02 = Doctor Sera Holt actually wrote a compliment, which counts as a station miracle on Footfall. Zero attempts to wrap a burn in gauze, a lung transplant with no extra organs removed, and chemistry without calling the crematorium.
wh40k-act1-maris-med-03 = I have not seen her call anyone a competent pair of hands in years. How was working under our chief doctor?
wh40k-act1-maris-med-03-c1 = Intense, especially in the operating room, yet Sera knows her craft.
wh40k-act1-maris-med-03-r1 = That is why our medbay is still standing. Glad you two managed to get along.
wh40k-act1-maris-med-03-c2 = I held up my end of the bargain. How much debt is left?
wh40k-act1-maris-med-03-r2 = Updating the ledger right now. You are cutting that balance down fast.
wh40k-act1-maris-med-04 = [action]Maris confirms the entry on her console.[/action] Another twenty percent off your remaining debt balance. Most of the road is behind you now.
wh40k-act1-maris-med-04b = [thought]{ $debt ->
        [0] Zero? Looks like the debt is completely cleared.
       *[other] The PDA pings quietly: [strong]{ $debt }[/strong] thrones left. A couple more shifts and the debt is behind me.
    }[/thought]
wh40k-act1-maris-med-05 = Next up takes both steady hands and a clear head. Footfall's Chief Engineer, Magos [strong]Omicron-7 Khepra[/strong] of the Adeptus Mechanicus, has work waiting.
wh40k-act1-maris-med-06 = Do not argue with the tech-priest about Machine Spirits and follow his protocols to the letter. Writing permanent Engineering and Atmospherics access onto your card now.
wh40k-act1-maris-med-07 = Khepra is stationed in the Engineering bay by the power banks. Your PDA waypoint is live, head on over.

wh40k-act1-khepra-restart-choice = Protocol disrupted or supplies lost. Requesting task reinitialization.
wh40k-act1-khepra-restart-reply = [action]The magos's vox-grille clicks a reset relay.[/action] Reset request acknowledged. Weakness of flesh accounted for in tolerance margin. Benches and materials reinitialized. Resume procedure.
wh40k-act1-khepra-back-choice = Protocol underway, returning to work.

wh40k-act1-khepra-intro-01 = [action]The magos's vox-grille emits a brief binharic crackle as his ocular lenses click into sharp focus on you.[/action] Praise the Omnissiah. Identification confirmed: biological unit bearing an administrative debt encumbrance.
wh40k-act1-khepra-intro-02 = Greetings, Magos Khepra. Maris Veyra sent me to assist the Engineering department.
wh40k-act1-khepra-intro-03 = Flesh is weak, imprecise, and prone to fatigue, yet a shortage of servitors necessitates recruiting unaugmented labor. { $origin ->
        [astra-militarum-commander] An Astra Militarum [strong]command[/strong] file is logged. Let us test whether tactics transfer to a lathe.
        [commissar] [strong]Commissar[/strong] profile detected. Shouting at a techfab yields zero output; work precisely.
        [crime-lord] A shadow dossier does not override schematics. Nothing to steal here except tolerances.
        [ministorum-priest] A servant of the Ecclesiarchy. Your canticles differ from binary, yet diligence is welcome.
        [navy-officer] [strong]Imperial Navy[/strong] officer profile. Deck machinery familiarity is likely above baseline.
        [noble] Noble lineage does not lower metal resistance. Manipulator dexterity will be tested empirically.
        [sanctioned-psyker] [strong]Psyker[/strong] clearance logged. Keep the warp well away from my relays.
        [arbitrator] [strong]Arbitrator[/strong] profile. Protocol obedience improves success forecast by nineteen percent.
       *[other] Evaluating baseline suitability for fabrication rites.
    } Will you obey sacred schematics without deviation?
wh40k-act1-khepra-intro-03-c1 = Acknowledged. State the specification, Magos, I will build it to exact tolerance.
wh40k-act1-khepra-intro-03-r1 = Acceptable response. Absence of superfluous ego reduces lathe malfunction probability by forty-two percent.
wh40k-act1-khepra-intro-03-c2 = I know little of tech-priest rites, yet I can handle machinery.
wh40k-act1-khepra-intro-03-r2 = Humility logged in protocol. Precision of manipulators is required from you; I shall recite the canticles to the Machine Spirits myself.
wh40k-act1-khepra-intro-03b = [thought]{ $origin ->
        [navy-officer] Ozone and humming power banks. First room on this station that feels familiar.
        [sanctioned-psyker] That binharic vox-scrape grates right behind the eyes. Better not argue about machines.
       *[other] Keep the tools steady and read every label on the lathe.
    }[/thought]
wh40k-act1-khepra-intro-04 = Directive one: a fabrication order on the engineering techfab adjacent to my sector. I have allocated a dedicated calibration lathe and issued stamped sheets of steel, glass, and plastic with a calculated surplus.
wh40k-act1-khepra-intro-05 = Load the materials into the calibration techfab and produce exactly ten components: four air tanks, one toolbox, one wrench, one green crowbar, one screwdriver, and two LED light tubes.
wh40k-act1-khepra-intro-06 = All outputs from the calibration lathe are bound to requisition tracking. Hand finished components to me directly by clicking them on my chassis, or submit batches through our dialogue link.
wh40k-act1-khepra-intro-07 = The full manifest is uploaded to your PDA cogitator. Should raw stock be misallocated, request a protocol reset. Begin for the glory of the Machine God.

wh40k-act1-khepra-q1-active-01 = [action]The magos's oculars blink steady amber.[/action] The ten-unit production order remains incomplete. Hand calibration techfab items directly to me or submit your inventory batch now.
wh40k-act1-khepra-q1-guide-choice = Remind me where the techfab is and what needs fabricating.
wh40k-act1-khepra-q1-guide-reply = The calibration techfab stands west of my post. Batch: 4 air tanks, 1 toolbox, 1 wrench, 1 green crowbar, 1 screwdriver, and 2 LED light tubes.
wh40k-act1-khepra-q1-active-bye = Continue fabrication per specification. The Omnissiah observes every joint.

wh40k-act1-khepra-q1-turnin-01 = [action]The magos cross-checks the manifest against a glowing data-slate and emits an approving binharic click.[/action] Ten of ten. Geometry within tolerance, material waste non-critical. Acceptable motor control for biological manipulators.
wh40k-act1-khepra-q1-turnin-02 = Proceeding to field maintenance. The Kasballica mission submitted a formal service ticket: five wall light fixtures inside their quarters have degraded to failure.
wh40k-act1-khepra-q1-turnin-03 = Illumination shields the faithful from darkness and workplace fractures. I will not pull adepts off reactor duty for merchant lamps. Will you deploy to Kasballica and restore their lighting?
wh40k-act1-khepra-q1-turnin-03-c1 = No problem. Where exactly are the broken lights?
wh40k-act1-khepra-q1-turnin-03-r1 = Strictly inside the Kasballica quarters: main hall, their medbay, officer post, and armory. Leave outer corridors untouched.
wh40k-act1-khepra-q1-turnin-03-c2 = Any trouble walking into Kasballica territory?
wh40k-act1-khepra-q1-turnin-03-r2 = The lighting contract was prepaid. Kasballica respects technicians who fix their wiring and ignore their ledgers.
wh40k-act1-khepra-q1-turnin-04 = Accept this ritual light replacer. It is loaded with calibrated tubes and keyed strictly to the five failed fixtures inside Kasballica.
wh40k-act1-khepra-q1-turnin-05 = Approach each flickering broken lamp and apply the replacer. Once all five nodes restore luminosity, return to Engineering.
wh40k-act1-khepra-q1-turnin-06 = Coordinates transmitted to your PDA. Do not profane the tool through carelessness. Proceed.

wh40k-act1-khepra-q2-active-01 = [action]The indicator on the magos's chest blinks orange.[/action] Diagnostics show illumination inside Kasballica remains incomplete. Do you require a protocol reset?
wh40k-act1-khepra-q2-guide-choice = Remind me where all five lights are located.
wh40k-act1-khepra-q2-guide-reply = All five sit inside the Kasballica quarters southwest: two in the upper hall, one in their medbay, one by the officer post, and one in the armory.
wh40k-act1-khepra-q2-active-bye = Complete replacement of all five lamps and return to the power banks.

wh40k-act1-khepra-q2-turnin-01 = [action]Indicators on Khepra's console shift from amber to steady green.[/action] Luminosity within Kasballica quarters meets Imperial standard. Biological unit efficiency exceeds forecast.
wh40k-act1-khepra-q2-turnin-02 = One final test of engineering discipline remains. Five distinct units across Engineering and Atmospherics are failing: a shield relay, an RTG unit, a power control box, a thermomachine, and a gas condenser.
wh40k-act1-khepra-q2-turnin-03 = Each unit carries a different fault and its own tool sequence. Will you inspect both bays and bring all five systems back online?
wh40k-act1-khepra-q2-turnin-03-c1 = Give me the tool list and I will handle each unit.
wh40k-act1-khepra-q2-turnin-03-r1 = Your belt holds a screwdriver, wirecutters, multitool, wrench, crowbar, welder, and protective goggles. Each unit prompts its own next step.
wh40k-act1-khepra-q2-turnin-03-c2 = Sure this won't blow up the station reactor?
wh40k-act1-khepra-q2-turnin-03-r2 = All five units are isolated from the main bus. Even catastrophic organic incompetence will leave Footfall intact.
wh40k-act1-khepra-q2-turnin-04 = Issuing a Mechanicus acolyte utility belt with a full tool kit and welding goggles.
wh40k-act1-khepra-q2-turnin-05 = Three units await in Engineering: the shield relay west and two power units east. Two more sit in Atmospherics: the thermomachine and gas condenser.
wh40k-act1-khepra-q2-turnin-06 = Once all five Machine Spirits are appeased, report back for issuance of your technical certificate. Begin.

wh40k-act1-khepra-q3-active-01 = [action]Khepra's fault scanner emits a brief buzz.[/action] Interference across Engineering and Atmospherics has not yet dropped to zero. Reinitialize task?
wh40k-act1-khepra-q3-guide-choice = Remind me where all five faulty units are located.
wh40k-act1-khepra-q3-guide-reply = Shield relay in west Engineering, RTG and power control box in east Engineering, thermomachine and gas condenser in Atmospherics. Wear the belt goggles when welding.
wh40k-act1-khepra-q3-active-bye = Continue node calibration. Precision supersedes haste.

wh40k-act1-khepra-q3-turnin-01 = [action]The magos's vox vibrates with a smooth, almost solemn hum.[/action] All five units have entered harmonic resonance. The Machine Spirits of Engineering and Atmospherics are calm.
wh40k-act1-khepra-q3-turnin-02 = I acknowledge a statistical anomaly: for a wholly organic organism lacking a single servo-arm, you demonstrate commendable precision.
wh40k-act1-khepra-q3-turnin-03 = Assess your experience interfacing with Footfall's sacred machinery.
wh40k-act1-khepra-q3-turnin-03-c1 = The techfab and tools made more sense than they looked at first glance.
wh40k-act1-khepra-q3-turnin-03-r1 = Comprehension is the first step toward serving the Omnissiah. Should you decide to replace weak hands with augmetics, consult me.
wh40k-act1-khepra-q3-turnin-03-c2 = Main thing is the units stopped sparking and Kasballica has lights again.
wh40k-act1-khepra-q3-turnin-03-r2 = Pragmatism is acceptable. Functional infrastructure outranks empty rhetoric.
wh40k-act1-khepra-q3-turnin-04 = [action]A perforated slip feeds out from Khepra's mechadendrite. The magos signs with a crisp calligraphic stroke and presses down the heavy gold Chief Engineer seal.[/action]
wh40k-act1-khepra-q3-turnin-05 = Take this technical certificate for Maris Veyra. A data copy is already transmitted to Administration, so misplacing the paper medium will not invalidate your credit.
wh40k-act1-khepra-q3-turnin-06 = Proceed to Maris Veyra in Administration. May the Omnissiah preserve your circuits and conduits. Session terminated.

wh40k-act1-khepra-post-report-01 = [action]The magos's oculars flash brief blue.[/action] The certificate awaits delivery to Maris Veyra. Additional inquiry?
wh40k-act1-khepra-post-report-c1 = How are the grid and atmospherics holding up?
wh40k-act1-khepra-post-report-r1 = Frequency within tolerance, pressure stable. No adept intervention required.
wh40k-act1-khepra-post-report-c2 = Did the certificate copy definitely reach Administration?
wh40k-act1-khepra-post-report-r2 = Receipt confirmation is logged. Deliver the original paper to Maris directly.
wh40k-act1-khepra-post-report-bye = Session terminated. Proceed to Administration.

wh40k-act1-maris-during-eng-01 = [action]Maris sets down her pen and looks over her ledger.[/action] Khepra has not sent your certificate yet. Need something?
wh40k-act1-maris-during-eng-c1 = Remind me where Engineering and Atmospherics are.
wh40k-act1-maris-during-eng-r1 = Engineering lies north of the main hall; Khepra waits by the power banks. Atmospherics is just east, and your card opens both airlocks.
wh40k-act1-maris-during-eng-c2 = How much debt is left?
wh40k-act1-maris-during-eng-r2 = { $debt ->
        [0] Zero. Your debt is completely cleared.
       *[other] The ledger currently lists [strong]{ $debt }[/strong] thrones. Finish Engineering and we cut another twenty percent.
    }
wh40k-act1-maris-during-eng-c3 = Any advice for dealing with the tech-priest?
wh40k-act1-maris-during-eng-r3 = Do not argue about Machine Spirits and keep your tools neat. Khepra values precision far above charm.
wh40k-act1-maris-during-eng-bye-choice = Heading back to Engineering.
wh40k-act1-maris-during-eng-bye = Good luck. Do not keep the report waiting.

wh40k-act1-khepra-paper-content = ENGINEERING DEPARTMENT TECHNICAL CERTIFICATE

    To: Maris Veyra, Footfall Administration
    From: Magos Omicron-7 Khepra, Chief Engineer

    Verification protocol for the biological unit concluded with a positive verdict.
    Recorded telemetry:
    1. Techfab production cycle: 10/10 items fabricated and delivered. Stamped feedstock expenditure within margin; techfab sustained zero physical or spiritual trauma.
    2. Kasballica mission: 5/5 wall light fixtures restored. Luminosity brought to Imperial standard with zero diplomatic incidents.
    3. Faulty unit appeasement: 5/5 systems (shield relay, RTG, power control, thermomachine, condenser) restored per individual protocols. Machine Spirit agitation reduced to zero.

    Conclusion: despite a regrettable absence of augmetics, the unit displays acceptable manipulator dexterity and qualifies for the next debt reduction. Praise the Omnissiah.

    Signed: Magos Omicron-7 Khepra
    { "[Chief Engineer Seal of Footfall]" }

# ===== Part 7: Murochka Hawkins (Security) =====

wh40k-story-sec-scanner-name = security forensic scanner
wh40k-story-sec-scanner-desc = A Footfall Security forensic scanner. Pulls prints, fibers, DNA and powder residue off suspicious clues.
wh40k-story-sec-clue-casing-name = spent stubber casing
wh40k-story-sec-clue-casing-desc = A cheap brass casing reeking of black powder, with a greasy thumbprint on the rim. Needs a forensic scan.
wh40k-story-sec-clue-glass-name = half-empty amasec glass
wh40k-story-sec-clue-glass-desc = An abandoned glass with cloudy sediment and fresh fingerprints around the rim. Ready for a forensic scan.
wh40k-story-sec-clue-crate-name = pried cargo cage
wh40k-story-sec-clue-crate-desc = A forced cargo cage with a torn wax seal and rusted glove fibers caught on the latch. Needs a forensic scan.
wh40k-story-sec-bandit-leader-name = Grogg Vance
wh40k-story-sec-bandit-leader-desc = The stocky ringleader of the dock raiders wears a battered cloak and an eyepatch above his gray beard. He acts cocky and keeps glancing toward the corridor exits.
wh40k-story-sec-bandit-renni-name = Renni Shiv
wh40k-story-sec-bandit-renni-desc = Grogg Vance's wiry accomplice sports a ginger mohawk and fingerless gloves. He prefers settling arguments with his fists and a few cheap shots in dark passages.
wh40k-story-sec-bandit-dex-name = Dex Colt
wh40k-story-sec-bandit-dex-desc = A surly raider in a red bandana and dockworker's coveralls. He clenches his fists and waits for a nod from the boss.
wh40k-story-sec-baton-name = security issue baton
wh40k-story-sec-baton-desc = A plain weighted rubber baton issued by Murochka Hawkins for subduing Grogg Vance's crew.
wh40k-story-sec-cuffs-name = security issue handcuffs
wh40k-story-sec-cuffs-desc = Heavy regulation handcuffs issued by Murochka Hawkins for bringing in Grogg Vance's crew.
wh40k-story-sec-paper-name = Security evaluation certificate
wh40k-story-sec-paper-desc = An official Footfall Security form covered in Murochka Hawkins's sharp handwriting and sealed with the crimson Head of Security stamp.

ent-Wh40kQuestLoanForensicScanner = { wh40k-story-sec-scanner-name }
    .desc = { wh40k-story-sec-scanner-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestClueCasing = { wh40k-story-sec-clue-casing-name }
    .desc = { wh40k-story-sec-clue-casing-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestClueGlass = { wh40k-story-sec-clue-glass-name }
    .desc = { wh40k-story-sec-clue-glass-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestClueCrate = { wh40k-story-sec-clue-crate-name }
    .desc = { wh40k-story-sec-clue-crate-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kStoryBanditLeaderUniform = { ent-ClothingUniformJumpsuitVoidsman }
ent-Wh40kStoryBanditVest = { ent-ClothingUniformJumpsuitImperialCitizenVest }
ent-MobWH40KStoryBanditLeader = { wh40k-story-sec-bandit-leader-name }
    .desc = { wh40k-story-sec-bandit-leader-desc }
    .suffix = WH40K, Story, Security
ent-MobWH40KStoryBanditRenni = { wh40k-story-sec-bandit-renni-name }
    .desc = { wh40k-story-sec-bandit-renni-desc }
    .suffix = WH40K, Story, Security
ent-MobWH40KStoryBanditDex = { wh40k-story-sec-bandit-dex-name }
    .desc = { wh40k-story-sec-bandit-dex-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestStoryBaton = { wh40k-story-sec-baton-name }
    .desc = { wh40k-story-sec-baton-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestStoryCuffs = { wh40k-story-sec-cuffs-name }
    .desc = { wh40k-story-sec-cuffs-desc }
    .suffix = WH40K, Story, Security
ent-Wh40kQuestSecurityReferencePaper = { wh40k-story-sec-paper-name }
    .desc = { wh40k-story-sec-paper-desc }
    .suffix = WH40K, Story, RP paper

wh40k-quest-act1-meet-sec-title = Meet Murochka Hawkins
wh40k-quest-act1-meet-sec-summary = Maris Veyra wrote off another 20% of your debt and granted permanent Security access. Only one department remains: find Security Chief Murochka Hawkins in her office.
wh40k-quest-act1-meet-sec-location = Footfall: Security Department
wh40k-quest-act1-meet-sec-receiver = Murochka Hawkins (Security)
wh40k-quest-act1-meet-sec-obj-talk = Speak with Murochka Hawkins in the Security office

wh40k-quest-act1-sec-receiver = Murochka Hawkins (Security)

wh40k-quest-act1-sec-q1-title = Interrogation Room
wh40k-quest-act1-sec-q1-summary = Head down to the Security interrogation room, get briefed by the detective, and press detainee Viktor Krane until he gives up his accomplices, then report to the detective and return to Murochka Hawkins.
wh40k-quest-act1-sec-q1-location = Footfall: Security Interrogation Room
wh40k-quest-act1-sec-q1-obj-brief = Get the case briefing from the detective in interrogation
wh40k-quest-act1-sec-q1-obj-quiz = Crack Viktor Krane during interrogation (12 steps without a slip)
wh40k-quest-act1-sec-q1-obj-debrief = Give the confession to the detective in interrogation

wh40k-quest-act1-sec-q2-title = Tracks of Vance's Crew
wh40k-quest-act1-sec-q2-summary = Take the department forensic scanner and locate 3 clues left by Viktor Krane's accomplices in Footfall's public zones: the bar, the market square, and the docks. Scan all three and report back to Murochka Hawkins.
wh40k-quest-act1-sec-q2-location = Footfall: Bar, Market Square, Docks
wh40k-quest-act1-sec-q2-obj-clues = Scan the gang's clues (bar, market, docks)

wh40k-quest-act1-sec-q3-title = Arrest in the Dark Corridor
wh40k-quest-act1-sec-q3-summary = Grogg Vance's crew is holed up in the dark maintenance corridor (-6.5, 16.5). Talk to the leader: pressure them into surrendering or subdue them in melee combat, then cuff all three and escort the convoy to the Security reception hall.
wh40k-quest-act1-sec-q3-location = Footfall: Dark Maintenance Corridor (-6.5, 16.5)
wh40k-quest-act1-sec-q3-obj-capture = Cuff all 3 raiders and bring the convoy to the Security reception hall

wh40k-quest-act1-report-sec-title = Report to Maris Veyra
wh40k-quest-act1-report-sec-summary = Murochka Hawkins signed your final evaluation with the Head of Security stamp. Return to Maris Veyra in Administration to settle your debt for good.
wh40k-quest-act1-report-sec-receiver = Maris Veyra (Administration)
wh40k-quest-act1-report-sec-obj-talk = Bring the Security evaluation to Maris Veyra

wh40k-act1-sec-q2-clue-scanned = Clue logged ({ $count }/{ $total }). Scanner recorded fingerprints and fibers.
wh40k-act1-sec-q2-all-clues-found = All 3 clues matched! The trail leads straight to the dark maintenance corridor (-6.5, 16.5). Return to Murochka Hawkins.
wh40k-act1-bandit-melee-only = Firearms and explosives are barred by protocol here! Subdue the raiders strictly in melee combat.
wh40k-act1-bandit-yield = Enough, enough, I yield! Put your fists down, I am holding out my wrists!
wh40k-act1-bandit-crit-failed = The raiders knocked you out! A patrol dragged you clear and patched you up. Return to Murochka Hawkins to try the arrest again.
wh40k-act1-bandit-captured-all = Security reception took custody of the convoy! All three raiders are locked up. Report back to Murochka Hawkins.
wh40k-act1-detainee-quiz-reject = I do not buy a word you say. You are making things up and do not know the case file. Start this phase over if you mean business.
wh40k-act1-detainee-quiz-reject-hidden = .

wh40k-act1-maris-eng-01 = [action]Maris leans back with a faint smile as the scent of ozone drifts across her desk.[/action] There you are. Judging by the smell, Magos [strong]Omicron-7 Khepra[/strong] decided not to turn you into a servitor. That already counts as a win.
wh40k-act1-maris-eng-02 = Hand over his report. Listen to this line: biological unit displayed acceptable limb coordination, tool degradation below critical threshold. Coming from the Mechanicus, that is practically a love letter.
wh40k-act1-maris-eng-03 = The Chief Engineer's stamp is in place and the signature checks out. Tell me, how did the shift go under his sermons on sacred wiring?
wh40k-act1-maris-eng-03-c1 = Kept my head down, followed the steps, and did not argue with the red robes.
wh40k-act1-maris-eng-03-r1 = Smartest habit in the Koronus Expanse. Arguing with a tech-priest is pointless; they will out-lecture you through a vox-grille.
wh40k-act1-maris-eng-03-c2 = Honestly, after working live units, I respect electricians a lot more.
wh40k-act1-maris-eng-03-r2 = As you should. On Footfall, one shorted trunk line kills half a deck faster than any pirate raid.
wh40k-act1-maris-eng-04 = [action]Maris confirms the entry on her console.[/action] I keep my word. For Engineering, I am writing off another twenty percent of your remaining debt. The ledger looks a whole lot lighter, and only one step stands between you and zero.
wh40k-act1-maris-eng-04b = [thought]{ $debt ->
        [0] Zero? Looks like the debt is completely cleared.
       *[other] The PDA pings quietly: [strong]{ $debt }[/strong] thrones left. One more shift and it is over.
    }[/thought]
wh40k-act1-maris-eng-05 = There is one last department on my board: Security. Chief [strong]Murochka Hawkins[/strong] runs the shop there.
wh40k-act1-maris-eng-06 = Fair warning before you walk through her door. Murochka puts on an iron wall and might bark at you for a crooked collar, yet she has a heart of gold. She worries about every soul on this station, she would just rather die than admit it.
wh40k-act1-maris-eng-06-c1 = Got it. Ignore the yelling and do the job right.
wh40k-act1-maris-eng-06-r1 = Exactly. Prove she can count on you, and she will watch your back fiercely while grumbling the whole time.
wh40k-act1-maris-eng-06-c2 = After stasis, surgery, and a tech-priest, nothing scares me anymore.
wh40k-act1-maris-eng-06-r2 = Ha, good spirit. Just do not tell her to her face that she is kind, or you will earn a half-hour lecture on regulations.
wh40k-act1-maris-eng-07 = [action]Maris encodes fresh clearance onto your card.[/action] You now have permanent Security access. Both her office door and the interrogation wing will open for you now.
wh40k-act1-maris-eng-08 = Go see Murochka Hawkins, finish her assignments, and bring back that final evaluation with the Head of Security stamp. Then we bury your debt for good.

wh40k-act1-murochka-intro-01 = [action]Murochka Hawkins snaps her head up from a docket and squints at the doorway.[/action] Halt! Who barges in without knocking? Oh, Veyra sent you to work off your debt. Come in, wipe your boots, and stand straight.
wh40k-act1-murochka-intro-02 = Get one thing clear right away: I have zero use for lone heroes. We run on order, regulations, and procedure. { $origin ->
        [arbitrator] Though your file lists [strong]Arbites[/strong] service. Good, I will not have to spell out discipline.
        [commissar] Oh, [strong]Commissar[/strong] posture. Just do not give orders to my officers over my head.
        [astra-militarum-commander] Former [strong]Astra Militarum[/strong] officer. Let us see if you can take suspects alive.
        [crime-lord] And wipe that look off your face: your record does not scare me. Slip up and you sit beside Krane.
        [navy-officer] [strong]Imperial Navy[/strong] service. At least tight corridors will not rattle you.
        [ministorum-priest] Servant of the [strong]Ecclesiarchy[/strong]. Leave the sermons in the chapel; protocol runs this wing.
        [noble] Noble blood buys nothing in interrogation. You work like everyone else.
        [sanctioned-psyker] A sanctioned [strong]psyker[/strong]. Keep warp tricks out of my department, clear?
       *[other] And do not go thinking I am glad to have you here!
    }
wh40k-act1-murochka-intro-03 = Hmph. You do look a bit beat up after Engineering, though. Have you even eaten today? I mean, ahem, I do not care! It is just a paperwork nightmare if you keel over in my hallway.
wh40k-act1-murochka-intro-03-c1 = I am fine, Chief. Ready to get to work.
wh40k-act1-murochka-intro-03-r1 = Good! And stop grinning like I am fussing over you. That was pure concern for departmental paperwork, understood?!
wh40k-act1-murochka-intro-03-c2 = Thanks for asking, Murochka. I will not let you down.
wh40k-act1-murochka-intro-03-r2 = Wh-what?! Who gave you permission to use my first name, use proper form! Fine, forget it, back to business before I cite you for insolence.
wh40k-act1-murochka-intro-03b = [thought]{ $origin ->
        [arbitrator] Iron on the outside, regulation to the bone. Reminds me of an old precinct.
        [crime-lord] She will watch every step, yet she clearly looks out for her people.
       *[other] Loud bark, yet the first thing she asked about was food. Good sign.
    }[/thought]
wh40k-act1-murochka-intro-04 = A brazen gang of dock thieves has been hitting our station. They raid cargo bays, intimidate merchants, and vanish through maintenance passages. Yesterday my officers caught one of them red-handed.
wh40k-act1-murochka-intro-05 = His name is [strong]Viktor Krane[/strong]. He is sitting cuffed one floor down in interrogation right across from our detective. Slick bastard keeps lying straight to our faces, and my people are dead tired from double shifts.
wh40k-act1-murochka-intro-06 = We need a fresh pair of eyes. Go down to interrogation, talk to the detective first to get the case details, then lean on Krane until he cracks and names his accomplices.
wh40k-act1-murochka-intro-06-c1 = Understood. Listen closely and catch him in his own lies.
wh40k-act1-murochka-intro-06-r1 = Right. Krane smells a bluff a mile away. Slip up and he shuts down, forcing you to restart that phase of the questioning.
wh40k-act1-murochka-intro-06-c2 = If I break him, do I earn a little praise?
wh40k-act1-murochka-intro-06-r2 = As if! Doing your job properly earns a regulation nod, not flattery. Well, maybe I will pour you a cup of recaf if you do not botch it.
wh40k-act1-murochka-intro-07 = Once Krane gives up the names, pass them to the detective and report back up here. And if anything goes sideways on any of my tasks, just come tell me and we will reset the assignment cleanly.
wh40k-act1-murochka-intro-08 = Move out to interrogation. And watch yourself down there, I am not patching up another volunteer!

wh40k-act1-murochka-restart-choice = Everything went sideways, let us restart this assignment from the top.
wh40k-act1-murochka-restart-reply = [action]Murochka slaps the desk in annoyance, then immediately softens.[/action] Tsk, what a klutz! Hey, do not look so glum, it happens to everyone. I reset the order and reissued your gear. Focus this time; I expect compliance with protocol!
wh40k-act1-murochka-back-choice = Nothing wrong, just checking in. Heading back out now.

wh40k-act1-murochka-q1-active-01 = Why are you standing around? [strong]Viktor Krane[/strong] will not interrogate himself. Speak with the detective in interrogation first, then squeeze the names out of Krane. If something broke, tell me straight.
wh40k-act1-murochka-q1-guide-choice = Remind me briefly where interrogation is.
wh40k-act1-murochka-q1-guide-reply = Interrogation sits one floor down in the southwest corner of Security. The detective sits right across from Viktor Krane; brief with him first.
wh40k-act1-murochka-q1-active-bye = Go on then. Just do not overwork yourself down there, alright? I still need your head in one piece.

wh40k-act1-murochka-q2-active-01 = Scanned all three clues yet? Check the bar, the market square, and the cargo docks reception hall with your forensic scanner. If you got stuck, say so and I will reset the sweep.
wh40k-act1-murochka-q2-guide-choice = Remind me which zones hold the clues.
wh40k-act1-murochka-q2-guide-reply = Three spots: the bar, the market square, and the cargo docks reception hall. Scan every clue with your forensic scanner.
wh40k-act1-murochka-q2-active-bye = Off you go, keep your eyes peeled. That gang is sneaky, yet they always leave traces.

wh40k-act1-murochka-q3-active-01 = [strong]Grogg Vance[/strong]'s crew is waiting in the dark maintenance corridor (-6.5, 16.5). You have the cuffs. Remember: no firearms, strictly melee or tough talk, then escort the convoy into our reception hall. Something wrong?
wh40k-act1-murochka-q3-guide-choice = Remind me where the crew is and where to bring them.
wh40k-act1-murochka-q3-guide-reply = Maintenance corridor (-6.5, 16.5). Pressure Grogg verbally or subdue them in melee, cuff all three, and pull one into the Security reception hall beside interrogation.
wh40k-act1-murochka-q3-active-bye = Stay sharp out there! Not that I am worried, it is just a hassle dragging you to medbay.

wh40k-act1-murochka-q3-failed-01 = Are you out of your mind?! They nearly tore you apart in that corridor! My patrol barely dragged you out and patched you up in time!
wh40k-act1-murochka-q3-failed-02 = Wh-why are you staring at me like that? I was NOT scared for you! If you had died out there, Maris would have chewed my ear off for losing a valuable, I mean, an ordinary contractor!
wh40k-act1-murochka-q3-failed-02-c1 = Sorry, Murochka. I underestimated how fast all three jump in at once.
wh40k-act1-murochka-q3-failed-02-r1 = [action]Murochka sighs heavily and looks away.[/action] Fine. You are breathing, your ribs are intact, Emperor be praised. Next time use your head before rushing in.
wh40k-act1-murochka-q3-failed-02-c2 = Thank you for sending your patrol to pull me out.
wh40k-act1-murochka-q3-failed-02-r2 = That is my job, alright?! Zero personal feelings involved! I just never leave my people behind. Er, contracted personnel!
wh40k-act1-murochka-q3-failed-03 = I reissued the warrant and fresh cuffs. If you have melee grit or sharp wit, try pressuring Grogg verbally right away so you skip the brawl completely.
wh40k-act1-murochka-q3-failed-04 = If fists start flying, drop them one by one and keep your back clear of the walls. Go, and walk back in on your own two feet, hear me?!

wh40k-act1-murochka-q1-turnin-01 = [action]Murochka scans the detective's summary and raises a surprised brow.[/action] Whoa, I mean, ahem. You actually cracked Viktor Krane? The detective still cannot believe you cleared the entire interrogation without a single slip.
wh40k-act1-murochka-q1-turnin-02 = So the raiders are [strong]Grogg Vance[/strong], [strong]Renni Shiv[/strong], and [strong]Dex Colt[/strong]. Good names, all sitting in our old dockets. Too bad the rat genuinely has no clue where they went to ground after the last job.
wh40k-act1-murochka-q1-turnin-03 = Do not let it go to your head! Fine, I admit it, that was clean work. Even sharper than I expected from yesterday's debtor.
wh40k-act1-murochka-q1-turnin-03-c1 = Krane talked himself into a corner once I pushed the right spots.
wh40k-act1-murochka-q1-turnin-03-r1 = Modest too, that helps. Less noise, better results.
wh40k-act1-murochka-q1-turnin-03-c2 = So what about that recaf you promised?
wh40k-act1-murochka-q1-turnin-03-r2 = The nerve! Wrap up the whole case first, then we will see. Back to work!
wh40k-act1-murochka-q1-turnin-04 = On to step two. We need to pinpoint where Vance's trio is hiding right now. I am issuing you our department forensic scanner.
wh40k-act1-murochka-q1-turnin-05 = Witness tips put that crew in three busy public areas of Footfall: the bar, the market square, and the cargo docks. They left personal traces, prints, and gear behind.
wh40k-act1-murochka-q1-turnin-06 = Sweep the bar, the market, and the cargo docks, locate three suspicious clues, and scan each one. As soon as the scanner cross-matches their hideout, hurry straight back here.

wh40k-act1-murochka-q2-turnin-01 = [action]Murochka takes the scanner and flips quickly through the log.[/action] Aha, hand over those logs! Grogg's print on a casing in the bar, Renni's DNA on a market glass, and Dex's rusted glove fibers on a dock cage.
wh40k-act1-murochka-q2-turnin-02 = Dead-on match! They are hiding inside the dark maintenance corridor at (-6.5, 16.5). Clever hole too, patrols barely sweep that stretch.
wh40k-act1-murochka-q2-turnin-03 = Hey, are you completely sure you were never an investigator before? No, do not think I am swooning, it is just refreshing to work with someone who uses their brain.
wh40k-act1-murochka-q2-turnin-03-c1 = The scanner did half the lifting, I just did the legwork.
wh40k-act1-murochka-q2-turnin-03-r1 = Yeah, tell that to my rookies who tried scanning their own lunch tray yesterday.
wh40k-act1-murochka-q2-turnin-03-c2 = Nice to hear praise from the Chief of Security.
wh40k-act1-murochka-q2-turnin-03-r2 = That was a factual observation, not praise! Stop imagining things!
wh40k-act1-murochka-q2-turnin-04 = Now for the finale. Your last job: head to the maintenance corridor at (-6.5, 16.5) and take all three alive. I have issued you three pairs of regulation handcuffs.
wh40k-act1-murochka-q2-turnin-05 = Walk up to the middle one, that is Grogg Vance. If you have enough melee grit or sharp wit, you can break his nerve right there and skip the fight. Otherwise you will have to drop them with melee. Remember: zero gunfire, strictly close quarters!
wh40k-act1-murochka-q2-turnin-06 = Once all three are cuffed, grab any one of them and pull him into our Security reception hall; the other two will trail along behind. And by the Emperor, stay safe! I mean, take care of those department cuffs, they cost extra!

wh40k-act1-murochka-q3-turnin-01 = [action]Murochka lets out a relieved breath, then snaps back to attention.[/action] All three behind bars! Grogg Vance is still screaming about betrayal, while Renni and Dex are quiet as church mice. You really pulled it off!
wh40k-act1-murochka-q3-turnin-02 = Hold still, turn around. Many bruises? Any bleeding? I am only checking so I do not have to file a civilian injury form, okay? Wipe that smug grin off your face!
wh40k-act1-murochka-q3-turnin-03 = Alright, drop the act for one second. You really saved my department's hide. Without you, that gang would have bled honest dockers dry for another month.
wh40k-act1-murochka-q3-turnin-03-c1 = Glad to help, Murochka. It was good working with you.
wh40k-act1-murochka-q3-turnin-03-r1 = G-good?! Honestly, you always say things that make me want to sink through the deck! Still, between us, you are genuinely dependable.
wh40k-act1-murochka-q3-turnin-03-c2 = So did I earn my stamp and evaluation for Maris?
wh40k-act1-murochka-q3-turnin-03-r2 = Earned it twice over. I already drafted it ahead of time because I just knew you would walk back in one piece!
wh40k-act1-murochka-q3-turnin-04 = [action]Murochka pulls a crisp form and slams down the crimson Head of Security seal.[/action] Here is your official evaluation. Signed by me, stamp in place. I wrote every word honestly, so try not to laugh when Maris reads it aloud.
wh40k-act1-murochka-q3-turnin-05 = Take the paper. Hang onto it, though even if you misplace it on the stairs, I already logged a backup copy on the admin net so Maris cannot nitpick.
wh40k-act1-murochka-q3-turnin-06 = Head back to Maris Veyra and settle your debt. And drop by Security sometimes just to say hello. Not because I will miss you, just because capable people are always welcome here!

wh40k-act1-murochka-post-report-01 = [action]Murochka sets a folder aside and glances toward the door.[/action] Still here? That evaluation is waiting on Maris Veyra.
wh40k-act1-murochka-post-report-c1 = How are Vance and his crew behaving in the brig?
wh40k-act1-murochka-post-report-r1 = Vance barked for an hour and quieted down; Renni and Dex have barely breathed. No surprises this time.
wh40k-act1-murochka-post-report-c2 = What about that promised recaf?
wh40k-act1-murochka-post-report-r2 = Settle your debt with Maris first, then we will see! On duty it is recaf, not chitchat.
wh40k-act1-murochka-post-report-bye = Go see Maris already. And remember, Security's doors stay open.

wh40k-act1-maris-during-sec-01 = [action]Maris looks up from the final open line in her ledger.[/action] Murochka's evaluation has not arrived yet. Need something?
wh40k-act1-maris-during-sec-c1 = Remind me where Chief Hawkins's office and interrogation are.
wh40k-act1-maris-during-sec-r1 = Security sits northeast. The Chief's office is on the upper floor; interrogation and the reception hall lie below.
wh40k-act1-maris-during-sec-c2 = How much debt is left?
wh40k-act1-maris-during-sec-r2 = { $debt ->
        [0] Zero. Your debt is completely cleared.
       *[other] Only [strong]{ $debt }[/strong] thrones left. Bring that Security evaluation and we wipe it to zero.
    }
wh40k-act1-maris-during-sec-c3 = Is Murochka really as strict as she sounds?
wh40k-act1-maris-during-sec-r3 = Flint on the outside, yet she worries about every officer under her roof. Just never say that to her face.
wh40k-act1-maris-during-sec-bye-choice = Heading back to Security.
wh40k-act1-maris-during-sec-bye = Good luck. I will be waiting to close your ledger.

wh40k-act1-detective-sec-q2-chat = Scanner ready? Check the bar, market square, and cargo docks reception hall.
wh40k-act1-detective-sec-q3-chat = Bring Vance and his crew straight to the Security reception hall right here; remember the cuffs.

wh40k-act1-murochka-paper-content =
    FOOTFALL SECURITY DEPARTMENT SERVICE EVALUATION

    To: Maris Veyra, Footfall Administration
    From: Chief of Security Murochka Hawkins

    Formal report: the debtor you sent over turned out surprisingly sharp (kindly refrain from repeating that verbatim, or their ego will scrape the spire ceiling).

    1. Cracked detainee Viktor Krane in a single session across twelve rounds of evasions. Our detective is still checking whether someone swapped prisoners.
    2. Operated a forensic scanner without scratching a single lens and triangulated Grogg Vance's hideout from three scattered clues.
    3. Personally delivered all three raiders alive, handcuffed, and without firing a single shot in civilian corridors.

    Conclusion: Security has zero complaints. On the contrary, I strongly recommend clearing the bearer's debt in full. P.S. If they charge into another brawl without backup, notify me directly so I can chew them out myself for being reckless.

    Signed: Murochka Hawkins

wh40k-act1-detective-q1-intro-01 = [action]The detective leans back wearily and nods toward the shut door.[/action] Chief Hawkins's helper? { $origin ->
        [arbitrator] Oh, fellow [strong]Arbites[/strong]? Krane is in real trouble today.
        [commissar] Always quieter in here with a [strong]Commissar[/strong]. Good sign.
       *[other] Come on in and shut the door.
    } Our friend Viktor Krane has been feeding me tall tales about ownerless crates for two hours straight.
wh40k-act1-detective-q1-intro-02 = Here is the rundown on the case. We nabbed him in the docks yesterday with a forced cargo crate, a forged pass, and a spent stubber casing in his pocket.
wh40k-act1-detective-q1-intro-03 = He is small fry, hauling loot for a bigger crew. Still, the guy is slick and cocky: press him blindly and he will spot the bluff and clam up.
wh40k-act1-detective-q1-intro-03-c1 = What is the best way to trip him up?
wh40k-act1-detective-q1-intro-03-r1 = Listen to every word he says. Krane loves hearing himself talk and keeps slipping up on small details: stamps, crate weight, the bar, schedules, and his buddies. Hit him straight on his own slips.
wh40k-act1-detective-q1-intro-03-c2 = What happens if I make a wrong call halfway through?
wh40k-act1-detective-q1-intro-03-r2 = He digs his heels in and resets you back to the start of the current phase (questions 1, 5, or 9). Push through each block to lock it in.
wh40k-act1-detective-q1-intro-04 = We only need one thing out of him: the exact names of his accomplices. He might not know where they are hiding now, yet he definitely knows their names.
wh40k-act1-detective-q1-intro-05 = Sit across from Viktor Krane and start questioning him. The moment he breaks, talk to me again so I can log the names into the dossier.

wh40k-act1-detective-q1-wait-01 = Viktor Krane is sitting right across the table. Listen closely, catch his contradictions, and do not let up until he names every accomplice.

wh40k-act1-detective-q1-done-01 = Grogg Vance, Renni Shiv, and Dex Colt. Ha! Now that is a catch! I beat my head against that wall for two hours and you cracked him open in a single run.
wh40k-act1-detective-q1-done-02 = Everything is logged in the official transcript and routed upstairs. Sounds like Krane genuinely does not know their current hole; to them he was just disposable muscle.
wh40k-act1-detective-q1-done-03 = Thanks for the assist, partner. Head back up to Murochka Hawkins, she is waiting on your report.

wh40k-act1-detainee-wait-brief-01 = What are you staring at? Go whisper with your detective first, I do not chat with walk-ins off the record.

wh40k-act1-krane-leave = Step back for a moment and review the case.

wh40k-act1-krane-q01 = [strong]1/12.[/strong] Another interrogator? Look, I already said it a hundred times: I was only pushing an old decommissioned crate with no seal on it, why hassle a night-shift worker?
wh40k-act1-krane-q01-c1 = Admit you hijacked an entire shuttle straight out of the hangar!
wh40k-act1-krane-q01-c2 = That night-shift crate had a torn Cargo wax seal, not a blank latch.
wh40k-act1-krane-q01-c3 = Fair enough, if it was decommissioned you can go home.

wh40k-act1-krane-q02 = [strong]2/12.[/strong] Pff, maybe the seal fell off on the way! Besides, I had a pass; the clerk stamped it himself with that old red ink back last month!
wh40k-act1-krane-q02-c1 = Cargo passes rotate every single shift, and your red stamp is a crude forgery.
wh40k-act1-krane-q02-c2 = So you stole the seal straight off Maris Veyra's desk!
wh40k-act1-krane-q02-c3 = Got it, the clerk just forgot to swap ink pads, happens all the time.

wh40k-act1-krane-q03 = [strong]3/12.[/strong] Big deal, an outdated form! I was not even hiding, walked straight past the central lift and not one camera bothered me!
wh40k-act1-krane-q03-c1 = Footfall cameras never work anyway, I believe you.
wh40k-act1-krane-q03-c2 = You bribed the tech-priests to wipe every camera tape on the station!
wh40k-act1-krane-q03-c3 = The central lift cameras record round the clock. Since you are missing from them, you used the dark service tunnels.

wh40k-act1-krane-q04 = [strong]4/12.[/strong] [action]Krane rubs his shoulder.[/action] So what if I took a shortcut through the dark hall, it is faster! I hauled that heavy container all by myself, my back is still killing me!
wh40k-act1-krane-q04-c1 = Guess you are just built like an ogryn, impressive.
wh40k-act1-krane-q04-c2 = Nobody hauls a load like that solo, and there is a second set of fresh prints on the far handle.
wh40k-act1-krane-q04-c3 = Confess that you rolled it out on a Mechanicus grav-sled!

wh40k-act1-krane-q05 = [strong]5/12.[/strong] Plenty of folks touch dock crates! I am a quiet worker, never even set foot in the local bar, cannot stand how that bartender short-pours his cheap amasec!
wh40k-act1-krane-q05-c1 = Agreed, Footfall amasec really is awful stuff.
wh40k-act1-krane-q05-c2 = You tried to rob the bartender mid-shift!
wh40k-act1-krane-q05-c3 = How do you know the bartender short-pours if you never go there? Plus you reek of amasec.

wh40k-act1-krane-q06 = [strong]6/12.[/strong] Alright, maybe I grabbed one drink after shift, sue me! I work alone, nobody was waiting for me in the docks, and anyway, the buyer hates delays past the third bell!
wh40k-act1-krane-q06-c1 = You just brought up a buyer and the third bell yourself. Someone was waiting on you.
wh40k-act1-krane-q06-c2 = The third bell only rings in the chapel, so you are robbing shrines too!
wh40k-act1-krane-q06-c3 = Well, punctuality is a good trait, I will note that down.

wh40k-act1-krane-q07 = [strong]7/12.[/strong] Tch, slip of the tongue! And that casing in my pocket is just a lucky charm from the range, our boss always runs cheap black-powder stubber loads, I just picked up. Oops.
wh40k-act1-krane-q07-c1 = So you fired a plasma pistol straight at Arbites patrols!
wh40k-act1-krane-q07-c2 = Our boss and cheap black powder. Forget the range, that casing belongs to your ringleader.
wh40k-act1-krane-q07-c3 = Neat lucky charm, detectives make a fuss over nothing.

wh40k-act1-krane-q08 = [strong]8/12.[/strong] Shut up! Even if I run with a crew, I do not rat on my own! We stick together thick and thin, though nobody has even shown up to check on me or post bail since yesterday.
wh40k-act1-krane-q08-c1 = Relax, they are probably still counting thrones for your bail.
wh40k-act1-krane-q08-c2 = That means you are actually the real boss, not them!
wh40k-act1-krane-q08-c3 = They left you to rot in here while they split the haul. You are just their fall guy.

wh40k-act1-krane-q09 = [strong]9/12.[/strong] [action]Krane glances at the reduced-sentence plea form on the detective's desk.[/action] Damn it. What good does talking do me? Arbites will pin the whole gang on me and space me anyway!
wh40k-act1-krane-q09-c1 = Sign the cooperation protocol and we drop their thefts from your sheet in exchange for testimony.
wh40k-act1-krane-q09-c2 = Yep, we are spacing you right now either way, so hurry up and talk!
wh40k-act1-krane-q09-c3 = Forget the protocol, give us two words and we let you walk free without trial.

wh40k-act1-krane-q10 = [strong]10/12.[/strong] Fine, say things look ugly for me. I still will not name who runs the crew! He is just a mild clerk, well, a thick-necked bruiser who collects debts with his bare fists.
wh40k-act1-krane-q10-c1 = Mild clerk with a quill pen, writing that down.
wh40k-act1-krane-q10-c2 = Clerks do not collect debts with bare fists. You just described a heavy brawler boss.
wh40k-act1-krane-q10-c3 = You are accusing Father Declan down in stasis!

wh40k-act1-krane-q11 = [strong]11/12.[/strong] Stop twisting every word I say! There were only two of us anyway, me and the boss! Okay fine, one twitchy knife guy watched the market and a quiet bloke popped the dock crates, that does not count!
wh40k-act1-krane-q11-c1 = So you worked completely solo and hallucinated the rest.
wh40k-act1-krane-q11-c2 = That means there were twenty armed raiders with armored vehicles!
wh40k-act1-krane-q11-c3 = Count them yourself: the boss, the market lookout, and the dock lockpicker. You just confirmed three accomplices.

wh40k-act1-krane-q12 = [strong]12/12.[/strong] [action]Krane wipes sweat off his forehead.[/action] Blast it, you pulled every tooth out of my head! If I drop their names right now, they will gut me during transfer unless Security keeps me locked safe in here!
wh40k-act1-krane-q12-c1 = Give me all three names right now. You get the cooperation mark and a guarded cell under Security lock.
wh40k-act1-krane-q12-c2 = Forget protection, you can settle things with your pals yourself.
wh40k-act1-krane-q12-c3 = Changed my mind, stay quiet, I am tired of listening to you.

wh40k-act1-krane-win-01 = Alright, I cave! Enough! Write it down before I change my mind, and make sure the detective checks that cooperation box right now.
wh40k-act1-krane-win-02 = The boss is Grogg Vance. Big, loud, solves everything with his fists. Two guys run with him: Renni Shiv, who hangs around the market drinking amasec, and Dex Colt, the one who cracks open dock cages.
wh40k-act1-krane-win-03 = I swear by the Emperor I have no idea where they went after yesterday's bust! They always switch hideouts when heat hits. That is everything I know, I swear!

wh40k-act1-bandit-approach-speech = Hey! Hold it! Boys, we've got company. Let's see who wandered in.
wh40k-act1-bandit-approach-wait = Grogg approaches.
wh40k-act1-bandit-talk-01 = [action]Grogg Vance steps over the scrap and narrows his eyes.[/action] Look here, boys. { $origin ->
        [arbitrator] An actual Arbitrator wandered into our dark corner. Gutsy, yet no squad behind them.
        [commissar] Look at that, a Commissar with no regiment at their back.
       *[other] Another one of Hawkins's hounds poking their nose into our dark corner. And without even a squad backing them up.
    }
wh40k-act1-bandit-talk-02 = I am Grogg Vance, and I do not care what that coward Krane blabbed. Me, Renni, and Dex are not walking out of here in cuffs without a reason.
wh40k-act1-bandit-talk-03 = Go on then. Why walk in here alone, and what makes you think you can stop us?
wh40k-act1-bandit-talk-c-melee = [Melee 22+] All three of you still are not enough. Drop the act and hold out your wrists before I start breaking ribs.
wh40k-act1-bandit-talk-r-melee = [action]Grogg spits on the floor and steps back.[/action] Throne, you are not bluffing. Alright, Renni, Dex, hands down! Petty theft gets us a year, and tangling with this lunatic gets us a body bag. Slap the irons on, we surrender.
wh40k-act1-bandit-talk-c-intel = [Intelligence 22+] This corridor is boxed in, your names are logged with Security, and Krane already signed a confession. Surrender now and take theft instead of resisting arrest.
wh40k-act1-bandit-talk-r-intel = [action]Grogg glances at Renni, then Dex, and shakes his head.[/action] Damn it, Krane gave up everything. Hear that, boys? Theft beats a bullet while resisting. Fine, slap the cuffs on.
wh40k-act1-bandit-talk-c-fight = Talk is over, Vance. All three of you are coming to Security, walking or dragged across the deck.
wh40k-act1-bandit-talk-r-fight = Ha! Asked for it! Boys, show this Security rat how we say hello in the dark tunnels!

# ===== Part 8: Maris Veyra Finale & Daily Assignments =====

wh40k-act1-maris-close-scene-01 = Tobias, pull { $name }'s file. Process full closure under five certified seals.
wh40k-act1-maris-close-scene-02 = Hold that up to the light. Five seals. Even the red Hawkins stamp. All in order.
wh40k-act1-maris-close-scene-03 = Case closed. Stamping both copies. One for the archive, one for the bearer.
wh40k-act1-maris-close-scene-04 = And an Aquila voucher, Tobias. Spell the name right this time.

wh40k-act1-maris-finale-01 = [action]Maris smiles warmly, turning the crimson-stamped form between her fingers.[/action] Back already, and carrying [strong]Murochka Hawkins[/strong]'s seal! Listen to this: surprisingly sharp debtor, kindly refrain from repeating verbatim or their ego will scrape the spire ceiling. If they charge into another brawl without backup, notify me directly.
wh40k-act1-maris-finale-02 = You know, I have sat behind this desk for years watching debtors walk in. { $origin ->
        [astra-militarum-commander] Even seasoned Astra Militarum officers often cracked by the second shift.
        [commissar] Not many Commissars swallow their pride to work off a debt ledger.
        [crime-lord] Even underhive kingpins preferred slipping out a cargo hatch.
        [ministorum-priest] Most Ecclesiarchy priests tried paying in sermons instead of work.
        [navy-officer] Few Navy officers endure port grunt work without complaint.
        [noble] Noble scions usually vanish before hauling a single Cargo crate.
        [sanctioned-psyker] Sanctioned psykers rarely last twenty-four hours on Footfall.
        [arbitrator] Even former Arbitrators usually choked on Footfall red tape.
       *[other] Half bolt on day one, and the other half vanish into the bar forever.
    }
wh40k-act1-maris-finale-03 = Yet after waking in Father Declan's cryo-bay with a hundred thousand thrones over your neck, you cleared every deck: Garren's mop, Khres's crates, Fizzo's laugh in the casino, Sera's operating table, Khepra's sermons, and Vance's gang straight into Murochka's cells.
wh40k-act1-maris-finale-03-c1 = It was rough, though at least I know every deck of this station by heart now.
wh40k-act1-maris-finale-03-r1 = And the station knows you right back. Out in the Koronus Expanse, reputation buys more than any promissory note.
wh40k-act1-maris-finale-03-c2 = All that matters is finally burying that cursed debt.
wh40k-act1-maris-finale-03-r2 = A well-earned finish. Every last throne worked off honestly, with zero shortcuts or favors.
wh40k-act1-maris-finale-04 = Hold on one moment. We started your story checking your ledger with Tobias, so let us close your file properly right in front of your eyes.
wh40k-act1-maris-finale-scene-wait = .
wh40k-act1-maris-finale-05 = [action]A clean green balance line flashes across the terminal.[/action] There it is. Your remaining debt is written off one hundred percent, your balance is clean, and on the station registers you owe nobody a single throne.
wh40k-act1-maris-finale-05b = [thought]{ $origin ->
        [navy-officer] My own shuttle and a clean ledger. Finally a deck under my boots again.
        [sanctioned-psyker] The hum of stasis and debt pressure finally faded. Room to breathe.
        [noble] No house name, no retinue. Every throne earned by hand.
       *[other] Zero on the ledger and a voucher in hand. Time for a fresh start.
    }[/thought]
wh40k-act1-maris-finale-06 = [action]Maris sets a crisp shipyard-stamped voucher on the desk.[/action] My personal gift for seeing it through: a bound voucher for a free [strong]Aquila[/strong]-pattern assault shuttle and ten thousand thrones for fuel and supplies. Guard it carefully: it is tied strictly to you, cannot be sold, and I cannot issue a second one.
wh40k-act1-maris-finale-06-c1 = Thank you, Maris. Now I have my own ship and an open sky.
wh40k-act1-maris-finale-06-r1 = Fly it smart. She is a modest hull, not a flagship, yet for your first run into the Koronus Expanse you could not ask for better.
wh40k-act1-maris-finale-06-c2 = Hard to believe waking up from stasis ends with my own shuttle.
wh40k-act1-maris-finale-06-r2 = Footfall chews up the weak, yet it pays well when someone keeps their word. You kept yours.
wh40k-act1-maris-finale-07 = One last thing before you head to the shipyard. All five department heads know your face now and always have paid side work ready. Drop by Garren, Khres, Sera, Khepra, or Murochka once every twenty-four hours for a daily assignment: they pay in hard thrones and solid experience.
wh40k-act1-maris-finale-08 = Clear skies and safe void, free citizen of Footfall. Administration's doors are always open to you.

wh40k-act1-maris-post-finale-choice = Remind me where to claim my shuttle and find daily contracts.
wh40k-act1-maris-post-finale-reply = Redeem your bound [strong]Aquila[/strong] voucher at the Footfall shipyard to the south. Garren, Khres, Sera, Khepra, and Murochka offer daily contracts every 24 hours.

wh40k-daily-cooldown-format = { $hours }h { $minutes }m

wh40k-quest-daily-janitor-title = Daily: Deck Sweep
wh40k-quest-daily-janitor-summary = Garren Kell needs a fresh round of litter cleared out of living quarters, the bar, and the canteen. Use the issued trash bag and report back to Garren for pay.
wh40k-quest-daily-janitor-obj-trash = Bag the litter in the living quarters, bar, and canteen

wh40k-quest-daily-cargo-title = Daily: Cargo Sales Quota
wh40k-quest-daily-cargo-summary = Khres Van posted a daily shipment quota. Sell legitimate goods through cargo sale pallets until you hit the target value, then return to Khres for payment.
wh40k-quest-daily-cargo-obj-sales = Sell goods via cargo pallets worth (thrones)

wh40k-quest-daily-med-title = Daily: Field Medicine
wh40k-quest-daily-med-summary = Doctor Sera Holt needs steady hands tending the wounded across the station and expeditions. Heal the required total damage on other living targets and report back to Medbay.
wh40k-quest-daily-med-obj-heal = Heal damage points on other living targets

wh40k-quest-daily-eng-title = Daily: TechFab Contract
wh40k-quest-daily-eng-summary = Magos Omicron-7 Khepra opened an urgent fabrication order. No raw materials are supplied: craft or source the listed items yourself and deliver them to Khepra.
wh40k-quest-daily-eng-item-airtank = Deliver air tanks
wh40k-quest-daily-eng-item-toolbox = Deliver mechanical toolboxes
wh40k-quest-daily-eng-item-wrench = Deliver wrenches
wh40k-quest-daily-eng-item-crowbar = Deliver green crowbars
wh40k-quest-daily-eng-item-screwdriver = Deliver screwdrivers
wh40k-quest-daily-eng-item-ledtube = Deliver LED light tubes

wh40k-quest-daily-sec-title = Daily: Threat Purge
wh40k-quest-daily-sec-summary = Murochka Hawkins issued a daily bounty against hostile monsters and aggressive beasts. Eliminate the listed number of hostile creatures and return to Security for your payout.
wh40k-quest-daily-sec-obj-hunt = Eliminate hostile monsters

wh40k-quest-daily-odran-plushie-title = Pell's Special Order
wh40k-quest-daily-odran-plushie-summary = Odran Pell is looking for one rare plush toy from a special series. Your PDA will show which one. Find it and return to Pell for your reward.
wh40k-quest-daily-odran-plushie-obj = Obtain a rare plush toy
wh40k-quest-daily-odran-plushie-receiver = Return the order to Odran Pell
wh40k-quest-daily-odran-plushie-item-kaiser = Find the Kaiser plushie
wh40k-quest-daily-odran-plushie-item-ggados = Find the Gados plushie
wh40k-quest-daily-odran-plushie-item-rad = Find the Rad plushie

wh40k-quest-daily-kappa-fragments-title = Fragments of the Past
wh40k-quest-daily-kappa-fragments-summary = Kappa-9 Spanner has requested two hundred forty artifact fragments. Collect the full quantity and deliver them to the client.
wh40k-quest-daily-kappa-fragments-obj = Collect artifact fragments
wh40k-quest-daily-kappa-fragments-receiver = Deliver the order: Kappa-9 Spanner

wh40k-daily-garren-turnin-choice = [Daily Assignment] Turn in the deck sweep.
wh40k-daily-garren-turnin-reply = [action]Garren puts his hands proudly on his hips.[/action] Oh, spotless work! The decks shine again and the bartender stopped groaning. Take your thrones and experience, earned every bit. Swing by tomorrow, they will trash it again!
wh40k-daily-garren-active-choice = [Daily Assignment] Remind me what I need to sweep.
wh40k-daily-garren-active-reply = Easy stuff: you have the bag on you, hit living quarters, the bar, and the canteen until you hit the count in your PDA, then head right back here.
wh40k-daily-garren-offer-choice = [Daily Assignment] Got any cleanup work for today?
wh40k-daily-garren-offer-reply = Always got work for one of my own! Folks trashed the bar, kitchen, and living quarters all over again. Grab the bag, I sent the exact quota to your PDA. Clear it out for thrones and experience!
wh40k-daily-garren-cooldown-choice = [Daily Assignment] Any more work? (available in { $remaining })
wh40k-daily-garren-cooldown-reply = Decks are sparkling for now, take a breather! A fresh mess will pile up in { $remaining }. Drop by then!

wh40k-daily-khres-turnin-choice = [Daily Assignment] Report the cargo sales quota.
wh40k-daily-khres-turnin-reply = [action]Khres taps his ledger slate with a satisfied grin.[/action] Now that is hustle! Pallets moving, manifests balanced, warms an old quartermaster's heart. Take your well-earned thrones and experience. Always happy to see you tomorrow!
wh40k-daily-khres-active-choice = [Daily Assignment] Check on my current sales quota.
wh40k-daily-khres-active-reply = Take your time. Keep selling real cargo off the sale pallets; your PDA shows how many thrones remain on the quota. Come right back once you hit it.
wh40k-daily-khres-offer-choice = [Daily Assignment] Khres, got a trade quota for today?
wh40k-daily-khres-offer-reply = Sure do! Posted a fresh pallet sales target to your PDA. Move the goods, hit the sum, and come collect your thrones and experience!
wh40k-daily-khres-cooldown-choice = [Daily Assignment] Need another hand in Cargo? (available in { $remaining })
wh40k-daily-khres-cooldown-reply = You beat today's ledger handily, rest up a spell. A fresh quota opens in { $remaining }.

wh40k-daily-sera-turnin-choice = [Daily Assignment] Turn in the field medicine report.
wh40k-daily-sera-turnin-reply = [action]Sera checks her medical log briefly.[/action] Logs verified. You pulled real people back from the brink and saved my bay precious hours. Your throne stipend and experience are authorized. Solid work.
wh40k-daily-sera-active-choice = [Daily Assignment] Review my healing quota.
wh40k-daily-sera-active-reply = Same terms: treat the wounded across the station or expeditions until you reach the healed damage figure in your PDA. Self-treatment and staged brawls do not count.
wh40k-daily-sera-offer-choice = [Daily Assignment] Doctor, need medical assistance today?
wh40k-daily-sera-offer-reply = Koronus never runs short of wounded. I opened a daily field medicine contract for you; check your PDA for the exact target. Deliver results and I will pay in thrones and experience.
wh40k-daily-sera-cooldown-choice = [Daily Assignment] Any new medical contracts? (available in { $remaining })
wh40k-daily-sera-cooldown-reply = Today's stipend quota is closed. I can authorize another medical contract in { $remaining }.

wh40k-daily-khepra-turnin-choice = [Daily Assignment] Deliver the TechFab contract.
wh40k-daily-khepra-turnin-reply = [action]The scanner on Khepra's mechadendrite flashes green.[/action] Delivery verified. Component geometry conforms to Omnissiah tolerances. Throne compensation and cognitive experience have been dispensed. Blessed be productive labor.
wh40k-daily-khepra-turnin-missing = Delivery rejected. Required contract items are missing from your inventory. Consult the specification in your PDA, source the full batch with your own materials, and return.
wh40k-daily-khepra-offer-choice = [Daily Assignment] Magos, do you have an urgent TechFab order today?
wh40k-daily-khepra-offer-reply = Request acknowledged. A randomized TechFab specification has been uploaded to your PDA. Mechanicus reserves will not supply raw stock: manufacture or acquire the items yourself and deliver them in your hands or pack.
wh40k-daily-khepra-cooldown-choice = [Daily Assignment] Any new fabrication contracts? (available in { $remaining })
wh40k-daily-khepra-cooldown-reply = Daily fabrication cycle complete. The next specification unlocks in { $remaining }.

wh40k-daily-murochka-turnin-choice = [Daily Assignment] Report the monster purge.
wh40k-daily-murochka-turnin-reply = [action]Murochka lets out a relieved breath, then frowns on regulation.[/action] Not a scratch?! I mean, ahem, bounty closed per regulations, hostiles neutralized. Take your thrones and experience, well earned! Stop grinning, I am just glad there is less paperwork!
wh40k-daily-murochka-active-choice = [Daily Assignment] Check my current hunting bounty.
wh40k-daily-murochka-active-reply = Bounty is still open: clear out hostile monsters, your PDA shows how many remain. And by the Emperor, do not wander into a nest without medkits!
wh40k-daily-murochka-offer-choice = [Daily Assignment] Murochka, got a hunting bounty for today?
wh40k-daily-murochka-offer-reply = Do not call me that in front of the duty officers! Fine, take a daily bounty: aggressive beasts are swarming out there again. Exact count is on your PDA. Finish it for solid thrones and experience. Stay safe out there, hear me?!
wh40k-daily-murochka-cooldown-choice = [Daily Assignment] Any new hunting bounties? (available in { $remaining })
wh40k-daily-murochka-cooldown-reply = Enough playing hero for one day, get some rest! I cannot sign a new bounty for another { $remaining }. Not that I am worried about you!

wh40k-daily-odran-orders-choice = Got any special orders?
wh40k-daily-odran-orders-reply = Yes, I have something. Here, take your pick.
wh40k-daily-odran-orders-menu = What do you say?
wh40k-daily-odran-plushie-offer-choice = An order for a plush toy
wh40k-daily-odran-plushie-offer-reply = Check your PDA: it shows exactly which toy to look for. Bring me one and I will open my purse.
wh40k-daily-odran-plushie-active-choice = The plushie order — which one am I looking for?
wh40k-daily-odran-plushie-active-reply = It is all in your PDA. One toy from the special series, waiting to be found. I am in no hurry.
wh40k-daily-odran-plushie-turnin-choice = The plushie order — hand it in
wh40k-daily-odran-plushie-turnin-reply = Just the thing! This little treasure will take a worthy place in my collection. Take what I promised — and thank you.
wh40k-daily-odran-plushie-turnin-missing = The requested toy is not in your hands or pockets. Check your PDA, find the specified item, and come back.
wh40k-daily-odran-plushie-cooldown-choice = The plushie order (available in { $remaining })
wh40k-daily-odran-plushie-cooldown-reply = I already got everything I wanted today. Come back in { $remaining } — there may be a new order.
wh40k-daily-odran-back-choice = Back

wh40k-daily-kappa-orders-choice = Any assignments?
wh40k-daily-kappa-orders-reply = Request received. There are several assignments. Review them.
wh40k-daily-kappa-orders-menu = List of available tasks
wh40k-daily-kappa-fragments-offer-choice = Fragments of the Past
wh40k-daily-kappa-fragments-offer-reply = Raw material required: artifact fragments, two hundred forty units. Origin is unrestricted. Only authentic fragments are accepted. Deliver the full quantity. The reward will be issued upon acceptance.
wh40k-daily-kappa-fragments-active-choice = Fragments of the Past — required quantity?
wh40k-daily-kappa-fragments-active-reply = Two hundred forty artifact fragments. Accepted from hands, pockets, belt, and backpack. Partial delivery is not permitted. Deliver the full quantity.
wh40k-daily-kappa-fragments-turnin-choice = Fragments of the Past — hand over the fragments
wh40k-daily-kappa-fragments-turnin-reply = Quantity accepted: two hundred forty units. Assignment closed. Reward issued. The next assignment will be available in twenty-four hours.
wh40k-daily-kappa-fragments-turnin-missing = Quantity insufficient. Two hundred forty fragments required. Delivery not completed. Provide the full set.
wh40k-daily-kappa-fragments-cooldown-choice = Fragments of the Past (available in { $remaining })
wh40k-daily-kappa-fragments-cooldown-reply = Assignment already completed. Repeat issuance is possible in { $remaining }.
wh40k-daily-kappa-back-choice = Back

wh40k-quest-need-tool-in-hand = Hold the issued tool in your hand first.
