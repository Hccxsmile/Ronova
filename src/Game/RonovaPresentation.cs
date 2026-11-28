using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using Ronova.Cards;
namespace Ronova.Game;

// Presentation never owns a combat rule or delays a command. Failure cannot break gameplay.
internal static class RonovaPresentation
{
    // Persistent marks and legacy drawing share this foreground, below combat UI (0).
    internal const int CombatEffectZIndex = -1;
    private static bool errorLogged;
    private static ulong lastPunch;
    private static readonly HashSet<string> Highlights = ["FinalSettlement", "BorrowAllLife", "FinalEdict", "AllThingsDecay", "RefuseDeath", "DeathSettlement", "UniversalSilence"];
    // Authored motions and signature compositions are separate from card rules.
    private static readonly Dictionary<string,(string Clip,string Effect)> Signatures = new()
    {
        ["FinalSettlement"]=("AttackPierce","execution"),
        ["BorrowAllLife"]=("AttackSweep","reap"),
        ["FinalEdict"]=("AttackSweep","eclipse"),
        ["DeathSettlement"]=("AttackPierce","settlement"),
        ["ReverseFate"]=("AttackPierce","reap"),
        ["AllThingsDecay"]=("Judgment","power_requiem"),
        ["RefuseDeath"]=("Judgment","soul"),
        ["UniversalSilence"]=("Judgment","edict"),
        ["TemporaryDeathEdict"]=("Seal","edict"),
        ["TerminalDeathEdict"]=("Judgment","final_edict"),
        ["UndyingCurse"]=("Judgment","power_curse"),
        ["DecayStagnation"]=("Judgment","power_decay"),
        ["DecayOverflow"]=("Judgment","power_decay"),
        ["ImmortalCorruption"]=("Seal","power_decay"),
        ["DeathSetup"]=("Seal","power_decay"),
        ["UndyingDecay"]=("Guard","power_guard"),
        ["Reborn"]=("Guard","power_rebirth"),
        ["DeathTerms"]=("Seal","power_contract"),
        ["FulfillmentEcho"]=("Seal","power_contract"),
        ["RepaymentLaw"]=("Seal","power_contract"),
        ["RecurrenceLaw"]=("Judgment","power_cycle"),
        ["Requiem"]=("Judgment","power_requiem"),
        ["DeathNeverHappened"]=("Judgment","power_copy"),
        ["ErosionEcho"]=("Seal","power_cycle"),
        ["SealedLife"]=("Seal","power_archive"),
        ["BreachGift"]=("Seal","power_reserve"),
        ["LifeDeathBoundary"]=("Seal","power_boundary"),
        ["DeclareTemporaryDeath"]=("Seal","edict"),
        ["ReturnMoment"]=("Seal","soul"),
        ["GrantDeathAgain"]=("Seal","edict"),
        ["DelayEdict"]=("Seal","charge"),
        ["BorrowedDeathStrike"]=("AttackPierce","slash"),
        ["SoulReturns"]=("AttackPierce","slash"),
        ["RonovaDefend"]=("Guard","shield"),
        ["BorrowedDeathShelter"]=("Guard","shield"),
        ["ContractShelter"]=("Guard","shield"),
        ["DeadCurtain"]=("Guard","shield"),
        ["ContractSever"]=("Seal","soul")
    };
    private static (string Clip,string Effect) Profile(CardModel card) =>
        Signatures.TryGetValue(card.GetType().Name,out var profile)?profile:
        card.Type==CardType.Attack?(card.TargetType==TargetType.AllEnemies?("AttackSweep","slash"):("Attack","slash")):
        card.Type==CardType.Power?("Judgment","cast"):("Cast","cast");
    private static Node2D? Stage()
    {
        var room = NCombatRoom.Instance;
        if (!GodotObject.IsInstanceValid(room) || !room!.IsInsideTree()) return null;
        if (room.GetNodeOrNull<Node2D>("RonovaPresentation") is {} current) return current;
        var stage = new Node2D { Name = "RonovaPresentation", ZIndex = CombatEffectZIndex, ZAsRelative = false };
        stage.SetScript(GD.Load<Script>("res://Ronova/scenes/ronova_stage.gd"));
        stage.Set("audio_enabled",true);
        room.AddChild(stage);
        stage.Call("bind_selection",room.Ui?.Hand is {} hand ? (Variant)hand : default,
            NOverlayStack.Instance is {} overlays ? (Variant)overlays : default);
        return stage;
    }
    private static void Safe(Action action)
    {
        try { action(); }
        catch (Exception e) { if (!errorLogged) { errorLogged = true; ModEntry.Log.Warn("Presentation fallback: " + e); } }
    }
    private static Control? Anchor(Creature creature) => creature.GetCreatureNode()?.Hitbox;
    public static void Emit(string kind, Creature from, Creature? to = null, int tier = 0, float strength = 1)
        => Safe(() => {
            var stage = Stage(); var origin = Anchor(from); var target = Anchor(to ?? from);
            if (stage == null || !GodotObject.IsInstanceValid(origin) || !GodotObject.IsInstanceValid(target)) return;
            stage.Call("register_target",target!);
            if(kind=="sleep")
            {
                stage.Call("impact_signature","edict",stage.ToLocal(origin!.GetGlobalRect().GetCenter()),stage.ToLocal(target!.GetGlobalRect().GetCenter()));
                return;
            }
            if (kind == "wear")
            {
                var hero = from.GetCreatureNode()?.Visuals?.FindChild("RonovaActor",true,false) as Sprite2D;
                stage.Call("impact_signature", "erosion", stage.ToLocal(origin!.GetGlobalRect().GetCenter()),
                    stage.ToLocal(target!.GetGlobalRect().GetCenter()), GodotObject.IsInstanceValid(hero) ? (Variant)hero! : default);
                return;
            }
            var targetRect=target!.GetGlobalRect();
            stage.Call("emit_fx_sized", kind, stage.ToLocal(origin!.GetGlobalRect().GetCenter()), stage.ToLocal(targetRect.GetCenter()), tier, strength,
                stage.ToLocal(targetRect.Position+targetRect.Size)-stage.ToLocal(targetRect.Position));
        });
    private static void CardSignature(string family, Creature from, Creature target, bool prepare, int portrait=-1) => Safe(() => {
        var stage=Stage();var origin=Anchor(from);var destination=Anchor(target);
        if(stage==null||!GodotObject.IsInstanceValid(origin)||!GodotObject.IsInstanceValid(destination))return;
        stage.Call("register_target",destination!);
        var hero=from.GetCreatureNode()?.Visuals?.FindChild("RonovaActor",true,false) as Sprite2D;
        stage.Call(prepare?"prepare_signature":"impact_signature",family,
            stage.ToLocal(origin!.GetGlobalRect().GetCenter()),stage.ToLocal(destination!.GetGlobalRect().GetCenter()),
            GodotObject.IsInstanceValid(hero)?(Variant)hero!:default,portrait);
    });
    private static void Portrait(int variant)=>Safe(()=>Stage()?.Call("portrait",variant));
    // Supplemental compositions keep the existing per-card signature and rules.
    private static void CardAddition(CardPlay play) => Safe(() => {
        var name=play.Card.GetType().Name;
        if(name is not ("DeadCurtain" or "SpreadingDecay" or "TransformContracts" or "ContractSever" or "ReturnMoment" or "LifeDeathBoundary" or "FinalRepayment" or "DeathNeverHappened"))return;
        var caster=play.Card.Owner.Creature;
        var stage=Stage();var origin=Anchor(caster);var target=Anchor(play.Target??caster);
        if(stage==null||!GodotObject.IsInstanceValid(origin)||!GodotObject.IsInstanceValid(target))return;
        var sides=new Godot.Collections.Array<Control>();
        if(name=="SpreadingDecay"&&caster.CombatState is {} combat)
            foreach(var enemy in combat.Enemies.Where(e=>e.IsAlive&&e!=play.Target))
                if(Anchor(enemy) is {} anchor&&GodotObject.IsInstanceValid(anchor))sides.Add(anchor);
        stage.Call("card_addition",name,origin!,target!,sides,
            name=="ReturnMoment"&&play.Target is {} returning&&DeathMechanics.Sleeping(returning));
    });
    public static void Mark(string kind, Creature creature, int amount)
        => Safe(() => {
            var anchor=Anchor(creature);var stage=Stage();
            if(GodotObject.IsInstanceValid(anchor))stage?.Call("set_mark",kind,anchor!,amount);
            // Group the native body only; never the hitbox, intent or health UI.
            if(kind=="sleep"&&creature.Monster!=null&&creature.GetCreatureNode()?.Visuals is {} visuals&&
                visuals.GetCurrentBody() is {} body&&GodotObject.IsInstanceValid(body))
                stage?.Call("set_sleep_visual",body,amount>0&&creature.IsAlive);
        });
    public static void Clear()
        => Safe(() => NCombatRoom.Instance?.GetNodeOrNull<Node2D>("RonovaPresentation")?.Call("clear_all"));
    public static void DeathCue() => Safe(()=>Stage()?.Call("play_cue","dissolve"));
    // Read synchronized powers instead of remembering card plays: reload/removal and
    // duplicated cards cannot leave stale aura state, and presentation owns no rules.
    public static void Sustain(Creature creature) => Safe(() => {
        // Re-read native powers after load/removal; display must not depend on a remembered cast.
        if(creature.CombatState is {} combat)
            foreach(var enemy in combat.Enemies)
                if(enemy.GetCreatureNode()?.Visuals?.GetCurrentBody() is {} body&&GodotObject.IsInstanceValid(body))
                    Stage()?.Call("set_sleep_visual",body,enemy.IsAlive&&enemy.HasPower<TemporaryDeathPower>());
        if(Anchor(creature) is {} formAnchor && GodotObject.IsInstanceValid(formAnchor))
            Stage()?.Call("set_sovereign",formAnchor,creature.IsAlive && creature.HasPower<DeathNeverHappenedPower>());
        if(creature.Player is {} player && Stage() is {} stage)
            foreach(var pile in new[]{PileType.Hand,PileType.Draw,PileType.Discard})
                foreach(var card in pile.GetPile(player).Cards)
                    if(RonovaCardFxProfiles.Resolve(card).Portrait is >=0 and var variant)
                        stage.Call("prefetch_portrait",variant);
        var actor=creature.GetCreatureNode()?.Visuals?.FindChild("RonovaActor",true,false);
        if(actor?.HasMethod("set_combat_style")!=true)return;
        int flags=0;
        if(creature.HasPower<DecayStagnationPower>()||creature.HasPower<DecayOverflowPower>()||creature.HasPower<ImmortalCorruptionPower>()||creature.HasPower<UndyingCursePower>()||creature.HasPower<DeathSetupPower>())flags|=1;
        if(creature.HasPower<DeathTermsPower>()||creature.HasPower<FulfillmentEchoPower>()||creature.HasPower<RepaymentLawPower>())flags|=2;
        if(creature.HasPower<RebornPower>()||creature.HasPower<UndyingDecayPower>()||creature.HasPower<RecurrenceLawPower>()||creature.HasPower<RequiemPower>()||creature.HasPower<DeathNeverHappenedPower>()||creature.HasPower<ErosionEchoPower>())flags|=4;
        if(creature.HasPower<SealedLifePower>()||creature.HasPower<BreachGiftPower>()||creature.HasPower<LifeDeathBoundaryPower>())flags|=8;
        actor.Call("set_combat_style",Math.Clamp((float)creature.CurrentHp/Math.Max(1,creature.MaxHp),0f,1f),flags);
    });
    public static void Card(CardPlay play)
    {
        if (!play.IsFirstInSeries || play.Card is not V0Card) return;
        var card = play.Card; var caster = card.Owner.Creature;
        int tier = RonovaCardFxProfiles.Resolve(card).Portrait>=0 ? 2 : card.Rarity == CardRarity.Rare ? 1 : 0;
        var profile=Profile(card);
        var batch=RonovaCardFxProfiles.Resolve(card);
        Safe(()=>{
            var origin=Anchor(caster);var target=play.Target is {} selected?Anchor(selected):null;
            var focus=GodotObject.IsInstanceValid(origin)&&GodotObject.IsInstanceValid(target)?
                (target!.GetGlobalRect().GetCenter()-origin!.GetGlobalRect().GetCenter()).Normalized():Vector2.Zero;
            RonovaVisualBridge.Style(caster.GetCreatureNode()?.Visuals,batch.Clip,profile.Effect,focus);
            // Optional local-review model gets a weak real target and its card
            // identity. This never suppresses existing signatures or changes rules.
            var bossActor=caster.GetCreatureNode()?.Visuals?.FindChild("RonovaActor",true,false);
            if(bossActor?.HasMethod("set_boss_card")==true)
            {
                var visualTarget=play.Target ?? (card.TargetType==TargetType.AllEnemies
                    ? caster.CombatState?.Enemies.FirstOrDefault(e=>e.IsAlive) : null);
                var targetAnchor=visualTarget is {} enemy && enemy!=caster?Anchor(enemy):null;
                bossActor.Call("set_boss_card",card.GetType().Name,
                    GodotObject.IsInstanceValid(targetAnchor)?(Variant)targetAnchor!:default,
                    Stage() is {} bossStage?(Variant)bossStage:default);
            }
            var lightTarget=target??(card.TargetType==TargetType.AllEnemies
                ?caster.CombatState?.Enemies.FirstOrDefault(e=>e.IsAlive)?.GetCreatureNode()?.Hitbox:origin);
            if(GodotObject.IsInstanceValid(origin)&&GodotObject.IsInstanceValid(lightTarget))
                Stage()?.Call("light_card",card.GetType().Name,batch.Family,origin!,lightTarget!,
                    GodotObject.IsInstanceValid(bossActor)?(Variant)bossActor!:default,batch.Portrait,card.Type==CardType.Attack);
        });
        // AttackCommand owns attack onset. A second pre-card trigger can rewind windup
        // after selection/hooks, while casts still need their own presentation trigger.
        if (card.Type != CardType.Attack) RonovaVisualBridge.Play(caster.GetCreatureNode()?.Visuals, "Cast");
        CardAddition(play);
        var targets = play.Target != null ? new[] { play.Target } : card.TargetType == TargetType.AllEnemies
            ? caster.CombatState!.Enemies.Where(e => e.IsAlive).ToArray() : [caster];
        // Attack trails at the target follow actual damage, not the pre-card notification.
        if(card.Type==CardType.Power)
        {
            // One self composition; never duplicate the form burst per enemy.
            if(batch.Family!="sovereign")
                foreach(var target in targets)Emit(profile.Effect,caster,target,tier);
            if(batch.Portrait>=0)Portrait(batch.Portrait);
        }
        else if(card.Type!=CardType.Attack)
        {
            // Successful Sleep/Wear/Delay application owns its burst. Pre-card
            // Sleep would stack a second eye and also flash on rejected casts.
            if(batch.Family is not ("erosion" or "edict" or "sleep"))
                foreach(var target in targets)CardSignature(batch.Family,caster,target,false);
            if(batch.Portrait>=0)Portrait(batch.Portrait);
        }
        // One portrait per played card, including multi-hit/AOE attacks.
        // Only the focus target prepares; all actual hit results get their own burst.
        else if(batch.Portrait>=0&&targets.FirstOrDefault() is {} focusTarget)
            CardSignature(batch.Family,caster,focusTarget,true,batch.Portrait);
        if(tier==2&&card.Type!=CardType.Attack)Punch();
    }
    private static void Punch() => Safe(()=>{
        var now=Time.GetTicksMsec();
        if(now-lastPunch<180)return;
        lastPunch=now;
        NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,75f);
    });
    public static void Damage(Creature target, DamageResult result, Creature? dealer, CardModel? source, Player owner)
    {
        if (target != owner.Creature && dealer != owner.Creature && source?.Owner != owner) return;
        if (result.BlockedDamage > 0) Emit("block", target);
        if (dealer == owner.Creature && source is V0Card && source.Type == CardType.Attack)
        {
            Safe(()=>{if(Anchor(target) is {} impactAnchor)Stage()?.Call("light_impact",impactAnchor);});
            int tier=RonovaCardFxProfiles.Resolve(source).Portrait>=0?2:source.Rarity==CardRarity.Rare?1:0;
            CardSignature(RonovaCardFxProfiles.Resolve(source).Family,dealer,target,false);
            Safe(()=>RonovaVisualBridge.Impact(dealer.GetCreatureNode()?.Visuals,Math.Clamp((float)(result.UnblockedDamage+result.BlockedDamage)/16,.3f,1.2f)));
            if(tier==2)Punch();
        }
        if (result.UnblockedDamage <= 0) return;
        Emit("hit", target, tier: source != null && Highlights.Contains(source.GetType().Name) ? 1 : 0,
            strength: Math.Clamp((float)result.UnblockedDamage / 16f, .6f, 1.8f));
        if (target == owner.Creature) RonovaVisualBridge.Play(target.GetCreatureNode()?.Visuals, "Hit");
    }
}
