using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

internal static class SpellStartupGuardSmoke
{
    internal static void Run()
    {
        var harmony = new Harmony("test.native-spell-startup");
        var log = new ManualLogSource();
        try
        {
            NativeSpellStartupGuard.Initialize(harmony, log);
            Check(log.Messages.Count == 0, "production hooks install under HarmonyX");
            AttackDeathVisual();
            StartupFaults(log);
            AttackAfterProposal();
            BannerStartupFaults();
            StaleAndReleasedOwners();
            TriggerSpellReuse(log);
            AttackBirthFallback(log);
            PetTargetExclusion();
            DeadSpawnCallbackGuard();
            ChoiceScreenVfxGuard(log);
            ModularCardTextDedupGuard();
        }
        finally { harmony.UnpatchSelf(); }
        Console.WriteLine("PASS native spell startup guards under HarmonyX");
    }

    private static void AttackDeathVisual()
    {
        var attack = new AttackSpellController { Source = new Card() };
        ClientBridge.OwnsLiveMatch = false;
        Check(Catch(() => attack.DeathVisual()) is NullReferenceException, "missing actor reproduces the unguarded failure");
        ClientBridge.OwnsLiveMatch = true;
        attack.DeathVisual();
        var actor = new Actor();
        attack.DeathVisual(new Card { Actor = actor });
        attack.Source = new Card { Actor = actor };
        attack.DeathVisual(new Card());
        attack.DeathVisual();
        Check(actor.Deaths == 2, "preserve native death visuals for ready explicit and default actors");
        attack.Source = null;
        attack.DeathVisual();
    }

    private static void StartupFaults(ManualLogSource log)
    {
        var controller = new SpellController();
        var native = Start(controller, out var processor, out var task);
        Check(native.MoveNext() && ReferenceEquals(native.Current, SpellController.Pause), "preserve native suspension and yield value");
        Check(!native.MoveNext() && task.Applications == 1 && controller.Cleanups == 1 && log.Messages.Count == 0,
            "successful native iterator bypasses recovery");

        foreach (bool pendingTasks in new[] { false, true })
        {
            controller = new SpellController();
            var fault = new InvalidOperationException("injected startup fault");
            controller.Ready = () => throw fault;
            controller.PendingTasks = pendingTasks;
            native = Start(controller, out processor, out task);
            var queued = new PowerTaskList();
            processor.Queue.Enqueue(queued);
            Check(native.MoveNext() && !native.MoveNext(), "startup fault exits through the iterator wrapper");
            Check(task.Applications == (pendingTasks ? 0 : 1) && controller.Cleanups == 1 && controller.GetPowerTaskList() == null
                && !controller.IsProcessingTaskList() && processor.Queue.Peek() == queued && queued.Applications == 0,
                "the native callback applies current history once and leaves the next queued task intact");
            Check((ReferenceEquals(processor.Current, task) == pendingTasks)
                && log.Messages.Last().Contains(pendingTasks ? "released-awaiting-tasks" : "SPELL_STARTUP_RECOVERED") && log.Messages.Last().Contains(fault.Message),
                "recovery records the original fault");
        }

        var attackFault = new InvalidOperationException("attack already dispatched");
        var attack = new AttackSpellController { Source = new Card() };
        attack.Dispatch = () =>
        {
            attack.Source.Attacking = true;
            attack.FinishedListener = attack.Complete;
            throw attackFault;
        };
        native = Start(attack, out processor, out task);
        int messages = log.Messages.Count;
        Check(native.MoveNext() && ReferenceEquals(Catch(() => native.MoveNext()), attackFault)
            && attack.Source.Attacking && attack.FinishedListener != null && processor.Current == task
            && attack.GetPowerTaskList() == task && task.Applications == 0 && log.Messages.Count == messages,
            "partially dispatched attack keeps its listener, flags, task and original exception");

        var initial = new InvalidOperationException("startup error");
        controller = new SpellController { Ready = () => throw initial, Release = () => throw new Exception("cleanup error") };
        native = Start(controller, out processor, out task);
        Check(native.MoveNext() && ReferenceEquals(Catch(() => native.MoveNext()), initial) && task.Applications == 0
            && log.Messages.Last().Contains("cleanup error"), "failed native cleanup reports both faults and preserves the original");
    }

    private static void StaleAndReleasedOwners()
    {
        var fault = new InvalidOperationException("owner moved");
        var controller = new SpellController();
        var native = Start(controller, out var processor, out var task);
        controller.Dispatch = () => { controller.Complete(); throw fault; };
        Check(native.MoveNext() && ReferenceEquals(Catch(() => native.MoveNext()), fault) && task.Applications == 1
            && controller.Cleanups == 1, "a fault after native completion does not repeat it");

        foreach (string scope in new[] { "task", "processor", "match", "outside", "reset", "subspell", "cutscene" })
        {
            controller = scope == "cutscene" ? new CutsceneAttackSpellController() : new SpellController();
            controller.Ready = () => throw fault;
            native = Start(controller, out processor, out task);
            Check(native.MoveNext(), "coroutine has started");
            var next = new PowerTaskList();
            if (scope == "task") processor.Current = next;
            else if (scope == "processor") GameState.Instance = new GameState(new PowerProcessor { Current = task });
            else if (scope == "match") ClientBridge.DiagnosticMatchId = "other";
            else if (scope == "outside") ClientBridge.OwnsLiveMatch = false;
            else if (scope == "reset") task.Block = PegasusGame.HistoryBlock.Type.GAME_RESET;
            else if (scope == "subspell") task.IsSubSpell = true;
            Check(ReferenceEquals(Catch(() => native.MoveNext()), fault) && task.Applications == 0
                && next.Applications == 0 && controller.Cleanups == 0, "unsafe recovery preserves original fault: " + scope);
        }
    }

