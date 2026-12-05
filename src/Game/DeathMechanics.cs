using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using Ronova.Cards;
namespace Ronova.Game;

public sealed class EnemyDeathState
{
    public bool Ever, Sleeping, SkipAction, PreserveMove, Waking;
    public int WakeTurn, ReturnedTurn=-1;
    public int WakeWear;
    public CardModel? WakeWearSource;
    public TerminalEdictReturn? TerminalEdict;
    public Player? Caster;
    public FullWearTransfer? FullWearTransfer;
    public Creature? DeathDealer;
    public bool WearDeathTransferred;
    public int RefundedWearForSoul;
}
public sealed class PlayerDeathState
{
    public int Turn, QueuedDraw;
    public bool WearDrawUsed;
    public bool CorruptionUsed, GrowthUsed, OverflowDrawUsed, BoundaryUsed, StagnationUsed;
    public FinalRuleState Rules { get; }=new();
    public DeferredLoss Debt { get; }=new();
    public HashSet<Creature> DeferredEnemies { get; }=[];
    public HashSet<Creature> ActiveDeferredEnemies { get; }=[];
    public List<(Creature Target,CardModel Source,int Due,int Amount)> WearReturns { get; }=[];
    public bool UndyingBlockUsed;
    public Creature? OverflowTarget;
    public CardModel? WearIndependentCard;
    public Creature? WearIndependentTarget;
}
public static class DeathMechanics
{
    private static ConditionalWeakTable<Creature,EnemyDeathState> enemies=new();
    private static ConditionalWeakTable<Player,PlayerDeathState> players=new();
    public static EnemyDeathState Enemy(Creature c)=>enemies.GetValue(c,_=>new());
    public static PlayerDeathState Player(Player p)=>players.GetValue(p,_=>new());
    // The power is the synchronized/saveable source of truth. The weak-table record only
    // carries transient callbacks and wake rewards while the current process is alive.
    public static bool HasSleepHistory(Player p)=>FinalMechanics.State(p).HadTemporaryDeath||p.Creature.CombatState!.Enemies.Any(e=>Enemy(e).Ever||Sleeping(e)||ReturnProtected(e));
    public static bool Sleeping(Creature? c)=>c?.HasPower<TemporaryDeathPower>()==true;
    public static bool SleepDamageBlocked(Creature? target)=>Sleeping(target)&&!target!.HasPower<TerminalSleepPower>();
    public static void Reset(Player p)
    {
        Player(p).Debt.Clear();
        DebtDisplay.Sync(p);
        players.Remove(p);
        if(p.Creature.CombatState is {} combat) foreach(var enemy in combat.Enemies) enemies.Remove(enemy);
    }
    public static bool ExtendedWearEffect(Creature? c)=>c?.CombatState?.Players.Any(p=>p.Creature.HasPower<UndyingCursePower>())==true;
    public static int EffectiveWear(Creature c)=>CombatRules.EffectiveWear(Wear(c),ExtendedWearEffect(c));
    public static int Wear(Creature c)=>CombatRules.StoredWear(c.GetPower<WearPower>()?.Amount??0);
    /// <summary>玩家通过卡牌施加磨损。</summary>
    public static Task ApplyWear(PlayerChoiceContext ctx,Creature target,int n,CardModel card)
        =>ApplyWear(ctx,target,n,card.Owner,card);
    /// <summary>Returning previously paid wear restores storage without treating it as newly earned wear.</summary>
    public static async Task RefundWear(PlayerChoiceContext ctx,Creature target,int n,CardModel card)
    {
        int before=Wear(target);
        await ApplyWear(ctx,target,n,card.Owner,card,includeCardBonus:false,rewardNewWear:false);
        Enemy(target).RefundedWearForSoul+=Math.Max(0,Wear(target)-before);
    }
    /// <summary>
    /// 统一的"玩家施加磨损"入口（卡牌、遗物转移等都走这里）。
    /// 视为一次完整施加事件：人工制品按一次结算，阈值与溢出照常触发。
    /// </summary>
    public static async Task ApplyWear(PlayerChoiceContext ctx,Creature target,int n,Player owner,CardModel? card,bool includeCardBonus=true,bool rewardNewWear=true)
    {
        if(!target.IsAlive||n<=0||!CombatManager.Instance.IsInProgress||CombatManager.Instance.IsEnding)return;
        var state=Player(owner);
        bool playerTurn=owner.Creature.CombatState!.CurrentSide==CombatSide.Player;
        // Merge the bonus into each original application; never recursively apply Wear.
        // Refunds and exact doubling opt out through the existing shared flags.
        bool bonus=rewardNewWear&&includeCardBonus&&playerTurn&&owner.Creature.GetPower<DecayStagnationPower>() is not null;
        int before=Wear(target);
        long requested=(long)n+(bonus?Math.Max(0,owner.Creature.GetPower<DecayStagnationPower>()!.Amount):0);
        // Bound before PowerCmd adds to its existing int amount, as well as in SetAmount.
        n=CombatRules.WearIncrease(before,(int)Math.Min(CombatRules.MaximumStoredWear,requested));
        if(n<=0)return;
        if(bonus)state.StagnationUsed=true;
        int artifactBefore=target.GetPower<MegaCrit.Sts2.Core.Models.Powers.ArtifactPower>()?.Amount??0;
        PowerModel? applied;
        try{applied=await PowerCmd.Apply<WearPower>(ctx,target,n,owner.Creature,card);}
        catch{if(bonus)state.StagnationUsed=false;throw;}
        int after=Wear(target),artifactAfter=target.GetPower<MegaCrit.Sts2.Core.Models.Powers.ArtifactPower>()?.Amount??0;
        bool accepted=applied!=null&&artifactAfter==artifactBefore&&after>before;
        if(bonus&&!accepted)state.StagnationUsed=false;
        int overflow=rewardNewWear?CombatRules.RewardedWearOverflow(before,after):0;
        RonovaPresentation.Mark("wear",target,after);
        if(after>before)RonovaPresentation.Emit("wear",owner.Creature,target);
        if(accepted&&after>50&&after>before&&owner.Creature.HasPower<UndyingCursePower>())RonovaPresentation.Emit("trigger_curse",owner.Creature,target);
        if(accepted&&rewardNewWear&&card!=null&&playerTurn&&owner.Creature.GetPower<DeathSetupPower>() is {} setup&&FinalMechanics.ClaimCardReward(owner,card,FinalMechanics.State(owner).SetupPlays))
        {await CardPileCmd.Draw(ctx,setup.Amount,owner);}
        if(accepted&&overflow>0&&target.IsAlive&&owner.Creature.GetPower<DecayOverflowPower>() is {} overflowPower)
        {
            var previous=state.OverflowTarget;state.OverflowTarget=target;
            try{await GameApi.Damage(ctx,target,(decimal)overflow*Math.Max(1,overflowPower.Amount),ValueProp.Unpowered,owner.Creature,null,null);}
            finally{state.OverflowTarget=previous;}
        }
    }
    /// <summary>
    /// Consumes up to <paramref name="maximum"/> wear and runs the consumption triggers. When a card damages before
    /// consuming, pass the wear read before the hit as <paramref name="capturedWear"/>: a creature that dies loses all
    /// powers immediately, so re-reading after the hit would always return 0 and silently drop 腐朽回响/残朽不灭 triggers.
    /// </summary>
    public static async Task<int> ConsumeWear(PlayerChoiceContext ctx,Creature target,int maximum,CardModel card,int? capturedWear=null,WearRefundBudget? refund=null)
    {
        int before=Wear(target),n=CombatRules.Consume(capturedWear??before,maximum);
        if(n==0)return 0;
        if(target.GetPower<WearPower>() is {} power) await PowerCmd.ModifyAmount(ctx,power,-n,null,card);
        // Living targets count actual removal after hooks; lethal-hit callers preserve their pre-hit payment.
        if(target.IsAlive)n=Math.Min(n,Math.Max(0,before-Wear(target)));
        if(n==0)return 0;
        RonovaPresentation.Mark("wear",target,Wear(target));
        RonovaPresentation.Emit("consume",card.Owner.Creature,target);
        var state=Player(card.Owner);var rules=FinalMechanics.State(card.Owner);rules.WearConsumedThisTurn=true;
        var enemyState=Enemy(target);
        int refunded=Math.Min(n,enemyState.RefundedWearForSoul);
        enemyState.RefundedWearForSoul-=refunded;
        rules.WearConsumedThisTurnAmount+=n-refunded;
        refund??=new WearRefundBudget();refund.Record(n);
        var pendingRefunds=rules.WearRefunds.ToArray();rules.WearRefunds.Clear();
        bool playerTurn=card.Owner.Creature.CombatState!.CurrentSide==CombatSide.Player;
        if(playerTurn&&(capturedWear??before)>=30&&!state.UndyingBlockUsed&&card.Owner.Creature.IsAlive&&card.Owner.Creature.GetPower<UndyingDecayPower>() is {} undying)
        {
            state.UndyingBlockUsed=true;
            await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.DexterityPower>(ctx,card.Owner.Creature,undying.Amount,card.Owner.Creature,card);
        }
        int afterConsumption=Math.Max(0,before-n);
        if(playerTurn&&target.IsAlive&&card.Owner.Creature.GetPower<LifeDeathBoundaryPower>() is {} boundary&&FinalMechanics.ClaimCardReward(card.Owner,card,FinalMechanics.State(card.Owner).BoundaryPlays))
        {
            var finalState=FinalMechanics.State(card.Owner);
            for(int i=0;i<boundary.Amount;i++)
            {
                var hand=FinalMechanics.DiscountCandidates(card.Owner);if(hand.Length==0)break;
                CardModel? selected=i<finalState.BoundaryUpgradedStacks
                    ?(await FinalMechanics.SelectHand(ctx,card.Owner,card,1,1,c=>hand.Contains(c),FinalMechanics.Prompt)).FirstOrDefault()
                    :hand[card.Owner.RunState.Rng.CombatEnergyCosts.NextInt(hand.Length)];
                if(selected!=null&&!selected.EnergyCost.CostsX)selected.EnergyCost.AddThisTurn(-1);
            }
        }
        foreach(var pending in pendingRefunds)
        {
            int returned=refund.Claim(pending.Maximum);
            if(returned>0)await RefundWear(ctx,target,returned,pending.Source);
            if(FinalMechanics.Live&&card.Owner.Creature.IsAlive)await CardPileCmd.Draw(ctx,1,card.Owner);
        }
        return n;
    }
    public static async Task<bool> ConsumeExactWear(PlayerChoiceContext ctx,Creature target,int amount,CardModel card)
    {
        if(!target.IsAlive||!CombatRules.CanPayExactWear(Wear(target),amount)||!FinalMechanics.Live)return false;
        return await ConsumeWear(ctx,target,amount,card)==amount;
    }
    /// <summary>
    /// Applies temporary death. Returns false when the debuff never landed (an independent block other than Artifact), in which
    /// case no partial internal state is left behind so the sleep flag and the visible power cannot disagree.
    /// </summary>
    public static bool ReturnProtected(Creature target)=>target.HasPower<ReturnProtectionPower>();
    public static bool CanApplySleep(Creature? target,CardModel card)=>target!=null&&CombatRules.CanApplyTemporaryDeath(Sleeping(target),ReturnProtected(target),card is GrantDeathAgain);
    internal static int SleepDuration(Player? player)
        =>player?.Creature.CombatState is null ? 1 : 1+FinalMechanics.TerminalFormStacks(player);
    public static async Task<bool> Sleep(PlayerChoiceContext ctx,Creature target,CardModel card)
    {
        if(!target.IsAlive||target.Monster==null||!CanApplySleep(target,card))return false;
        if(!target.HasPower<TemporaryDeathPower>())
        {
            int duration=SleepDuration(card.Owner);
            bool terminal=duration>1;
            await PowerCmd.Apply<TemporaryDeathPower>(ctx,target,duration,card.Owner.Creature,card);
            // Keep native application hooks and verify arrival even if another mod rejects it.
            if(!target.HasPower<TemporaryDeathPower>())
            {
                await BalanceRevision.Returned(ctx,target,card.Owner);
        ModEntry.Log.Info($"TEMP_DEATH blocked on {target.Name}");
                return false;
            }
            if(terminal)await PowerCmd.Apply<TerminalSleepPower>(ctx,target,1,card.Owner.Creature,card);
            else await PowerCmd.Remove<TerminalSleepPower>(target);
        }
        // A successful new sleep replaces the previous return cycle. Keep its protection
        // when application is rejected, but never carry it through another sleep.
        if(card is GrantDeathAgain&&target.HasPower<ReturnProtectionPower>())
            await PowerCmd.Remove<ReturnProtectionPower>(target);
        foreach(var player in target.CombatState!.Players)FinalMechanics.State(player).HadTemporaryDeath=true;
        var s=Enemy(target);s.Ever=true;s.Sleeping=true;s.SkipAction=true;s.PreserveMove=true;
        s.Caster=card.Owner;s.WakeTurn=Player(card.Owner).Turn+target.GetPower<TemporaryDeathPower>()!.Amount;
        RonovaPresentation.Mark("sleep",target,1);
        RonovaPresentation.Emit("sleep",card.Owner.Creature,target);
        await BalanceRevision.Returned(ctx,target,card.Owner);
        ModEntry.Log.Info($"TEMP_DEATH {target.Name}, source={card.Id}, turns={target.GetPower<TemporaryDeathPower>()?.Amount}, preserved move={target.Monster.NextMove.Id}");
        return true;
    }
    // Follow the caster while they can take turns. If they die, use the first
    // living active player in stable combat order so exactly one turn advances it.
    internal static Player? SleepTurnOwner(MegaCrit.Sts2.Core.Combat.ICombatState combat,Player? caster)
        =>caster is { IsActiveForHooks:true } && caster.Creature.IsAlive
            ?caster:combat.Players.FirstOrDefault(p=>p.IsActiveForHooks&&p.Creature.IsAlive);
    public static async Task AdvanceSleep(PlayerChoiceContext ctx,Creature target,Player player)
    {
        if(!target.IsAlive||target.GetPower<TemporaryDeathPower>() is not {} sleep)return;
        var state=Enemy(target);
        var caster=sleep.Applier?.Player??state.Caster??target.CombatState?.Players.FirstOrDefault(p=>p.Character is RonovaCharacter);
        if(target.CombatState is not {} combat||SleepTurnOwner(combat,caster)!=player)return;
        state.Caster=caster??player;state.Sleeping=true;state.Ever=true;state.SkipAction=true;state.PreserveMove=true;
        state.WakeTurn=Player(player).Turn+Math.Max(0,sleep.Amount-1);
        ModEntry.Log.Info($"TEMP_DEATH tick {target.Name}, remaining before tick={sleep.Amount}");
        if(sleep.Amount>1)await PowerCmd.ModifyAmount(ctx,sleep,-1,player.Creature,null);
        else await Wake(ctx,target,false);
    }
    public static async Task Wake(PlayerChoiceContext ctx,Creature target,bool early)
    {
        if(!Sleeping(target)||!target.IsAlive)return;
        var s=Enemy(target);
        if(s.Waking)return;
        s.Waking=true;
        try
        {
            s.Sleeping=false;
            var terminalEdict=s.TerminalEdict;s.TerminalEdict=null;
            var caster=s.Caster??target.CombatState?.Players.FirstOrDefault(p=>p.Character is RonovaCharacter);
            if(caster!=null)
            {
                s.Caster=caster;s.ReturnedTurn=Player(caster).Turn;
                // Protection is a flag, not a counter. Also repair existing stacked saves.
                if(target.GetPower<ReturnProtectionPower>() is {} protection)
                {
                    if(protection.Amount!=1)
                        await PowerCmd.ModifyAmount(ctx,protection,1-protection.Amount,caster.Creature,null);
                }
                else await PowerCmd.Apply<ReturnProtectionPower>(ctx,target,1,caster.Creature,null);
            }
            // Early awakening retains SkipAction until the next enemy action opportunity.
            s.SkipAction=early;
            await PowerCmd.Remove<TemporaryDeathPower>(target);
            await PowerCmd.Remove<TerminalSleepPower>(target);
            RonovaPresentation.Mark("sleep",target,0);
            RonovaPresentation.Emit("wake",target);
            ModEntry.Log.Info("EnemyReturnFromTemporaryDeath");
            if(s.WakeWear>0&&target.IsAlive&&s.WakeWearSource is {} wearSource)
            {
                int wear=s.WakeWear;s.WakeWear=0;s.WakeWearSource=null;
                await ApplyWear(ctx,target,wear,wearSource);
            }
            if(terminalEdict is {} reward)await TerminalDeathEdict.SettleReturn(ctx,target,reward);
            foreach(var player in target.CombatState!.Players)FinalMechanics.State(player).HadEnemyReturnThisTurn=true;
            if(caster!=null)await BalanceRevision.Returned(ctx,target,caster);
        }
        finally{s.Waking=false;}
    }
    public static async Task SleepRemoved(Creature target)
    {
        var s=Enemy(target);
        // Wake owns normal return rewards and the early-return action skip.
        // Death/phase cleanup is not a return and must not retain either.
        if(s.Waking||Sleeping(target))return;
        s.Sleeping=false;s.SkipAction=false;s.PreserveMove=false;
        s.WakeTurn=0;s.ReturnedTurn=-1;s.Caster=null;
        s.WakeWear=0;s.WakeWearSource=null;s.TerminalEdict=null;
        await PowerCmd.Remove<TerminalSleepPower>(target);
        RonovaPresentation.Mark("sleep",target,0);
    }
    public static bool Returned(Creature target,Player p)=>target.HasPower<ReturnProtectionPower>()||(Enemy(target).ReturnedTurn==Player(p).Turn && Enemy(target).Caster==p);
    public static bool IsOverflow(Creature? target,Creature? dealer,CardModel? source)
        =>source==null&&dealer?.Player is {} player&&Player(player).OverflowTarget==target&&target!=null;
    public static bool IsWearIndependent(Creature? target,Creature? dealer,CardModel? source)
        =>source!=null&&dealer?.Player is {} player&&Player(player).WearIndependentCard==source&&Player(player).WearIndependentTarget==target;
    public static async Task AddContracts(PlayerChoiceContext ctx,CardModel card,int count)
    {
        if(!CombatManager.Instance.IsInProgress||CombatManager.Instance.IsEnding)return;
        await FinalMechanics.CreateContracts(ctx,card.Owner,count);
    }
    /// <summary>Fixed HP settlement deliberately bypasses attack and damage hooks: only HP change and real death run.</summary>
    public static Task FixedLoss(PlayerChoiceContext ctx,Player p,int amount,bool blockable)
        =>FixedLossCore(ctx,p,amount,blockable,false);
    public static Task FixedLossWithVfx(PlayerChoiceContext ctx,Player p,int amount,bool blockable)
        =>FixedLossCore(ctx,p,amount,blockable,true);
    private static async Task FixedLossCore(PlayerChoiceContext ctx,Player p,int amount,bool blockable,bool showNativeDamageVfx)
    {
        if(amount<=0||!p.Creature.IsAlive||!CombatManager.Instance.IsInProgress||CombatManager.Instance.IsEnding)return;
        // Intangible caps blockable damage before Block and direct HP loss at payment time.
        // Deferred debt already includes the original hit's modifiers.
        int incoming=CombatRules.CapFixedLoss(amount,p.Creature.GetPower<IntangiblePower>() is { Amount: > 0 });
        int loss=incoming;
        if(blockable)loss-=(int)p.Creature.DamageBlockInternal(incoming,ValueProp.Unpowered);
        if(blockable)loss=(int)FinalMechanics.ProtectDamage(p,loss);
        const ValueProp props=ValueProp.Unblockable|ValueProp.Unpowered;
#if STS2_API1140
        var hpLoss=p.Creature.LoseHpInternal(loss);
        var result=new DamageResult(p.Creature,props)
        {
            UnblockedDamage=hpLoss.hpLost,
            WasTargetKilled=hpLoss.killed,
            OverkillDamage=hpLoss.overkillAmount,
            IntendedHpLoss=loss,
            OriginalTarget=p.Creature
        };
#else
        var result=p.Creature.LoseHpInternal(loss,props);
#endif
        if(incoming>loss)RonovaPresentation.Emit("block",p.Creature);
        if(result.UnblockedDamage>0)
        {
            if(showNativeDamageVfx)
            {
                var number=NDamageNumVfx.Create(p.Creature,result);
                if(number!=null)p.Creature.GetVfxContainer()?.AddChildSafely(number);
                var spark=NHitSparkVfx.Create(p.Creature);
                if(spark!=null)p.Creature.GetVfxContainer()?.AddChildSafely(spark);
            }
            RonovaPresentation.Emit("hit",p.Creature);
            RonovaVisualBridge.Play(p.Creature.GetCreatureNode()?.Visuals,"Hit");
        }
        if(result.UnblockedDamage>0)await Hook.AfterCurrentHpChanged(p.RunState,p.Creature.CombatState,p.Creature,-result.UnblockedDamage);
        if(p.Creature.IsDead)await CreatureCmd.Kill(p.Creature);
        await FinalMechanics.FinishProtection(ctx,p);
        ModEntry.Log.Info($"FIXED_LOSS amount={amount}, HP={result.UnblockedDamage}, blockable={blockable}");
    }
}

