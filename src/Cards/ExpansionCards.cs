using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.HoverTips;
namespace Ronova.Cards;

public abstract class ExpansionCard(int cost,CardType type,CardRarity rarity,TargetType target,string title,string text,bool autoAdd=true)
    : V0Card(cost,type,rarity,target,title,text,autoAdd)
{
    protected IEnumerable<Creature> Living=>Owner.Creature.CombatState!.Enemies.Where(e=>e.IsAlive).ToArray();
    protected async Task SetPower<T>(PlayerChoiceContext ctx,int level) where T:PowerModel
    {
        if(typeof(T)==typeof(RefuseDeathPower))
        {
            if(Owner.Creature.GetPower<T>() is null)await PowerCmd.Apply<T>(ctx,Owner.Creature,level,Owner.Creature,this);
            return;
        }
        await PowerCmd.Apply<T>(ctx,Owner.Creature,level,Owner.Creature,this);
    }
}

// 0.6.0：移出卡池（保留类与ID）。
public sealed class CorruptingTouch() : ExpansionCard(0,CardType.Skill,CardRarity.Common,TargetType.AnyEnemy,"腐化触碰","施加{Wear:diff()}层[gold]磨损[/gold]。\n目标[gold]磨损[/gold]至少25层：改为{Enhanced:diff()}层。",autoAdd:false)
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Wear",4),new DynamicVar("Enhanced",6)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>DeathMechanics.ApplyWear(ctx,play.Target!,(int)V(DeathMechanics.Wear(play.Target!)>=25?"Enhanced":"Wear"),this);
    protected override void OnUpgrade(){Up("Wear",1);Up("Enhanced",2);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class ErodingPierce() : ExpansionCard(1,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy,"朽蚀穿刺","造成{Damage:diff()}点伤害。\n目标每有10层[gold]磨损[/gold]：伤害+{Extra:diff()}。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(7,ValueProp.Move),new DynamicVar("Extra",2)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>Hit(ctx,play,V("Damage")+CombatRules.WearTens(DeathMechanics.Wear(play.Target!))*V("Extra"));
    protected override void OnUpgrade(){Up("Damage",2);Up("Extra",1);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class RemainingBody() : ExpansionCard(1,CardType.Skill,CardRarity.Common,TargetType.AnyEnemy,"残存之躯","获得{Block:diff()}点格挡。\n目标本回合失去{Reduction:diff()}点力量。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move),new DynamicVar("Reduction",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Block(play);await PowerCmd.Apply<RemainingBodyPower>(ctx,play.Target!,V("Reduction"),Owner.Creature,this);}
    protected override void OnUpgrade(){Up("Block",3);Up("Reduction",1);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class Flaking() : ExpansionCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"剥落","移除目标全部格挡，你获得其中至多{Block:diff()}点格挡。造成{Damage:diff()}点伤害。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(8,ValueProp.Move),new BlockVar(12,ValueProp.Unpowered)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        var target=play.Target!;
        decimal before=target.Block;
        if(target.IsAlive&&before>0)await GameApi.LoseBlock(ctx,target,before,Owner.Creature);
        decimal taken=AttackRework.StolenBlock(before,target.Block,V("Block"));
        if(!FinalMechanics.Live||!Owner.Creature.IsAlive)return;
        if(taken>0)await CreatureCmd.GainBlock(Owner.Creature,taken,ValueProp.Unpowered,play);
        if(FinalMechanics.Live&&target.IsAlive)await Hit(ctx,play);
    }
    protected override void OnUpgrade(){Up("Damage",3);Up("Block",4);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class ImmortalCorruption() : ExpansionCard(1,CardType.Power,CardRarity.Uncommon,TargetType.Self,"不朽者的腐败","获得{StrengthPower:diff()}点力量。\n每回合首次对[gold]磨损[/gold]至少30层的敌人造成未格挡的攻击伤害：\n获得{Growth:diff()}点力量。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new PowerVar<StrengthPower>(1),new DynamicVar("Growth",1)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<StrengthPower>()]);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await PowerCmd.Apply<StrengthPower>(ctx,Owner.Creature,V("StrengthPower"),Owner.Creature,this);
        await SetPower<CorruptionGrowthPower>(ctx,(int)V("Growth"));
    }
    protected override void OnUpgrade()=>Up("StrengthPower",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class ReturnToDecay() : ExpansionCard(1,CardType.Skill,CardRarity.Rare,TargetType.AllEnemies,"归于腐朽","获得{Block:diff()}点格挡。\n对所有敌人施加{Wear:diff()}层[gold]磨损[/gold]。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(10,ValueProp.Move),new DynamicVar("Wear",12)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {await Block(play);foreach(var enemy in Living){if(!FinalMechanics.Live)break;await DeathMechanics.ApplyWear(ctx,enemy,(int)V("Wear"),this);}}
    protected override void OnUpgrade(){Up("Block",3);Up("Wear",4);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class DeathHasNotCome() : ExpansionCard(1,CardType.Skill,CardRarity.Rare,TargetType.AnyEnemy,"死亡并未到来","使目标失去{Reduction:diff()}点力量。\n若目标至少有{Wear:diff()}层[gold]磨损[/gold]，消耗{Wear:diff()}层，改为失去{Enhanced:diff()}点力量。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<StrengthPower>()]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Wear",10),new DynamicVar("Reduction",2),new DynamicVar("Enhanced",4)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        var target=play.Target;
        if(!FinalMechanics.Live||target is not {IsAlive:true})return;
        // Decide the optional payment at resolution, after any other player's action.
        var reduction=V("Reduction");
        if(CombatRules.CanPayExactWear(DeathMechanics.Wear(target),(int)V("Wear"))&&
            await DeathMechanics.ConsumeExactWear(ctx,target,(int)V("Wear"),this))
            reduction=V("Enhanced");
        if(FinalMechanics.Live&&target.IsAlive)
            await PowerCmd.Apply<StrengthPower>(ctx,target,-reduction,Owner.Creature,this);
    }
    protected override void OnUpgrade(){Up("Reduction",1);Up("Enhanced",2);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class SpreadingDecay() : ExpansionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"腐朽蔓延","目标获得{Wear:diff()}层[gold]磨损[/gold]，其他所有敌人获得{Other:diff()}层[gold]磨损[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Wear",14),new DynamicVar("Other",8)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {var others=Living.Where(e=>e!=play.Target).ToArray();await DeathMechanics.ApplyWear(ctx,play.Target!,(int)V("Wear"),this);foreach(var e in others)await DeathMechanics.ApplyWear(ctx,e,(int)V("Other"),this);}
    protected override void OnUpgrade(){Up("Wear",6);Up("Other",4);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class DecayedPursuit() : ExpansionCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"赊取余命","获得{Energy:diff()}点能量。\n将2张死契加入弃牌堆。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Energy",3)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await PlayerCmd.GainEnergy(V("Energy"),Owner);await FinalMechanics.CreateContracts(ctx,Owner,2);}
    protected override void OnUpgrade()=>Up("Energy",1);
}

[Pool(typeof(RonovaCardPool))]
public sealed class PayWithDecay() : ExpansionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"以朽偿价","获得{Block:diff()}点格挡。\n消耗目标至多10层[gold]磨损[/gold]：每1层额外获得1点格挡。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        int n=await DeathMechanics.ConsumeWear(ctx,play.Target!,10,this);
        await Block(play,V("Block")+n);
    }
    protected override void OnUpgrade()=>Up("Block",3);
}
[Pool(typeof(RonovaCardPool))]
public sealed class UndyingDecay() : ExpansionCard(1,CardType.Power,CardRarity.Uncommon,TargetType.Self,"残朽不灭","获得{DexterityPower:diff()}点敏捷。\n每回合首次用牌消耗原本30层以上[gold]磨损[/gold]的敌人的[gold]磨损[/gold]：本场战斗获得1点敏捷。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new PowerVar<DexterityPower>(1)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<DexterityPower>()]);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await PowerCmd.Apply<DexterityPower>(ctx,Owner.Creature,V("DexterityPower"),Owner.Creature,this);
        await SetPower<UndyingDecayPower>(ctx,1);
    }
    protected override void OnUpgrade(){Up("DexterityPower",1);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class DecayOverflow() : ExpansionCard(1,CardType.Power,CardRarity.Rare,TargetType.Self,"腐朽溢出","施加[gold]磨损[/gold]时，超过50层的新增部分：\n每层造成{Amount:diff()}点非攻击伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Amount",1)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>SetPower<DecayOverflowPower>(ctx,(int)V("Amount"));
    protected override void OnUpgrade()=>Up("Amount",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class AllThingsDecay() : ExpansionCard(2,CardType.Power,CardRarity.Rare,TargetType.Self,"还魂诗","回合开始：从弃牌堆取回1张牌。{IfUpgraded:show:\n本回合费用降低1。|}")
{
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>FinalMechanics.AddRequiemStack(ctx,Owner,IsUpgraded,this);
}

[Pool(typeof(RonovaCardPool))]
public sealed class DeathRealmBrand() : ExpansionCard(0,CardType.Skill,CardRarity.Common,TargetType.AnyEnemy,"死境烙印","给予目标{Weak:diff()}层虚弱和{Vulnerable:diff()}层易伤。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Weak",1),new DynamicVar("Vulnerable",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await PowerCmd.Apply<WeakPower>(ctx,play.Target!,V("Weak"),Owner.Creature,this);await PowerCmd.Apply<VulnerablePower>(ctx,play.Target!,V("Vulnerable"),Owner.Creature,this);}
    protected override void OnUpgrade(){Up("Weak",1);Up("Vulnerable",1);}
}
// 0.6.0：移出卡池（保留类与ID）。
public sealed class AwaitReturn() : ExpansionCard(1,CardType.Skill,CardRarity.Common,TargetType.Self,"留待归来","选择至多{Count:diff()}张手牌，使其本回合保留。\n抽1张牌。",autoAdd:false)
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Count",2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        if(PileType.Hand.GetPile(Owner).Cards.Count>0)
            foreach(var c in await CardSelectCmd.FromHand(ctx,Owner,new CardSelectorPrefs(SelectionScreenPrompt,0,(int)V("Count")),null,this))GameApi.Retain(c);
        await CardPileCmd.Draw(ctx,1,Owner);
    }
    protected override void OnUpgrade()=>Up("Count",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class CallBack() : ExpansionCard(1,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy,"唤归","造成{Damage:diff()}点伤害，给予目标{Weak:diff()}层虚弱。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(10,ValueProp.Move),new DynamicVar("Weak",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Hit(ctx,play);
        if(play.Target!.IsAlive)await PowerCmd.Apply<WeakPower>(ctx,play.Target,(int)V("Weak"),Owner.Creature,this);
    }
    protected override void OnUpgrade()=>Up("Damage",3);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BeyondPlanning() : ExpansionCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"彼岸筹谋","抽3张牌，然后弃2张牌。")
{
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await CardPileCmd.Draw(ctx,3,Owner);await FinalMechanics.DiscardFromHand(ctx,Owner,this,null,2,2);}
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class ReturnPunishment() : ExpansionCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"返魂追斩","造成{Damage:diff()}点伤害。\n目标本回合从[red]暂死[/red]归来过：改为攻击3次。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(12,ValueProp.Move)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.ReturnedTargetAvailable(this);
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).WithHitCount(BalanceRevision.ReturnedThisTurn(play.Target!,Owner)?3:1).Execute(ctx);
    protected override void OnUpgrade()=>AddKeyword(CardKeyword.Retain);
}

[Pool(typeof(RonovaCardPool))]
public sealed class GrantDeathAgain() : ExpansionCard(1,CardType.Skill,CardRarity.Rare,TargetType.AnyEnemy,"再予死亡","获得{Block:diff()}点格挡。\n使目标[red]暂死[/red]{SleepTurns}回合，无视归来保护。"),ISleepApplying
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<ReturnProtectionPower>()]);
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Block(play);
        if(play.Target is {} e)await DeathMechanics.Sleep(ctx,e,this);
    }
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}