    private static void AttackAfterProposal()
    {
        foreach (var type in new[] { AttackType.REGULAR, AttackType.CANCELED, AttackType.ONLY_ATTACKER })
        {
            var attacker = new Card();
            var proposal = new AttackSpellController { Source = attacker };
            proposal.Dispatch = () => { attacker.EnableAttacking(true); proposal.Complete(); };
            var native = Start(proposal, out var processor, out var proposed);
            proposed.Attack = AttackType.PROPOSED;
            Check(native.MoveNext() && !native.MoveNext() && proposed.Applications == 1 && !attacker.TryClick(),
                "proposal finishes with the surviving attacker locked");
            var followup = new PowerTaskList { Attack = type };
            processor.Current = followup;
            var attack = new AttackSpellController { Source = attacker, Ready = () => throw new Exception("readiness") };
            bool clickableAtRelease = false;
            attack.Release = () => clickableAtRelease = attacker.TryClick();
            native = attack.Begin(processor, followup);
            bool terminal = type != AttackType.ONLY_ATTACKER;
            Check(native.MoveNext() && !native.MoveNext() && followup.Applications == 1 && attack.Cleanups == 1
                && clickableAtRelease == terminal && attacker.TryClick() == terminal,
                "release inherited input lock only for a terminal attack: " + type);
        }
    }

    private static void BannerStartupFaults()
    {
        foreach (var banner in new SpellController[] { new SecretSpellController(), new SigilSpellController(), new SideQuestSpellController() })
        {
            var fault = new Exception("banner not ready");
            banner.Ready = () => throw fault;
            var native = Start(banner, out var processor, out var task);
            Check(native.MoveNext() && ReferenceEquals(Catch(() => native.MoveNext()), fault) && processor.Current == task
                && banner.IsProcessingTaskList() && banner.GetPowerTaskList() == task && banner.Cleanups == 0 && task.Applications == 0,
                "preserve pre-dispatch banner ownership: " + banner.GetType().Name);
        }
    }

    private static void TriggerSpellReuse(ManualLogSource log)
    {
        var card = new Card { Entity = new Entity { Name = "Diamond Spellstone" } };
        var completed = new PowerTaskList { Completed = true };
        var next = new PowerTaskList { Completed = false };
        var spell = new Spell { m_taskList = completed };
        // Simulate a prior ACTION that finished without transitioning back to NONE.
        spell.ActivateState(FixtureState.Action);
        Check(spell.State == FixtureState.Action && spell.m_finished, "prior ACTION remains stuck finished");
        var effect = new CardEffect { m_spell = spell };
        var controller = new TriggerSpellController();
        controller.SetTaskList(next);

        ClientBridge.OwnsLiveMatch = false;
        controller.InvokeInitAndActivate(effect, card);
        Check(!controller.Finished && spell.ForceDeactivates == 0 && spell.State == FixtureState.Action,
            "without guard, second controller reusing completed ACTION never finishes");

        ClientBridge.OwnsLiveMatch = true;
        int beforeLogs = log.Messages.Count;
        controller.InvokeInitAndActivate(effect, card);
        Check(controller.Finished && spell.ForceDeactivates == 1 && spell.State == FixtureState.Action
            && log.Messages.Count == beforeLogs + 1 && log.Messages.Last().Contains("TRIGGER_SPELL_RESET_ACTIVE")
            && log.Messages.Last().Contains("Diamond Spellstone"),
            "stale ACTION with completed task is force-deactivated and second controller finishes");

        spell.m_taskList = null;
        spell.ForceDeactivates = 0;
        controller.InvokeInitAndActivate(effect, card);
        Check(controller.Finished && spell.ForceDeactivates == 1 && spell.State == FixtureState.Action,
            "stale ACTION with null task is force-deactivated and second controller finishes");

        spell.m_taskList = new PowerTaskList { Completed = false };
        spell.ForceDeactivates = 0;
        controller.InvokeInitAndActivate(effect, card);
        Check(!controller.Finished && spell.ForceDeactivates == 0 && spell.State == FixtureState.Action,
            "active ACTION with incomplete task is never disturbed");

        foreach (var otherState in new[] { FixtureState.Birth, FixtureState.Idle, FixtureState.Cancel, FixtureState.Death, FixtureState.None })
        {
            spell.ChangeStateImpl(otherState);
            spell.m_finished = false;
            spell.m_taskList = completed;
            spell.ForceDeactivates = 0;
            controller.InvokeInitAndActivate(effect, card);
            Check(spell.ForceDeactivates == 0 && spell.State == FixtureState.Action && controller.Finished,
                "non-ACTION state is never force-deactivated: " + otherState);
        }
    }

    private static void AttackBirthFallback(ManualLogSource log)
    {
        // Case 1: Friendly minion pickup already in BIRTH -> OnProcessTaskList skips native StartBirthFallback (#742).
        // Our guard arms StartBirthFallback, clears ActorAttackSpell.m_waitingToAct on timeout, and launches the attack.
        ClientBridge.OwnsLiveMatch = true;
        var spell = new ActorAttackSpell { WaitingToAct = true };
        spell.ChangeStateImpl(FixtureState.Birth);
        var attack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Troubled Double" } },
            m_sourceAttackSpell = spell,
            FriendlyPickupAlreadyInBirth = true
        };
        attack.SetProcessing(true, new PowerTaskList());
        int beforeLogs = log.Messages.Count;
        attack.InvokeProcess();
        Check(attack.BirthFallbackStarts == 1 && attack.m_birthFallbackCoroutine != null,
            "guard arms StartBirthFallback when friendly attacker enters OnProcessTaskList already in BIRTH");
        Check(spell.WaitingToAct && log.Messages.Count == beforeLogs,
            "guard does not clear m_waitingToAct or log before the 1s fallback wait completes");
        // Advance past the 1s wait while still stuck in BIRTH.
        Check(!attack.ActiveBirthFallback.MoveNext(), "wrapped WaitToForceBirthToIdle finishes after forcing IDLE");
        Check(!spell.WaitingToAct && spell.State == FixtureState.Action && attack.LaunchedAttacks == 1
            && log.Messages.Count == beforeLogs + 1 && log.Messages.Last().Contains("ATTACK_BIRTH_FALLBACK_FIRED")
            && log.Messages.Last().Contains("Troubled Double") && log.Messages.Last().Contains("clearedWaitingToAct=True"),
            "expired fallback clears m_waitingToAct, transitions BIRTH -> IDLE -> ACTION, and launches the attack");

