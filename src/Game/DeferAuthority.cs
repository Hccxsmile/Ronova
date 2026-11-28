using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using Ronova.Cards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.HoverTips;
namespace Ronova.Game;

[Pool(typeof(RonovaRelicPool))]
public sealed class DeferAuthority : CustomRelicModel
{
    private bool given;
    private readonly Dictionary<(Creature,CardModel),Stack<int>> corruptionWear=[];
    private readonly Dictionary<(Creature,CardModel),Stack<int>> growthWear=[];
    public override RelicRarity Rarity=>RelicRarity.Starter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>[HoverTipFactory.FromCard<DelayEdict>()];
    public override string PackedIconPath=>"res://Ronova/images/relics/DeferAuthority.png";
    protected override string PackedIconOutlinePath=>"res://Ronova/images/relics/DeferAuthority_outline.png";
    protected override string BigIconPath=>"res://Ronova/images/relics/big/DeferAuthority.png";
    public override Task BeforeCombatStart(){DeathMechanics.Reset(Owner);given=false;corruptionWear.Clear();growthWear.Clear();return Task.CompletedTask;}
    public override Task AfterCombatEnd(CombatRoom room){DeathMechanics.Reset(Owner);corruptionWear.Clear();growthWear.Clear();RonovaPresentation.Clear();return Task.CompletedTask;}
    public override async Task BeforeHandDraw(Player player,PlayerChoiceContext ctx,MegaCrit.Sts2.Core.Combat.ICombatState combatState)
    {
        if(player!=Owner)return;
        // Protection ends at turn start, before draw-triggered damage can occur.
        FinalMechanics.State(Owner).Protected=false;
        await PowerCmd.Remove<RefuseDeathPower>(Owner.Creature);
        // BeforeHandDraw runs after the engine resets energy. Early turn hooks
        // run before that reset and silently lose energy returned by our powers.
        var s=DeathMechanics.Player(Owner);s.Turn++;s.WearDrawUsed=false;
        s.UndyingBlockUsed=false;s.CorruptionUsed=false;s.GrowthUsed=false;s.OverflowDrawUsed=false;s.BoundaryUsed=false;
        await FinalMechanics.BeginTurn(ctx,Owner);
        await FinalMechanics.StartTurnBenefits(ctx,Owner);
        foreach(var e in Owner.Creature.CombatState!.Enemies.ToArray())
        {
            var es=DeathMechanics.Enemy(e);
            // Rebuild process-local callback state from the native synchronized Power after load/resync.
            if(e.GetPower<ReturnProtectionPower>() is {} protection)
            {es.Ever=true;es.Caster??=protection.Applier?.Player??Owner;if(es.Caster==Owner)es.ReturnedTurn=s.Turn;}
            await DeathMechanics.AdvanceSleep(ctx,e,Owner);
        }
    }
    public override Task AfterCardGeneratedForCombat(CardModel card,Player? creator)=>FinalMechanics.ContractGenerated(Owner,card,creator);
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext ctx,Player player)
    {
        if(player!=Owner)return;
        if(!given){given=true;if(Owner.Relics.Any(r=>r is DeferAuthority or DeferAuthorityEdict&&!r.IsMelted))await CardPileCmd.AddGeneratedCardToCombat(Owner.Creature.CombatState!.CreateCard<DelayEdict>(Owner),PileType.Hand,Owner);}
        var s=DeathMechanics.Player(Owner);int n=s.QueuedDraw;s.QueuedDraw=0;
        if(n>0)await CardPileCmd.Draw(ctx,n,Owner);
        foreach(var pending in s.WearReturns.Where(x=>x.Due<=s.Turn).ToArray())
        {s.WearReturns.Remove(pending);await DeathMechanics.RefundWear(ctx,pending.Target,pending.Amount,pending.Source);}
        Refresh();
    }
    public override async Task BeforeSideTurnEnd(PlayerChoiceContext ctx,CombatSide side,IEnumerable<Creature> participants)
    {
        if(side!=CombatSide.Player||!participants.Contains(Owner.Creature))return;
        var s=DeathMechanics.Player(Owner);
        await FinalMechanics.ResolveDebt(ctx,Owner);
        await FinalMechanics.EndTurn(ctx,Owner);
        Refresh();
    }
    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx,CombatSide side,IEnumerable<Creature> participants)
    {
        if(side!=CombatSide.Enemy)return;
        foreach(var enemy in Owner.Creature.CombatState!.Enemies.ToArray())
        {
            if(DeathMechanics.Sleeping(enemy))continue;
            await PowerCmd.Remove<RemainingBodyPower>(enemy);
            await PowerCmd.Remove<DeathHasNotComePower>(enemy);
        }
    }
    public override async Task BeforeCardPlayed(CardPlay play)
    {
        if(play.Card.Owner==Owner&&play.Card.Type==CardType.Attack)
        {
            var attackState=FinalMechanics.State(Owner);
            if(attackState.NextAttack.Begin(play))await PowerCmd.Remove<NextAttackDoublePower>(Owner.Creature);
            var firstTargets=new HashSet<Creature>();attackState.FirstAttackTargets[play]=firstTargets;
            var targets=play.Target is {} target ? new[]{target} :
                play.Card.TargetType==TargetType.AllEnemies ? Owner.Creature.CombatState!.Enemies.ToArray() : Array.Empty<Creature>();
            foreach(var enemy in targets)if(attackState.TurnEvents.RecordAttack(enemy))firstTargets.Add(enemy);
        }
        if(play.Card.Owner==Owner){FinalMechanics.State(Owner).ActiveCardPlays.Add(play);RonovaPresentation.Card(play);}

    }
    public override async Task BeforeFlush(PlayerChoiceContext ctx,Player player)
    {
        if(player!=Owner)return;
        // Settle in actual hand order. Cards drawn by settlement effects are also settled before the hand flush.
        var settled=new HashSet<CardModel>();
        while(FinalMechanics.Live&&Owner.Creature.IsAlive&&FinalMechanics.Hand(Owner).OfType<DeathContract>().FirstOrDefault(c=>!settled.Contains(c)) is {} contract)
        {settled.Add(contract);await FinalMechanics.Breach(ctx,contract);}
    }
    public override async Task AfterPowerAmountChanged(PlayerChoiceContext ctx,PowerModel power,decimal amount,Creature? applier,CardModel? cardSource)
    {
        if(power is WearPower)
        {RonovaPresentation.Mark("wear",power.Owner,DeathMechanics.Wear(power.Owner));await FinalMechanics.WearChanged(ctx,Owner,power.Owner);}
        Refresh();
    }
    public override Task AfterBlockGained(Creature creature,decimal amount,ValueProp props,CardModel? cardSource)
    {
        if(creature==Owner.Creature&&amount>0)RonovaPresentation.Emit("shield",creature);
        return Task.CompletedTask;
    }
    public override Task BeforeAttack(MegaCrit.Sts2.Core.Commands.Builders.AttackCommand command)
    {
        var s=DeathMechanics.Player(Owner);
        if(command.Attacker is {} enemy&&s.DeferredEnemies.Remove(enemy))s.ActiveDeferredEnemies.Add(enemy);
        return Task.CompletedTask;
    }
    public override Task AfterCardPlayed(PlayerChoiceContext ctx,CardPlay play)
    {
        FinalMechanics.State(Owner).ActiveCardPlays.Remove(play);
        FinalMechanics.State(Owner).SetupPlays.Remove(play);
        FinalMechanics.State(Owner).BoundaryPlays.Remove(play);
        FinalMechanics.State(Owner).GiftPlays.Remove(play);
        FinalMechanics.State(Owner).FirstAttackTargets.Remove(play);
        FinalMechanics.State(Owner).NextAttack.End(play);
        Refresh();
        return Task.CompletedTask;
    }
    public override Task BeforeDamageReceived(PlayerChoiceContext ctx,Creature target,decimal amount,ValueProp props,Creature? dealer,CardModel? source)
    {
        if(target.IsMonster&&target.IsAlive)
        {var enemy=DeathMechanics.Enemy(target);enemy.WearDeathTransferred=false;enemy.DeathDealer=null;}
        if(dealer==Owner.Creature&&target.IsMonster&&source?.Type==CardType.Attack&&props.IsPoweredAttack()&&Owner.Creature.HasPower<ImmortalCorruptionPower>())
        {
            var key=(target,source);
            if(!corruptionWear.TryGetValue(key,out var pending))corruptionWear[key]=pending=new();
            pending.Push(DeathMechanics.Wear(target));
        }
        if(dealer==Owner.Creature&&target.IsMonster&&source?.Type==CardType.Attack&&props.IsPoweredAttack()&&Owner.Creature.HasPower<CorruptionGrowthPower>())
        {
            var key=(target,source);
            if(!growthWear.TryGetValue(key,out var pending))growthWear[key]=pending=new();
            pending.Push(DeathMechanics.Wear(target));
        }
        return Task.CompletedTask;
    }
    // Native Damage always calls AfterDamageGiven, including lethal hits. Its
    // AfterDamageReceived path skips killed targets, so growth must settle here.
    public override async Task AfterDamageGiven(PlayerChoiceContext ctx,Creature? dealer,DamageResult result,ValueProp props,Creature target,CardModel? source)
    {
        if(target.IsMonster&&result.WasTargetKilled&&target.IsDead)
            DeathMechanics.Enemy(target).DeathDealer=dealer;
        if(dealer!=Owner.Creature||source?.Type!=CardType.Attack||!props.IsPoweredAttack())return;
        if(growthWear.TryGetValue((target,source),out var pending))
        {
            int wear=pending.Pop();if(pending.Count==0)growthWear.Remove((target,source));
            var state=DeathMechanics.Player(Owner);
            if(Owner.Creature.IsAlive&&Owner.Creature.CombatState?.CurrentSide==CombatSide.Player&&
                Owner.Creature.GetPower<CorruptionGrowthPower>() is {} growth&&
                CombatRules.TryClaimCorruption(wear,true,result.UnblockedDamage,ref state.GrowthUsed))
                await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(ctx,Owner.Creature,growth.Amount,Owner.Creature,source);
        }
        // Legacy chase still resolves from AfterDamageReceived on surviving hits.
        // Native skips that callback on a fatal hit; discard only its matching snapshot.
        if(result.WasTargetKilled&&target.IsDead&&corruptionWear.TryGetValue((target,source),out var legacy))
        {legacy.Pop();if(legacy.Count==0)corruptionWear.Remove((target,source));}
    }
    public override async Task AfterDamageReceived(PlayerChoiceContext ctx,Creature target,DamageResult result,ValueProp props,Creature? dealer,CardModel? source)
    {
        int wear=DeathMechanics.Wear(target);
        if(dealer==Owner.Creature&&source?.Type==CardType.Attack&&props.IsPoweredAttack()&&corruptionWear.TryGetValue((target,source),out var pending))
        {wear=pending.Pop();if(pending.Count==0)corruptionWear.Remove((target,source));}
        RonovaPresentation.Damage(target,result,dealer,source,Owner);
        if(source?.Owner==Owner&&source.Type==CardType.Attack&&target.IsMonster)
            FinalMechanics.State(Owner).TurnEvents.RecordAttack(target);
        if(dealer==Owner.Creature&&target.IsMonster&&source?.Type==CardType.Attack&&Owner.Creature.GetPower<ImmortalCorruptionPower>() is {} corruption)
        {
            var state=DeathMechanics.Player(Owner);
            if(CombatRules.TryClaimCorruption(wear,props.IsPoweredAttack(),result.UnblockedDamage,ref state.CorruptionUsed)&&target.IsAlive)
                await GameApi.Damage(ctx,target,corruption.Amount,ValueProp.Unpowered,Owner.Creature,null,null);
        }
        if(target==Owner.Creature)await FinalMechanics.FinishProtection(ctx,Owner);Refresh();
    }
    public override async Task AfterCardExhausted(PlayerChoiceContext ctx,CardModel card,bool causedByEthereal)=>await FinalMechanics.CardConsumed(ctx,Owner,card);
    public override Task AfterCardDiscarded(PlayerChoiceContext ctx,CardModel card)
    {if(card.Owner==Owner&&card is DeathContract)ModEntry.Log.Info("DeathContractDiscarded");return Task.CompletedTask;}
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
        )
    {
        if(dealer!=Owner.Creature||!props.IsPoweredAttack()||cardSource?.Type!=CardType.Attack)return 1m;
        var ledger=FinalMechanics.State(Owner).NextAttack;
#if STS2_API1071
        return (ledger.ActiveForSource(play=>play.Card==cardSource)?1m+FinalMechanics.State(Owner).NextAttackBonus/100m:1m);
#else
        return (cardPlay!=null&&ledger.Active(cardPlay)?1m+FinalMechanics.State(Owner).NextAttackBonus/100m:1m);
#endif
    }
    // Native Damage checks block with an int conversion after multipliers, before
    // HP loss applies its own clamp. This native cap affects only wear-derived
    // Ronova damage; normal Strength/Vulnerable and stricter caps still work.
    public override decimal ModifyDamageCap(Creature? target,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
        )=>dealer==Owner.Creature&&(cardSource is ErodingPierce or FinalRepayment||DeathMechanics.IsOverflow(target,dealer,cardSource))
            ?CombatRules.MaximumStoredWear:decimal.MaxValue;
    private void Refresh()
    {
        RonovaPresentation.Sustain(Owner.Creature);
        // Remove the prototype overlay; powers and their stack counters remain the UI.
        var label=NCombatRoom.Instance?.GetNodeOrNull<Label>("RonovaMechanics");
        if(label is not null){label.Hide();label.QueueFree();}
    }
}