public abstract class RonovaPower(string title,string text) : CustomPowerModel
{
    // Names and descriptions resolve through localization JSON; retain source strings for fallback diagnostics.
    protected string SourceTitle=>title;
    protected string SourceText=>text;
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat(CardReferences.FromText(text));
    public override PowerType Type=>PowerType.Buff;
    public override PowerStackType StackType=>PowerStackType.Counter;
    // Curated, credited artwork: art_pipeline/scripts/curate_power_icons.py.
    // The resource audit covers every concrete power at 64/256; fallback is defensive only.
    private string IconSmall()=>$"res://Ronova/images/powers/{GetType().Name}.png";
    private string IconBig()=>$"res://Ronova/images/powers/big/{GetType().Name}.png";
    public override string CustomPackedIconPath=>Godot.ResourceLoader.Exists(IconSmall())?IconSmall():"res://Ronova/art/seal.svg";
    public override string CustomBigIconPath=>Godot.ResourceLoader.Exists(IconBig())?IconBig():CustomPackedIconPath;
}
public sealed class UndyingCursePower() : RonovaPower("不死诅咒","本场战斗，磨损效果上限提高至75%。") { }
public sealed class WearPower() : RonovaPower("磨损","目标当前有{Amount}层：造成伤害降低{EffectsAmount}%，受到的伤害提高{EffectsAmount}%。\n基础效果上限为50%，超出的层数仍保留。磨损不会自然消退。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new WearEffectsVar()];
    public override LocString Description
    {
        get
        {
            var description=base.Description;
            description.Add("EffectsAmount",CombatRules.EffectiveWear(Amount,IsMutable&&DeathMechanics.ExtendedWearEffect(Owner)));
            return description;
        }
    }
    public override async Task AfterRemoved(Creature oldOwner)
    {
        if(oldOwner.CombatState is {} combat)
            foreach(var player in combat.Players)await FinalMechanics.WearChanged(new ThrowingPlayerChoiceContext(),player,oldOwner);
    }
    public override PowerType Type=>PowerType.Debuff;
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
        )
        =>DeathMechanics.IsOverflow(target,dealer,cardSource)?1m:
            (dealer==Owner&&!GoldenglowCompatibility.IsBuoySelfDamage(target,dealer,props,cardSource)?CombatRules.Outgoing(Amount,DeathMechanics.ExtendedWearEffect(Owner)):1m)*
            (target==Owner&&!DeathMechanics.IsWearIndependent(target,dealer,cardSource)?CombatRules.Incoming(Amount,DeathMechanics.ExtendedWearEffect(Owner)):1m);
}
// Smart and dumb native tooltips use separate formatting paths. Evaluate on
// demand from the synchronized power, including a newly applied Undying Curse.
#if STS2_API1130
public sealed class WearEffectsVar() : LivePowerDisplayVar("EffectsAmount")
{
    protected override decimal CurrentValue
        =>_owner is WearPower power?CombatRules.EffectiveWear(power.IsMutable?power.Amount:0,power.IsMutable&&DeathMechanics.ExtendedWearEffect(power.Owner)):0;
}
#else
public sealed class WearEffectsVar() : DynamicVar("EffectsAmount",0)
{
    protected override decimal GetBaseValueForIConvertible()
        =>_owner is WearPower power?CombatRules.EffectiveWear(power.Amount,power.IsMutable&&DeathMechanics.ExtendedWearEffect(power.Owner)):0;
    public override string ToString()=>GetBaseValueForIConvertible().ToString(System.Globalization.CultureInfo.InvariantCulture);
}
#endif
public sealed class TemporaryDeathPower() : RonovaPower("暂死","剩余{Amount}回合。无视人工制品。无法行动、不受伤害，自身触发效果暂停。格挡、意图和状态持续时间冻结。")
{
    public override PowerType Type=>PowerType.Debuff;
    public override Task AfterRemoved(Creature oldOwner)=>DeathMechanics.SleepRemoved(oldOwner);
    // Use the native turn-start hook; removing this power restores normal clearing.
    // DamageBlockInternal already preserves sleeping targets' Block against damage.
    public override bool ShouldClearBlock(Creature creature)=>creature!=Owner;
    public override decimal ModifyDamageCap(Creature? target,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
        )=>target==Owner&&DeathMechanics.SleepDamageBlocked(Owner)?0:decimal.MaxValue;
}
// Native marker snapshots this sleep's damage rule for all players. It is a
// hidden buff so it neither consumes a second Artifact nor adds a second timer.
public sealed class TerminalSleepPower() : RonovaPower("终寂暂死","此次暂死期间可以受到伤害。")
{
    public override PowerStackType StackType=>PowerStackType.Single;
    protected override bool IsVisibleInternal=>false;
    public override string CustomPackedIconPath=>"res://Ronova/images/powers/TemporaryDeathPower.png";
    public override string CustomBigIconPath=>"res://Ronova/images/powers/big/TemporaryDeathPower.png";
}
public sealed class ReturnProtectionPower() : RonovaPower("归来保护","本回合不能再次暂死。")
{
    public override PowerStackType StackType=>PowerStackType.Single;
    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx,CombatSide side,IEnumerable<Creature> participants)
    {
        if(side==CombatSide.Player&&Owner.CombatState?.Players.Any(p=>participants.Contains(p.Creature))==true)
            await PowerCmd.Remove<ReturnProtectionPower>(Owner);
    }
}
public sealed class ErosionEchoPower() : RonovaPower("渡亡之律","每当你使敌人暂死或其归来时，获得{Amount}点力量和敏捷。")
{
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
}
public sealed class DeathSetupPower() : RonovaPower("死境布置","每次出牌用牌成功施加磨损：抽牌。")
{
    public override LocString Description=>CurrentPowerDescriptions.Setup(this);
    protected override string SmartDescriptionLocKey=>CurrentPowerDescriptions.SmartKey(this);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CurrentStatusVar("Cards"),new CurrentStatusVar("Block")];
}
public sealed class RepaymentLawPower() : RonovaPower("偿付之律","每回合首次打出[gold]死契[/gold]时，获得{Amount}点能量和4点格挡。")
{
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
}