        // Case 2: Normal friendly pickup leaves BIRTH before 1s -> StopBirthFallback cancels coroutine cleanly.
        var normalSpell = new ActorAttackSpell { WaitingToAct = true };
        normalSpell.ChangeStateImpl(FixtureState.Birth);
        var normalAttack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Troubled Double" } },
            m_sourceAttackSpell = normalSpell,
            FriendlyPickupAlreadyInBirth = true
        };
        normalAttack.SetProcessing(true, new PowerTaskList());
        beforeLogs = log.Messages.Count;
        normalAttack.InvokeProcess();
        Check(normalAttack.BirthFallbackStarts == 1 && normalAttack.m_birthFallbackCoroutine != null,
            "normal pickup arms fallback while waiting in BIRTH");
        // BIRTH finishes normally at ~0.5s: clears m_waitingToAct and transitions to IDLE.
        normalSpell.WaitingToAct = false;
        normalSpell.ActivateState(FixtureState.Idle);
        Check(normalAttack.m_birthFallbackCoroutine == null && normalAttack.LaunchedAttacks == 1
            && log.Messages.Count == beforeLogs,
            "normal BIRTH completion stops fallback, launches attack, and emits no fallback warning");

        // Case 3: Native path already armed StartBirthFallback (opponent/second attack): no duplicate start,
        // and WaitToForceBirthToIdle wrapper still clears stuck m_waitingToAct on timeout.
        var nativeSpell = new ActorAttackSpell { WaitingToAct = true };
        nativeSpell.ChangeStateImpl(FixtureState.None);
        var nativeAttack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Troubled Double" } },
            m_sourceAttackSpell = nativeSpell,
            FriendlyPickupAlreadyInBirth = false
        };
        nativeAttack.SetProcessing(true, new PowerTaskList());
        beforeLogs = log.Messages.Count;
        nativeAttack.InvokeProcess();
        Check(nativeAttack.BirthFallbackStarts == 1, "postfix does not double-start an already-armed fallback");
        Check(!nativeAttack.ActiveBirthFallback.MoveNext() && !nativeSpell.WaitingToAct && nativeAttack.LaunchedAttacks == 1
            && log.Messages.Count == beforeLogs + 1,
            "native StartBirthFallback path also clears stuck ActorAttackSpell.m_waitingToAct on timeout");

        // Case 4: Early return (e.g. CANCELED, IsProcessingTaskList == false) does not arm StartBirthFallback.
        var canceledSpell = new ActorAttackSpell { WaitingToAct = true };
        canceledSpell.ChangeStateImpl(FixtureState.Birth);
        var canceledAttack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Troubled Double" } },
            m_sourceAttackSpell = canceledSpell,
            FriendlyPickupAlreadyInBirth = true
        };
        canceledAttack.SetProcessing(false, new PowerTaskList());
        canceledAttack.InvokeProcess();
        Check(canceledAttack.BirthFallbackStarts == 0, "finished/early-return controller never arms StartBirthFallback");

        // Case 5: Plain (non-ActorAttackSpell) stuck in BIRTH still recovers cleanly with clearedWaitingToAct=False.
        var plainSpell = new Spell();
        plainSpell.ChangeStateImpl(FixtureState.Birth);
        var plainAttack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Plain Minion" } },
            m_sourceAttackSpell = plainSpell,
            FriendlyPickupAlreadyInBirth = true
        };
        plainAttack.SetProcessing(true, new PowerTaskList());
        beforeLogs = log.Messages.Count;
        plainAttack.InvokeProcess();
        Check(plainAttack.BirthFallbackStarts == 1 && !plainAttack.ActiveBirthFallback.MoveNext()
            && plainAttack.LaunchedAttacks == 1 && log.Messages.Count == beforeLogs + 1
            && log.Messages.Last().Contains("clearedWaitingToAct=False"),
            "plain Spell recovers through IDLE -> ACTION without casting to ActorAttackSpell");

        // Case 6: Outside live match, hooks are no-ops.
        ClientBridge.OwnsLiveMatch = false;
        var idleSpell = new ActorAttackSpell { WaitingToAct = true };
        idleSpell.ChangeStateImpl(FixtureState.Birth);
        var idleAttack = new AttackSpellController
        {
            Source = new Card { Entity = new Entity { Name = "Troubled Double" } },
            m_sourceAttackSpell = idleSpell,
            FriendlyPickupAlreadyInBirth = true
        };
        idleAttack.SetProcessing(true, new PowerTaskList());
        idleAttack.InvokeProcess();
        Check(idleAttack.BirthFallbackStarts == 0, "outside live match, birth fallback guard does nothing");
        ClientBridge.OwnsLiveMatch = true;
    }

    private static void PetTargetExclusion()
    {
        var spell = new Spell();
        var minion = new Entity { Name = "Chillfallen Baron", Zone = TAG_ZONE.PLAY };
        var pet = new Entity { Name = "Helmed Hound Arfus", Pet = true, Zone = TAG_ZONE.COSMETIC };
        var cosmeticNonPet = new Entity { Name = "Cosmetic Prop", Zone = TAG_ZONE.COSMETIC };
        var enchantment = new Entity { Name = "Talanji's Last Wish", Enchantment = true };

        ClientBridge.OwnsLiveMatch = false;
        Check(spell.IsValidSpellTarget(pet), "outside live match, stock IsValidSpellTarget accepts pet (reproduces #969)");
        ClientBridge.OwnsLiveMatch = true;
        Check(!spell.IsValidSpellTarget(pet), "#969: pet entity is rejected by Spell.IsValidSpellTarget");
        Check(!spell.IsValidSpellTarget(cosmeticNonPet), "#969: cosmetic-zone entity is rejected by Spell.IsValidSpellTarget");
        Check(!spell.IsValidSpellTarget(enchantment), "enchantments remain rejected");
        Check(spell.IsValidSpellTarget(minion), "normal minion targets remain accepted");
    }

    private static void DeadSpawnCallbackGuard()
    {
        var liveCard = new Card { Zone = new Zone(), Actor = new Actor() };
        liveCard.InvokeHandToPlaySummonIn();
        liveCard.InvokeStandardSpawnCharacter();
        Check(liveCard.SpawnCallbacksCompleted == 2 && liveCard.ActorReady,
            "living minion completes HandToPlay_SummonIn and StandardSpawnCharacter normally");

        var deadCard = new Card { Zone = new ZoneGraveyard(), Actor = new Actor() };
        deadCard.InvokeHandToPlaySummonIn();
        deadCard.InvokeStandardSpawnCharacter();
        Check(deadCard.SpawnCallbacksCompleted == 0 && deadCard.ActorReady,
            "#814: minion already in ZoneGraveyard skips dead spawn callbacks while still marking m_actorReady");
    }

    private static void ChoiceScreenVfxGuard(ManualLogSource log)
    {
        var processor = new PowerProcessor();
        var state = new GameState(processor);
        GameState.Instance = state;
        var rexxarScreen = new Spell { Name = "DKRexxar_HeroPower_Choice_FX_Screen(Clone)" };
        rexxarScreen.ChangeStateImpl(FixtureState.Action);
        rexxarScreen.m_taskList = new PowerTaskList { Completed = true };
        var normalSpell = new Spell { Name = "ArcaneMissiles_FX(Clone)" };
        normalSpell.ChangeStateImpl(FixtureState.Action);
        normalSpell.m_taskList = new PowerTaskList { Completed = true };

        var heroPowerCard = new Card { PlaySpell = rexxarScreen };
        state.Entities[42] = new Entity { Id = 42, Card = heroPowerCard };
        var normalCard = new Card { PlaySpell = normalSpell };
        state.Entities[43] = new Entity { Id = 43, Card = normalCard };

        var mgr = new ChoiceCardMgr();
        // Case 1 (#814 Finding 3): ordinary concealment DeactivateChoiceEffects force-retires spells lacking a DEATH state.
        var ordinaryNoDeath = new Spell { Name = "ChoiceEffect_OrdinaryNoDeath", HasDeathState = false };
        ordinaryNoDeath.ChangeStateImpl(FixtureState.Idle);
        var ordinaryWithDeath = new Spell { Name = "ChoiceEffect_OrdinaryWithDeath", HasDeathState = true };
        ordinaryWithDeath.ChangeStateImpl(FixtureState.Idle);
        var ordinaryState = new ChoiceCardMgr.ChoiceState { m_sourceEntityId = 42, m_choiceID = 9 };
        ordinaryState.m_choiceEffectSpells.Add(ordinaryNoDeath);
        ordinaryState.m_choiceEffectSpells.Add(ordinaryWithDeath);
        mgr.InvokeDeactivateChoiceEffects(ordinaryState);
        Check(ordinaryWithDeath.State == FixtureState.Death && ordinaryNoDeath.State == FixtureState.None
            && ordinaryNoDeath.ForceDeactivates == 1 && ordinaryState.m_choiceEffectSpells.Count == 0,
            "#814: ordinary DeactivateChoiceEffects force-retires spells lacking a DEATH state");

        // Case 2: WaitThenStartChoices overwriting an un-concealed ChoiceState deactivates its effect spells too.
        var leakedNoDeath = new Spell { Name = "ChoiceEffect_NoDeath", HasDeathState = false };
        leakedNoDeath.ChangeStateImpl(FixtureState.Idle);
        var leakedWithDeath = new Spell { Name = "ChoiceEffect_WithDeath", HasDeathState = true };
        leakedWithDeath.ChangeStateImpl(FixtureState.Idle);
        var firstState = new ChoiceCardMgr.ChoiceState { m_sourceEntityId = 42, m_choiceID = 10 };
        firstState.m_choiceEffectSpells.Add(leakedNoDeath);
        firstState.m_choiceEffectSpells.Add(leakedWithDeath);
        mgr.m_choiceStateMap[1] = firstState;
        mgr.InvokeWaitThenStartChoices(new Network.EntityChoices { ID = 11, PlayerId = 1 }, new PowerTaskList());
        Check(leakedWithDeath.State == FixtureState.Death && leakedNoDeath.State == FixtureState.None
            && leakedNoDeath.ForceDeactivates == 1 && firstState.m_choiceEffectSpells.Count == 0,
            "#814: overwritten ChoiceState deactivates both DEATH-capable and force-deactivate choice effect spells");

        // Case 3 (#814 Finding 1, real client order): Build-A-Beast Choice 1 conceals BEFORE OnEntitiesChosenProcessed,
        // while Choice 2 is already queued in GameState.m_queuedChoices -> screen overlay stays active between choices.
        mgr.m_choiceStateMap[1] = new ChoiceCardMgr.ChoiceState { m_sourceEntityId = 42, m_choiceID = 10 };
        state.PendingChoices[1] = new Network.EntityChoices { ID = 10, PlayerId = 1 };
        state.EnqueueChoice(new Network.EntityChoices { ID = 11, PlayerId = 1 });
        mgr.InvokeFinishedConcealChoices(1);
        state.OnEntitiesChosenProcessed(new Network.EntitiesChosen { ID = 10, PlayerId = 1 });
        Check(rexxarScreen.State == FixtureState.Action && rexxarScreen.ForceDeactivates == 0,
            "#814: screen overlay stays active when Choice 2 is queued in m_queuedChoices");

        // Case 4 (#814 Finding 1, real client order): Build-A-Beast Choice 2 conceals BEFORE OnEntitiesChosenProcessed
        // clears PendingChoices[1]; overlay must NOT retire during OnFinishedConcealChoices, and MUST retire once
        // OnEntitiesChosenProcessed clears Choice 2 with no queued follow-up.
        state.ClearQueuedChoices();
        mgr.m_choiceStateMap[1] = new ChoiceCardMgr.ChoiceState { m_sourceEntityId = 42, m_choiceID = 11 };
        state.PendingChoices[1] = new Network.EntityChoices { ID = 11, PlayerId = 1 };
        int logsBefore = log.Messages.Count;
        mgr.InvokeFinishedConcealChoices(1);
        Check(rexxarScreen.State == FixtureState.Action && rexxarScreen.ForceDeactivates == 0,
            "#814: OnFinishedConcealChoices defers cleanup while Choice 2 is still in PendingChoices");
        state.OnEntitiesChosenProcessed(new Network.EntitiesChosen { ID = 11, PlayerId = 1 });
        Check(rexxarScreen.State == FixtureState.None && rexxarScreen.ForceDeactivates == 1
            && log.Messages.Count == logsBefore + 1 && log.Messages.Last().Contains("CHOICE_SCREEN_VFX_RETIRED"),
            "#814: lingering DKRexxar_HeroPower_Choice_FX_Screen is retired after OnEntitiesChosenProcessed clears Choice 2");

        // Case 5: Non-screen play spells are never touched even after OnEntitiesChosenProcessed.
        mgr.m_choiceStateMap[1] = new ChoiceCardMgr.ChoiceState { m_sourceEntityId = 43, m_choiceID = 12 };
        state.PendingChoices[1] = new Network.EntityChoices { ID = 12, PlayerId = 1 };
        mgr.InvokeFinishedConcealChoices(1);
        state.OnEntitiesChosenProcessed(new Network.EntitiesChosen { ID = 12, PlayerId = 1 });
        Check(normalSpell.State == FixtureState.Action && normalSpell.ForceDeactivates == 0,
            "non-screen play spell is untouched by choice screen cleanup");
    }

    private static void ModularCardTextDedupGuard()
    {
        ClientBridge.OwnsLiveMatch = false;
        var inactive = new ModularEntityCardTextBuilder { Raw = "<b>Poisonous</b>\n<b>Elusive</b>\n<b>Elusive</b>" };
        Check(inactive.BuildFormattedText(new Entity()) == inactive.Raw,
            "inactive match preserves raw modular card text");

        ClientBridge.OwnsLiveMatch = true;
        var en = new ModularEntityCardTextBuilder { Raw = "<b>Poisonous</b>\n<b>Elusive</b>\n<b>Elusive</b>" };
        Check(en.BuildFormattedText(new Entity()) == "<b>Poisonous</b>\n<b>Elusive</b>"
            && en.BuildCardTextInHistory(new Entity()) == "<b>Poisonous</b>\n<b>Elusive</b>",
            "#814: duplicate standalone bold keyword line is deduplicated in hand and history");

        var zh = new ModularEntityCardTextBuilder { Raw = "<b>剧毒</b>\n<b>扰魔</b>\n<b>扰魔</b>" };
        Check(zh.BuildFormattedText(new Entity()) == "<b>剧毒</b>\n<b>扰魔</b>",
            "#814: localized standalone bold keyword line is deduplicated");

        var mixed = new ModularEntityCardTextBuilder { Raw = "<b>Battlecry:</b> Deal 1 damage.\n<b>Battlecry:</b> Draw a card." };
        Check(mixed.BuildFormattedText(new Entity()) == mixed.Raw,
            "non-standalone bold lines with card text are preserved intact");
    }

    private static IEnumerator Start(SpellController controller, out PowerProcessor processor, out PowerTaskList task)
    {
        ClientBridge.OwnsLiveMatch = true;
        ClientBridge.DiagnosticMatchId = "offline-fixture";
        task = new PowerTaskList();
        processor = new PowerProcessor { Current = task };
        GameState.Instance = new GameState(processor);
        return controller.Begin(processor, task);
    }

    private static Exception Catch(Action action)
    {
        try { action(); return null; }
        catch (Exception error) { return error; }
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }
}

