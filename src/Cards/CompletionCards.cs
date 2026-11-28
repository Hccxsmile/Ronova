using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Localization;
namespace Ronova.Cards;
public abstract class CompletionCard(int cost,CardType type,CardRarity rarity,TargetType target,string title,string text,bool autoAdd=true)
    : FinalCard(cost,type,rarity,target,title,text,autoAdd)
{
    protected async Task AllHit(PlayerChoiceContext ctx,CardPlay play,decimal damage)
        =>await DamageCmd.Attack(damage).FromRonovaCard(this,play).TargetingAllOpponents(Owner.Creature.CombatState!).Execute(ctx);
}
[Pool(typeof(RonovaCardPool))]
public sealed class ReturnShockwave() : CompletionCard(1,CardType.Attack,CardRarity.Common,TargetType.AllEnemies,"归魂震荡","对所有敌人造成{Damage:diff()}点伤害。\n若有敌人达8层[gold]磨损[/gold]：[gold]磨损[/gold]最高者消耗8层[gold]磨损[/gold]，再对全体造成{Extra:diff()}点伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(6,ValueProp.Move),new DynamicVar("Extra",5)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await AllHit(ctx,play,V("Damage"));var enemy=Living.OrderByDescending(DeathMechanics.Wear).FirstOrDefault();if(enemy!=null&&await DeathMechanics.ConsumeExactWear(ctx,enemy,8,this)&&FinalMechanics.Live)await AllHit(ctx,play,V("Extra"));}
    protected override void OnUpgrade(){Up("Damage",3);Up("Extra",2);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class UnderworldSweep() : CompletionCard(1,CardType.Attack,CardRarity.Common,TargetType.AllEnemies,"冥府横扫","对所有敌人造成{Damage:diff()}点伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(8,ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>AllHit(ctx,play,V("Damage"));
    protected override void OnUpgrade()=>Up("Damage",4);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BorrowedSweep() : CompletionCard(2,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"朽世裁决","造成{Damage:diff()}点伤害2次。\n目标每有25层[gold]磨损[/gold]：追加1次攻击。{HasExtraHits:cond:\n当前追加：[green]{ExtraHits}[/green]次攻击。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(9,ValueProp.Move),new AdditionalAttackPreviewVar()];
    protected override void AddExtraArgsToDescription(LocString description){base.AddExtraArgsToDescription(description);description.Add("HasExtraHits",((AdditionalAttackPreviewVar)DynamicVars["RepeatPreview"]).Count(this)>0);description.Add("ExtraHits",((AdditionalAttackPreviewVar)DynamicVars["RepeatPreview"]).Count(this));}
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){int wear=DeathMechanics.Wear(play.Target!);int hits=2+wear/25;await DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).WithHitCount(hits).Execute(ctx);}
    protected override void OnUpgrade()=>Up("Damage",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class DeclineEdict() : CompletionCard(1,CardType.Skill,CardRarity.Common,TargetType.AllEnemies,"衰亡敕令","获得{Block:diff()}点格挡。\n给予所有敌人{Weak:diff()}层虚弱。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(4,ValueProp.Move),new DynamicVar("Weak",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Block(play);await PowerCmd.Apply<WeakPower>(ctx,Living,V("Weak"),Owner.Creature,this);}
    protected override void OnUpgrade(){Up("Weak",1);Up("Block",2);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class RuinDeclaration() : CompletionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"亡契敕令","使目标[red]暂死[/red]{SleepTurns}回合。\n将1张死契加入弃牌堆。"),ISleepApplying
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await DeathMechanics.Sleep(ctx,play.Target!,this);await FinalMechanics.CreateContracts(ctx,Owner,1);}
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}

[Pool(typeof(RonovaCardPool))]
public sealed class CreditDecree() : CompletionCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"赊取法令","选择至多{Count:diff()}张手牌，保留至下回合。\n下回合费用降低1。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Count",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){foreach(var c in await FinalMechanics.SelectHand(ctx,Owner,this,0,(int)V("Count"),prompt:SelectionScreenPrompt)){GameApi.Retain(c);State.PendingFreeCards.Add(c);}}
    protected override void OnUpgrade()=>Up("Count",1);
}