// Test doubles model ownership and the callback boundary exercised by the production patch.
internal sealed class Actor
{
    internal int Deaths;
    internal bool TextBlocked;
    internal int Preloads;
    internal int Births;
    internal int FullUpdates;
    internal int TextUpdates;
    internal bool ThrowOnBirth;
    internal Card Card;
    internal Entity Entity;
    internal readonly Dictionary<SpellType, Spell> Spells = new Dictionary<SpellType, Spell>();
    internal readonly List<string> FsmEvents = new List<string>();
    public void SetBlockTextComponentUpdate(bool value) => TextBlocked = value;
    public Entity GetEntity() => Entity ?? Card?.Entity;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public Spell GetSpell(SpellType type)
    {
        Preloads++;
        return Spells.TryGetValue(type, out var spell) ? spell : null;
    }
    public void ActivateSpellBirthState(SpellType type)
    {
        if (ThrowOnBirth) throw new InvalidOperationException("injected visual fault");
        Births++;
    }
    public void UpdateAllComponents(bool value) => FullUpdates++;
    public void UpdateTextComponents() => TextUpdates++;
    internal bool Shown, ActorDestroyed;
    internal Spell LoadedOutSpell;
    public void Show() => Shown = true;
    public void Hide() => Shown = false;
    public bool IsShown() => Shown;
    public void Destroy() => ActorDestroyed = true;
    public object GetSpellIfLoaded(SpellType type) => LoadedOutSpell;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void UpdateActivatableMinionPips(GAME_TAG tagChanged = GAME_TAG.TAG_NOT_SET, int newValue = 1)
    {
        var ent = Card?.GetEntity() ?? Entity;
        if (ent == null || ent.GetZone() != TAG_ZONE.PLAY) return;
        bool isOldGod = ent.GetTag((int)GAME_TAG.OLD_GOD) != 0;
        bool isActivatable = isOldGod || ent.GetTag((int)GAME_TAG.TITAN) != 0 || ent.GetTag((int)GAME_TAG.ACTIVATABLE_MINION) != 0;
        if (!isActivatable) return;
        var spell = GetSpell(isOldGod ? SpellType.OLD_GOD_PIPS : SpellType.TITAN_PIPS);
        if (spell == null || spell.State == FixtureState.Birth) return;
        if (newValue == 0) { FsmEvents.Add("Birth"); return; }
        switch (tagChanged)
        {
            case GAME_TAG.ACTIVATABLE_MINION_ABILITY_USED_1: FsmEvents.Add("DeactivateLeftPip"); break;
            case GAME_TAG.ACTIVATABLE_MINION_ABILITY_USED_2: FsmEvents.Add("DeactivateCenterPip"); break;
            case GAME_TAG.ACTIVATABLE_MINION_ABILITY_USED_3: FsmEvents.Add("DeactivateRightPip"); break;
            case GAME_TAG.ACTIVATABLE_MINION_ABILITY_USED_4: FsmEvents.Add("DeactivateFourthPip"); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void UpdateUldirQuarantinePips(GAME_TAG tagChanged = GAME_TAG.TAG_NOT_SET, int newValue = 1)
    {
        var ent = Card?.GetEntity() ?? Entity;
        if (ent == null || ent.GetZone() != TAG_ZONE.PLAY || ent.GetTag((int)GAME_TAG.ULDIR_QUARANTINE_TRACKER) == 0) return;
        var spell = GetSpell(SpellType.ULDIR_QUARANTINE_TRACKER);
        if (spell == null || spell.State == FixtureState.Birth) return;
        if (newValue == 0) { FsmEvents.Add("Birth"); return; }
        switch (tagChanged)
        {
            case GAME_TAG.ULDIR_QUARANTINE_PIP_BLOOD: FsmEvents.Add("ActivateBloodRune"); break;
            case GAME_TAG.ULDIR_QUARANTINE_PIP_FROST: FsmEvents.Add("ActivateFrostRune"); break;
            case GAME_TAG.ULDIR_QUARANTINE_PIP_UNHOLY: FsmEvents.Add("ActivateUnholyRune"); break;
        }
    }
}

internal enum GAME_TAG
{
    TAG_NOT_SET = 0,
    ZONE = 49,
    TITAN = 2772,
    ACTIVATABLE_MINION_ABILITY_USED_1 = 3140,
    ACTIVATABLE_MINION_ABILITY_USED_2 = 3141,
    ACTIVATABLE_MINION_ABILITY_USED_3 = 3142,
    OLD_GOD = 4754,
    ACTIVATABLE_MINION = 4786,
    ACTIVATABLE_MINION_ABILITY_USED_4 = 4790,
    ULDIR_QUARANTINE_TRACKER = 4947,
    ULDIR_QUARANTINE_PIP_BLOOD = 4948,
    ULDIR_QUARANTINE_PIP_FROST = 4949,
    ULDIR_QUARANTINE_PIP_UNHOLY = 4950,
}

internal enum SpellType { NONE, DAMAGE, SUMMON_OUT, TITAN_PIPS = 242, OLD_GOD_PIPS = 320, ULDIR_QUARANTINE_TRACKER = 333 }
internal enum TAG_ZONE { INVALID, PLAY, GRAVEYARD, HAND, COSMETIC = 9 }
internal enum TAG_CARDTYPE { INVALID, MINION, SPELL, PET }
internal enum TAG_PREMIUM { NORMAL = 0, GOLDEN = 1, DIAMOND = 2, SIGNATURE = 3 }
internal partial class Zone
{
    internal TAG_ZONE m_ServerTag;
    internal int LayoutUpdates;
    public void UpdateLayout() => LayoutUpdates++;
}
internal sealed class ZoneGraveyard : Zone { }
internal sealed class ZoneWeapon : Zone { }
internal sealed class ZoneHand : Zone { public ZoneHand() { m_ServerTag = TAG_ZONE.HAND; } }
internal sealed class ZonePlay : Zone { public ZonePlay() { m_ServerTag = TAG_ZONE.PLAY; } }
internal sealed class ZoneHero : Zone { public ZoneHero() { m_ServerTag = TAG_ZONE.PLAY; } }
internal sealed class ZoneChangeList
{
    internal PowerTaskList TaskList;
    public PowerTaskList GetTaskList() => TaskList;
}
internal sealed class ZoneChange
{
    internal ZoneChangeList ParentList;
    public ZoneChangeList GetParentList() => ParentList;
}

internal sealed class Player
{
    internal Card WeaponCard;
    public Card GetWeaponCard() => WeaponCard;
}

internal sealed class Entity
{
    internal int Id;
    internal bool Hero;
    internal bool Weapon;
    internal bool Pet;
    internal bool Enchantment;
    internal int Damage;
    internal Card Card;
    internal string Name;
    internal TAG_ZONE Zone = TAG_ZONE.PLAY;
    internal TAG_CARDTYPE CardType = TAG_CARDTYPE.MINION;
    internal TAG_PREMIUM Premium = TAG_PREMIUM.NORMAL;
    internal string CardId = "TEST_001";
    internal int PremiumVariantId;
    internal bool QueuedChangeEntity;
    internal Player OwnerPlayer;
    internal readonly Dictionary<int, int> Tags = new Dictionary<int, int>();
    public int GetEntityId() => Id;
    public string GetName() => Name;
    public string GetCardId() => CardId;
    public bool IsHero() => Hero;
    public bool IsWeapon() => Weapon;
    public bool IsPet() => Pet;
    public int GetDamage() => Damage;
    public Card GetCard() => Card;
    public TAG_ZONE GetZone() => Zone;
    public TAG_CARDTYPE GetCardType() => CardType;
    public TAG_PREMIUM GetPremiumType() => Premium;
    public int GetPremiumVariantID() => PremiumVariantId;
    public bool HasQueuedChangeEntity() => QueuedChangeEntity;
    public Player GetController() => OwnerPlayer;
    public int GetTag(int tag) => tag == (int)GAME_TAG.ZONE ? (Tags.TryGetValue(tag, out int z) ? z : (int)Zone)
        : Tags.TryGetValue(tag, out int value) ? value : 0;
}

internal static class Network
{
    internal sealed class HistMetaData { public int MetaType; }
    internal sealed class EntityChoices { public int ID; public int PlayerId; }
    internal sealed class EntitiesChosen { public int ID; public int PlayerId; }
}

namespace UnityEngine
{
    internal static class Time { internal static float Now; public static float realtimeSinceStartup => Now; }
}

internal partial class Card
{
    internal UnityEngine.GameObject GameObj;
    internal Actor Actor;
    internal Entity Entity;
    internal Player Controller;
    internal Zone Zone;
    internal Spell PlaySpell, TriggerSpell;
    internal bool Attacking;
    internal int MetaCalls;
    internal int TransitionCalls;
    internal int SpawnCallbacksCompleted;
    internal bool ThrowOnTransition;
    internal bool m_actorReady;
    internal bool ActorReady => m_actorReady;
    public void EnableAttacking(bool value) => Attacking = value;
    internal bool TryClick() => !Attacking;
    public Actor GetActor() => Actor;
    public Entity GetEntity() => Entity;
    public Player GetController() => Controller;
    public Zone GetZone() => m_zone ?? Zone;
    public Spell GetPlaySpell(int index, bool loadIfNeeded = true) => index == 0 ? PlaySpell : null;
    public Spell GetTriggerSpell(int index, bool loadIfNeeded = true) => index == 0 ? TriggerSpell : null;
    internal void InvokeHandToPlaySummonIn() => OnSpellFinished_HandToPlay_SummonIn(null, null);
    internal void InvokeStandardSpawnCharacter() => OnSpellFinished_StandardSpawnCharacter(null, null);
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnSpellFinished_HandToPlay_SummonIn(Spell spell, object userData)
    {
        Actor?.Show();
        m_actorReady = true;
        m_inputEnabled = true;
        SpawnCallbacksCompleted++;
        SummonInFinishes++;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnSpellFinished_StandardSpawnCharacter(Spell spell, object userData)
    {
        m_actorReady = true;
        SpawnCallbacksCompleted++;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnMetaData(Network.HistMetaData meta) { MetaCalls++; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void TransitionToZone(Zone zone, ZoneChange change)
    {
        if (ThrowOnTransition) throw new InvalidOperationException("injected zone transition fault");
        TransitionCalls++;
    }
}

internal sealed class ChoiceCardMgr
{
    public sealed class ChoiceState
    {
        public int m_sourceEntityId;
        public int m_choiceID;
        public List<Spell> m_choiceEffectSpells = new List<Spell>();
    }

    internal Dictionary<int, ChoiceState> m_choiceStateMap = new Dictionary<int, ChoiceState>();

    internal IEnumerator InvokeWaitThenStartChoices(Network.EntityChoices choices, PowerTaskList preTaskList) =>
        WaitThenStartChoices(choices, preTaskList);
    internal void InvokeDeactivateChoiceEffects(ChoiceState state) => DeactivateChoiceEffects(state);
    internal void InvokeFinishedConcealChoices(int playerId) => OnFinishedConcealChoices(playerId);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private IEnumerator WaitThenStartChoices(Network.EntityChoices choices, PowerTaskList preChoiceTaskList)
    {
        m_choiceStateMap[choices.PlayerId] = new ChoiceState();
        yield break;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void DeactivateChoiceEffects(ChoiceState state)
    {
        if (state == null) return;
        foreach (var spell in state.m_choiceEffectSpells)
            if (spell != null && spell.HasUsableState(FixtureState.Death))
                spell.ActivateState(FixtureState.Death);
        state.m_choiceEffectSpells.Clear();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnFinishedConcealChoices(int playerId)
    {
        m_choiceStateMap.Remove(playerId);
    }
}

internal class SpellController
{
    internal static readonly object Pause = new object();
    private PowerTaskList task;
    private PowerProcessor processor;
    private bool processing, finishRequested;
    internal Action Ready, Dispatch, Release;
    internal Card Source;
    internal int Cleanups;
    internal bool PendingTasks;

    internal IEnumerator Begin(PowerProcessor owner, PowerTaskList list)
    {
        task = list;
        processor = owner;
        processing = true;
        return WaitForCardsThenDoTaskList();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private IEnumerator WaitForCardsThenDoTaskList()
    {
        yield return Pause;
        if (IsCardBusy(Source)) yield break;
        if (Dispatch == null) Complete();
        else Dispatch();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool IsCardBusy(Card card)
    {
        Ready?.Invoke();
        return false;
    }

    internal void Complete()
    {
        ForceKill();
        if (Cleanups == 0) OnFinished();
    }

    public void ForceKill()
    {
        Release?.Invoke();
        processing = false;
        task = null;
        if (!PendingTasks)
        {
            processor.Current.Applications++;
            processor.Current = null;
        }
        if (finishRequested) OnFinished();
    }

    protected virtual void OnFinished()
    {
        if (processing) finishRequested = true;
        else Cleanups++;
    }

    public bool IsProcessingTaskList() => processing;
    public Card GetSource() => Source;
    public PowerTaskList GetPowerTaskList() => task;
    internal readonly List<Card> ControllerTargets = new List<Card>();
    [MethodImpl(MethodImplOptions.NoInlining)]
    protected Card GetTargetCardFromPowerTask(PowerTask powerTask) => powerTask?.Power as Card;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void AddTarget(Card card) { if (card != null) ControllerTargets.Add(card); }
    internal Card InvokeGetTargetCard(PowerTask powerTask) => GetTargetCardFromPowerTask(powerTask);
    internal void SetTaskList(PowerTaskList list) => task = list;
    internal void SetProcessing(bool isProcessing, PowerTaskList list) { processing = isProcessing; task = list; }
    public static implicit operator bool(SpellController ctrl) => ctrl != null && !ctrl.Destroyed;
    // Simulates Unity's fake-null: a destroyed controller compares == null while staying
    // reference-non-null, which is what ReferenceEquals must see through.
    public static bool operator ==(SpellController left, SpellController right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (ReferenceEquals(right, null)) return !ReferenceEquals(left, null) && left.Destroyed;
        return false;
    }
    public static bool operator !=(SpellController left, SpellController right) => !(left == right);
    internal bool Destroyed;
}

internal class AttackSpellController : SpellController
{
    internal AttackType m_attackType = AttackType.REGULAR;
    internal Spell m_sourceAttackSpell;
    internal object m_birthFallbackCoroutine;
    internal IEnumerator ActiveBirthFallback;
    internal bool FriendlyPickupAlreadyInBirth;
    internal int BirthFallbackStarts;
    internal int LaunchedAttacks;
    internal Action FinishedListener;
    internal void DeathVisual(Card source = null) => ActivateSpellDeathState(source);

    [MethodImpl(MethodImplOptions.NoInlining)]
    protected bool AddPowerSourceAndTargets(PowerTaskList taskList) { return true; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    protected void OnProcessTaskList()
    {
        if (m_sourceAttackSpell == null || !IsProcessingTaskList()) return;
        m_sourceAttackSpell.AddStateStartedCallback(OnSourceAttackStateStarted);
        if (FriendlyPickupAlreadyInBirth)
        {
            // Mirrors Blizzard's friendly branch: if already in BIRTH, skips both ActivateState(BIRTH) and StartBirthFallback().
            if (m_sourceAttackSpell.State != FixtureState.Idle && m_sourceAttackSpell.State != FixtureState.Action)
            {
                if (m_sourceAttackSpell.State != FixtureState.Birth)
                {
                    m_sourceAttackSpell.ActivateState(FixtureState.Birth);
                    StartBirthFallback();
                }
            }
            else
            {
                StopBirthFallback();
                m_sourceAttackSpell.ActivateState(FixtureState.Action);
            }
        }
        else if (m_sourceAttackSpell.State != FixtureState.Idle && m_sourceAttackSpell.State != FixtureState.Action)
        {
            m_sourceAttackSpell.ActivateState(FixtureState.Birth);
            StartBirthFallback();
        }
    }

    private void OnSourceAttackStateStarted(Spell spell, FixtureState prevState)
    {
        if (spell.State == FixtureState.Idle)
        {
            StopBirthFallback();
            spell.ActivateState(FixtureState.Action);
        }
        else if (spell.State == FixtureState.Action)
        {
            StopBirthFallback();
            spell.RemoveStateStartedCallback(OnSourceAttackStateStarted);
            LaunchedAttacks++;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void StartBirthFallback()
    {
        StopBirthFallback();
        BirthFallbackStarts++;
        ActiveBirthFallback = WaitToForceBirthToIdle();
        m_birthFallbackCoroutine = ActiveBirthFallback;
        // Unity StartCoroutine advances immediately to the first yield (WaitForSeconds(1f)).
        if (!ActiveBirthFallback.MoveNext()) m_birthFallbackCoroutine = null;
    }

    private void StopBirthFallback()
    {
        m_birthFallbackCoroutine = null;
        ActiveBirthFallback = null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private IEnumerator WaitToForceBirthToIdle()
    {
        yield return Pause;
        m_birthFallbackCoroutine = null;
        if (m_sourceAttackSpell != null && m_sourceAttackSpell.State == FixtureState.Birth)
            m_sourceAttackSpell.ActivateState(FixtureState.Idle);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    protected void MoveSourceHeroBack(Card hero) { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnHeroMoveBackFinished() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    protected void FinishEverything() { }

    internal bool InvokeAddPowerSourceAndTargets(PowerTaskList taskList) => AddPowerSourceAndTargets(taskList);
    internal void InvokeProcess() => OnProcessTaskList();
    internal void InvokeMoveBack(Card hero) => MoveSourceHeroBack(hero);
    internal void InvokeFinishEverything() => FinishEverything();
    internal void InvokeOnFinished() => OnFinished();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ActivateSpellDeathState(Card source)
    {
        var card = source ?? GetSource();
        if (card != null) card.Actor.Deaths++;
    }
}

internal sealed class CutsceneAttackSpellController : AttackSpellController { }
internal sealed class CardEffect { internal Spell m_spell; }
internal sealed class TriggerSpellController : SpellController
{
    internal bool Finished;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void InitTriggerSpell(CardEffect effect, Card card) { }

    internal void InvokeInitAndActivate(CardEffect effect, Card card)
    {
        Finished = false;
        effect.m_spell.ClearCallbacks();
        InitTriggerSpell(effect, card);
        effect.m_spell.AddFinishedCallback(() => Finished = true);
        effect.m_spell.ActivateState(FixtureState.Action);
    }
}
internal enum AttackType { INVALID, REGULAR, PROPOSED, CANCELED, ONLY_ATTACKER }

internal sealed class PowerTask
{
    internal object Power;
    public object GetPower() => Power;
}

internal sealed class PowerTaskList
{
    internal int Applications;
    internal PegasusGame.HistoryBlock.Type Block;
    internal bool IsSubSpell;
    internal AttackType Attack;
    internal PowerTaskList Origin;
    internal bool Completed;
    internal List<PowerTask> Tasks = new List<PowerTask>();
    public AttackType GetAttackType() => Attack;
    public int GetId() => 524;
    public bool IsComplete() => Completed;
    public PegasusGame.HistoryBlock.Type GetBlockType() => Block;
    public bool IsSubSpellTaskList() => IsSubSpell;
    public PowerTaskList GetOrigin() => Origin ?? this;
    public List<PowerTask> GetTaskList() => Tasks;
}

internal sealed class PowerProcessor
{
    internal readonly Queue<PowerTaskList> Queue = new Queue<PowerTaskList>();
    internal readonly List<PowerTaskList> AllTaskLists = new List<PowerTaskList>();
    internal PowerTaskList Current;
    internal bool HistoryBlocking;
    internal int HistoryFinishes;
    public PowerTaskList GetCurrentTaskList() => Current;
    public bool IsHistoryBlocking() => HistoryBlocking;
    public void ForceStopHistoryBlocking() => HistoryBlocking = false;
    public void ForEachTaskList(Action<int, PowerTaskList> action)
    {
        for (int i = 0; i < AllTaskLists.Count; i++) action(i, AllTaskLists[i]);
    }
    internal void OnBigCardFinished() { HistoryBlocking = false; HistoryFinishes++; }
}

internal sealed class GameState
{
    private sealed class QueuedChoice
    {
        public object m_packet;
    }

    private readonly PowerProcessor processor;
    internal readonly Dictionary<int, Entity> Entities = new Dictionary<int, Entity>();
    internal readonly Dictionary<int, Network.EntityChoices> PendingChoices = new Dictionary<int, Network.EntityChoices>();
    private readonly Queue<QueuedChoice> m_queuedChoices = new Queue<QueuedChoice>();
    internal static GameState Instance;
    internal GameState(PowerProcessor processor) { this.processor = processor; }
    public static GameState Get() => Instance;
    public PowerProcessor GetPowerProcessor() => processor;
    public Entity GetEntity(int id) => Entities.TryGetValue(id, out var ent) ? ent : null;
    public Network.EntityChoices GetEntityChoices(int playerId) =>
        PendingChoices.TryGetValue(playerId, out var c) ? c : null;
    internal void EnqueueChoice(Network.EntityChoices choices) =>
        m_queuedChoices.Enqueue(new QueuedChoice { m_packet = choices });
    internal void ClearQueuedChoices() => m_queuedChoices.Clear();
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnEntitiesChosenProcessed(Network.EntitiesChosen chosen)
    {
        PendingChoices.Remove(chosen.PlayerId);
        if (m_queuedChoices.Count > 0) m_queuedChoices.Dequeue();
    }
}

internal sealed class ModularEntityCardTextBuilder
{
    internal string Raw = "";
    [MethodImpl(MethodImplOptions.NoInlining)]
    public string BuildFormattedText(Entity entity) => Raw;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public string BuildCardTextInHistory(Entity entity) => Raw;
}

internal static class ClientBridge
{
    internal static bool OwnsLiveMatch;
    internal static string DiagnosticMatchId;
}

namespace PegasusGame
{
    internal static class HistoryBlock { internal enum Type { ATTACK, GAME_RESET } }
}

namespace BepInEx.Logging
{
    internal sealed class ManualLogSource
    {
        internal readonly List<string> Messages = new List<string>();
        public void LogInfo(object message) => Messages.Add(message.ToString());
        public void LogWarning(object message) => Messages.Add(message.ToString());
    }
}