[Pool(typeof(RonovaCardPool))]
public sealed class FinalTransfer() : CompletionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"终末转移","消耗1张手牌，获得等于其费用的能量。")
{
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){foreach(var c in await FinalMechanics.SelectHandForExhaust(ctx,Owner,this,1,1)){int energy=c.EnergyCost.CostsX?0:Math.Max(0,c.EnergyCost.GetAmountToSpend());if(await FinalMechanics.ExhaustFromHand(ctx,c))await PlayerCmd.GainEnergy(energy,Owner);}}
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class ContractReturn() : CompletionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"亡契回流","消耗至多2张手牌。\n抽{Bonus:diff()}张牌，每消耗1张，多抽1张。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Bonus",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){int count=0;foreach(var c in await FinalMechanics.SelectHandForExhaust(ctx,Owner,this,0,2))if(await FinalMechanics.ExhaustFromHand(ctx,c))count++;await CardPileCmd.Draw(ctx,CombatRules.ContractReturnDraw(count,(int)V("Bonus")),Owner);}
    protected override void OnUpgrade()=>Up("Bonus",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class RecurrenceLaw() : CompletionCard(2,CardType.Power,CardRarity.Rare,TargetType.Self,"轮回法则","每累计消耗{Count:diff()}张牌（生契除外）：\n将1张[gold]生契[/gold]加入手牌。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Count",3)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>FinalMechanics.AddRecurrenceStack(ctx,Owner,(int)V("Count"),this);
    protected override void OnUpgrade()=>Up("Count",-1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class FinalEdict() : CompletionCard(2,CardType.Attack,CardRarity.Rare,TargetType.AllEnemies,"终末律令","对所有敌人造成{Damage:diff()}点伤害。\n消耗至多2张手牌：每张追加1次全体攻击。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(8,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await AllHit(ctx,play,V("Damage"));foreach(var c in await FinalMechanics.SelectHandForExhaust(ctx,Owner,this,0,2))if(await FinalMechanics.ExhaustFromHand(ctx,c)&&FinalMechanics.Live)await AllHit(ctx,play,V("Damage"));}
    protected override void OnUpgrade()=>Up("Damage",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class FinalFlurry() : CompletionCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"终末连斩","造成{Damage:diff()}点伤害{Hits}次。\n本回合每消耗1张牌，追加1次。{HasExtraHits:cond:\n当前追加：[green]{ExtraHits}[/green]次攻击。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(4,ValueProp.Move),new AdditionalAttackPreviewVar()];
    public int CurrentExtraHits=>!IsMutable||Owner?.Creature.CombatState==null?0:Math.Max(0,FinalMechanics.State(Owner).ConsumedThisTurn);
    public int CurrentTotalHits=>(int)Math.Min(int.MaxValue,2L+CurrentExtraHits);
    protected override void AddExtraArgsToDescription(LocString description)
    {base.AddExtraArgsToDescription(description);description.Add("Hits",CurrentTotalHits);description.Add("HasExtraHits",CurrentExtraHits>0);description.Add("ExtraHits",CurrentExtraHits);}
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).WithHitCount(CurrentTotalHits).Execute(ctx);
    }
    protected override void OnUpgrade()=>Up("Damage",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BoneErosionCombo() : CompletionCard(1,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy,"蚀骨连击","造成{Damage:diff()}点伤害4次。\n连击结束后施加{Wear:diff()}层[gold]磨损[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(2,ValueProp.Move),new DynamicVar("Wear",8)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).WithHitCount(4).Execute(ctx);
        // 一次性施加，保持"一次完整磨损事件"，避免与人工制品逐层判定冲突。
        if(play.Target!.IsAlive)await DeathMechanics.ApplyWear(ctx,play.Target,(int)V("Wear"),this);
    }
    protected override void OnUpgrade(){Up("Damage",1);Up("Wear",2);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class DeathDownpour() : CompletionCard(3,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"归来即终","造成{Damage:diff()}点伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(45,ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).Execute(ctx);
    protected override void OnUpgrade()=>Up("Damage",15);
}


