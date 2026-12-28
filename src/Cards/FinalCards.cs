using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
namespace Ronova.Cards;
public interface ISleepApplying { }
public abstract class FinalCard(int cost,CardType type,CardRarity rarity,TargetType target,string title,string text,bool autoAdd=true)
    : ExpansionCard(cost,type,rarity,target,title,text,autoAdd)
{
    public MegaCrit.Sts2.Core.Localization.LocString ChoicePrompt=>SelectionScreenPrompt;
    protected FinalRuleState State=>FinalMechanics.State(Owner);
    protected async Task Buff<T>(PlayerChoiceContext ctx,int amount=1) where T:PowerModel
    {await SetPower<T>(ctx,amount);State.PowerSources[typeof(T)]=this;}
    protected async Task AddBuff<T>(PlayerChoiceContext ctx,int amount) where T:PowerModel
    {await PowerCmd.Apply<T>(ctx,Owner.Creature,amount,Owner.Creature,this);State.PowerSources[typeof(T)]=this;}
}
[Pool(typeof(RonovaCardPool))]
public sealed class LifeContract() : FinalCard(0,CardType.Status,CardRarity.Status,TargetType.Self,"生契","回复{Life:diff()}点生命。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Life",3)];
    public override int MaxUpgradeLevel=>1;
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override void OnUpgrade()=>Up("Life",1);
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>CreatureCmd.Heal(Owner.Creature,V("Life"));
}
// Temporary death 13–18.
[Pool(typeof(RonovaCardPool))]
public sealed class FuneralScar() : FinalCard(1,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy,"葬痕","造成{Damage:diff()}点伤害。\n下回合开始时，再对目标造成{Damage:diff()}点伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(8,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Hit(ctx,play);
        if(FinalMechanics.Live&&Owner.Creature.IsAlive&&play.Target!.IsAlive)
            await PowerCmd.Apply<FuneralScarPower>(ctx,play.Target,V("Damage"),Owner.Creature,this);
    }
    protected override void OnUpgrade()=>Up("Damage",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class SilenceRitual() : FinalCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"死寂仪式","抽{Cards:diff()}张牌。\n目标[gold]磨损[/gold]至少10层：\n消耗10层，获得{Energy:diff()}点能量。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CardsVar(2),new DynamicVar("Energy",1)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.WearTargetAvailable(this,10);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await CardPileCmd.Draw(ctx,V("Cards"),Owner);
        // The enemy is selected by the native card-targeting arrow before play.
        // Pay only after drawing, using the target's current remaining Wear.
        if(FinalMechanics.Live&&Owner.Creature.IsAlive&&play.Target is {} target&&
            await DeathMechanics.ConsumeExactWear(ctx,target,10,this))
            await PlayerCmd.GainEnergy(V("Energy"),Owner);
    }
    protected override void OnUpgrade()=>Up("Cards",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class SoulReturns() : FinalCard(2,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"冥府处刑","只能对有归来保护的敌人使用。\n造成{Damage:diff()}点伤害。")
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat([MegaCrit.Sts2.Core.HoverTips.HoverTipFactory.FromPower<ReturnProtectionPower>()]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(50,ValueProp.Move)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.ReturnProtectedTargetAvailable(this);

    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        if(play.Target is {} target&&DeathMechanics.ReturnProtected(target))
            await DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(target).Execute(ctx);
    }
    protected override void OnUpgrade()=>AddKeyword(CardKeyword.Retain);
}

[Pool(typeof(RonovaCardPool))]
public sealed class LifeDeathBoundary() : FinalCard(2,CardType.Power,CardRarity.Uncommon,TargetType.Self,"生死交界","每次出牌用牌消耗敌人[gold]磨损[/gold]后：\n{IfUpgraded:show:选择|随机}1张手牌，本回合费用降低1。")
{
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>FinalMechanics.AddBoundaryStack(ctx,Owner,IsUpgraded,this);
}
[Pool(typeof(RonovaCardPool))]
public sealed class UniversalSilence() : FinalCard(3,CardType.Skill,CardRarity.Rare,TargetType.AllEnemies,"众生俱寂","所有敌人[red]暂死[/red]{SleepTurns}回合。{IfUpgraded:show:\n下回合所有敌人受到的伤害翻倍。|}"),ISleepApplying
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){foreach(var e in Living){await DeathMechanics.Sleep(ctx,e,this);if(IsUpgraded&&e.IsAlive)await PowerCmd.Apply<SilencePromisePower>(ctx,e,1,Owner.Creature,this);}}
    protected override void OnUpgrade(){}
}
[Pool(typeof(RonovaCardPool))]
public sealed class Reborn() : FinalCard(2,CardType.Power,CardRarity.Rare,TargetType.Self,"永夜庇佑","每回合开始时，获得{Block:diff()}点格挡。")
{protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Block",7)];protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>AddBuff<RebornPower>(ctx,(int)V("Block"));protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);}
[Pool(typeof(RonovaCardPool))]
public sealed class AdvanceEdge() : FinalCard(2,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"销契裁决","造成{Damage:diff()}点伤害。\n本回合每消耗1张[gold]死契[/gold]：追加1次攻击。{HasExtraHits:cond:\n当前追加：[green]{ExtraHits}[/green]次攻击。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(14,ValueProp.Move),new AdditionalAttackPreviewVar()];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.ContractsExhaustedThisTurn(this);
    protected override void AddExtraArgsToDescription(LocString description){base.AddExtraArgsToDescription(description);description.Add("HasExtraHits",((AdditionalAttackPreviewVar)DynamicVars["RepeatPreview"]).Count(this)>0);description.Add("ExtraHits",((AdditionalAttackPreviewVar)DynamicVars["RepeatPreview"]).Count(this));}
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){int repeats=FinalMechanics.State(Owner).ContractsExhaustedThisTurn;for(int i=0;i<=repeats&&play.Target!.IsAlive;i++)await Hit(ctx,play);}
    protected override void OnUpgrade()=>Up("Damage",4);
}
[Pool(typeof(RonovaCardPool))]
public sealed class AdvanceInsight() : FinalCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"预支洞见","抽{Cards:diff()}张牌。\n将1张[gold]死契[/gold]加入弃牌堆。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CardsVar(2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await CardPileCmd.Draw(ctx,V("Cards"),Owner);await DeathMechanics.AddContracts(ctx,this,1);}
    protected override void OnUpgrade()=>Up("Cards",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BreachBlade() : FinalCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AllEnemies,"违约之刃","消耗手牌或弃牌堆至多2张[gold]死契[/gold]。\n对所有敌人造成{Damage:diff()}点伤害，每消耗1张，伤害提高{Extra:diff()}点。{ConsumePreview:cond:\n消耗{Contracts}张：预计{MaxDamage:diff()}点伤害。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(7,ValueProp.Move),new DynamicVar("Extra",3),new BreachBladeDamageVar()];
    public int AvailableContracts=>!IsMutable||Owner?.PlayerCombatState==null?0:Math.Min(2,FinalMechanics.ContractsInCombat(Owner).Count(c=>c.Pile?.Type is PileType.Hand or PileType.Discard));
    protected override void AddExtraArgsToDescription(MegaCrit.Sts2.Core.Localization.LocString description)
    {
        base.AddExtraArgsToDescription(description);
        bool preview=IsMutable&&Owner?.PlayerCombatState!=null&&Pile?.IsCombatPile==true&&FinalMechanics.Live;
        description.Add("ConsumePreview",preview);description.Add("Contracts",preview?AvailableContracts:0);
    }
    public override Task AfterCardChangedPiles(CardModel card,PileType oldPileType,AbstractModel? clonedBy)
    {
        if(card is DeathContract&&card.Owner==Owner&&Pile?.Type==PileType.Hand)
            MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(this)?.UpdateVisuals(PileType.Hand,CardPreviewMode.Normal);
        return Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        int cancelled=await FinalMechanics.ConsumeSelectedContracts(ctx,Owner,this,2);
        if(FinalMechanics.Live)await DamageCmd.Attack(V("Damage")+cancelled*V("Extra")).FromRonovaCard(this,play).TargetingAllOpponents(Owner.Creature.CombatState!).Execute(ctx);
    }
    protected override void OnUpgrade(){Up("Damage",3);Up("Extra",1);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class ContractShelter() : FinalCard(1,CardType.Skill,CardRarity.Common,TargetType.Self,"契约庇护","获得{Block:diff()}点格挡。\n可从抽牌堆或弃牌堆取回至多{Count:diff()}张[gold]死契[/gold]，本回合0费。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move),new DynamicVar("Count",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Block(play);
        if(!FinalMechanics.Live||!Owner.Creature.IsAlive)return;
        var candidates=FinalMechanics.ContractsInCombat(Owner).Where(c=>c.Pile?.Type is PileType.Draw or PileType.Discard).ToArray();
        if(candidates.Length==0)return;
        var prefs=new CardSelectorPrefs(SelectionScreenPrompt,0,Math.Min((int)V("Count"),candidates.Length));
        var selected=await CardSelectCmd.FromSimpleGrid(ctx,candidates,Owner,prefs);
        foreach(var card in selected.Distinct().Take((int)V("Count")))
        {
            if(!FinalMechanics.Live||!Owner.Creature.IsAlive)break;
            if(card.Owner!=Owner||!candidates.Contains(card)||card.Pile?.Type is not (PileType.Draw or PileType.Discard))continue;
            await CardPileCmd.Add(card,PileType.Hand);
            if(card.Pile?.Type==PileType.Hand)FinalMechanics.FreeThisTurn(card);
        }
    }
    protected override void OnUpgrade(){Up("Block",3);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class PayWithBlood() : FinalCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"以血换时","失去3点生命，抽{Cards:diff()}张牌，获得{Energy:diff()}点能量。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Life",3),new CardsVar(2),new DynamicVar("Energy",1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await DeathMechanics.FixedLoss(ctx,Owner,(int)V("Life"),false);
        if(!Owner.Creature.IsAlive||!FinalMechanics.Live)return;
        await CardPileCmd.Draw(ctx,V("Cards"),Owner);await PlayerCmd.GainEnergy(V("Energy"),Owner);
    }
    protected override void OnUpgrade()=>Up("Energy",1);
}

[Pool(typeof(RonovaCardPool))]
public sealed class FulfillmentEcho() : FinalCard(1,CardType.Power,CardRarity.Uncommon,TargetType.Self,"履约回响","每当你打出[gold]死契[/gold]时，对所有敌人施加{Wear:diff()}层[gold]磨损[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Wear",8)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>Buff<FulfillmentEchoPower>(ctx,(int)V("Wear"));
    protected override void OnUpgrade()=>Up("Wear",4);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BreachGift() : FinalCard(1,CardType.Power,CardRarity.Uncommon,TargetType.Self,"销契馈赠","每次出牌由其他卡牌消耗[gold]死契[/gold]：获得1点能量。{IfUpgraded:show:\n额外抽1张牌。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await PowerCmd.Apply<BreachGiftPower>(ctx,Owner.Creature,IsUpgraded?2:1,Owner.Creature,this);
    }
    protected override void OnUpgrade()=>Up("Cards",1);
}
// 保留旧ID，退出奖励池。
public sealed class EarlySettlement() : FinalCard(0,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"提前清算","消耗1张手牌。\n消耗的是[gold]死契[/gold]：抽{Cards:diff()}张牌。",autoAdd:false)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        var spent=await FinalMechanics.ConsumeOneFromHand(ctx,Owner,this,null,1,1);
        if(spent is DeathContract)await CardPileCmd.Draw(ctx,V("Cards"),Owner);
    }
    protected override void OnUpgrade()=>Up("Cards",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class DebtRollover() : FinalCard(0,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"余势滚转","造成{Damage:diff()}点伤害X次。\n下回合开始时，返还本次消耗的能量。")
{
    protected override bool HasEnergyCostX=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(8,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        int hits=Math.Max(0,ResolveEnergyXValue());
        if(hits>0)await DamageCmd.Attack(V("Damage")).FromRonovaCard(this,play).Targeting(play.Target!).WithHitCount(hits).Execute(ctx);
        if(FinalMechanics.Live&&Owner.Creature.IsAlive)State.NextEnergy+=AttackRework.EnergyRefund(play.Resources.EnergySpent);
    }
    protected override void OnUpgrade()=>Up("Damage",2);
}

[Pool(typeof(RonovaCardPool))]
public sealed class FinalSettlement() : FinalCard(2,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"最终清算","造成{Damage:diff()}点伤害，消耗所有死契。\n每消耗一张死契，伤害+{Extra:diff()}；\n消耗堆内每有一张死契，伤害+{History:diff()}。{IsTargeting:cond:\n合计：{TotalDamage:diff()}点伤害。|}")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(12,ValueProp.Move),new DynamicVar("Extra",8),new DynamicVar("History",4),new FinalSettlementDamageVar()];
    public override Task AfterCardChangedPiles(CardModel card,PileType oldPileType,AbstractModel? clonedBy)
    {
        // Keep the native card face current when another contract is created,
        // played or exhausted; the displayed count never changes gameplay vars.
        if(card is DeathContract&&card.Owner==Owner&&Pile?.Type==PileType.Hand)
            MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(this)?.UpdateVisuals(PileType.Hand,CardPreviewMode.Normal);
        return Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        // Snapshot both piles before consumption, so the same contract cannot
        // receive the outside and inside bonuses during one settlement.
        int outside=FinalMechanics.ContractsInCombat(Owner).Count();
        int inside=FinalMechanics.SettlementExhaustCount(Owner);
        await FinalMechanics.ConsumeAllContracts(ctx,Owner);
        if(FinalMechanics.Live&&Owner.Creature.IsAlive&&play.Target!.IsAlive)
            await Hit(ctx,play,V("Damage")+outside*V("Extra")+inside*V("History"));
    }
    protected override void OnUpgrade(){Up("Damage",3);Up("Extra",2);Up("History",1);}
}
[Pool(typeof(RonovaCardPool))]
public sealed class BorrowAllLife() : FinalCard(2,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"借尽余命","造成{Damage:diff()}点伤害。\n将2张[gold]死契[/gold]加入弃牌堆。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(40,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Hit(ctx,play);await DeathMechanics.AddContracts(ctx,this,2);}
    protected override void OnUpgrade()=>Up("Damage",10);
}
[Pool(typeof(RonovaCardPool))]
public sealed class DeathTerms() : FinalCard(1,CardType.Power,CardRarity.Rare,TargetType.Self,"死亡条款","你的回合首次消耗牌：\n获得{Block:diff()}点格挡，抽1张牌。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(4,ValueProp.Unpowered)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>AddBuff<DeathTermsPower>(ctx,(int)V("Block"));
    protected override void OnUpgrade()=>Up("Block",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class TransformContracts() : FinalCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"死生转契","获得{Block:diff()}点格挡。\n手牌所有[gold]死契[/gold]变为[gold]生契{IfUpgraded:show:+|}[/gold]。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(6,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Block(play);
        foreach(var c in FinalMechanics.Hand(Owner).OfType<DeathContract>().ToArray())
            await BalanceRevision.TransformLife(c,IsUpgraded);

    }
    protected override void OnUpgrade()=>Up("Block",3);
}

// Twelve confirmed cross-route cards. No retired proposals.
[Pool(typeof(RonovaCardPool))]
public sealed class DebtToTheDead() : FinalCard(1,CardType.Skill,CardRarity.Rare,TargetType.Self,"债归亡者","获得{Block:diff()}点格挡。\n消耗手牌或弃牌堆至多2张[gold]死契[/gold]，每张额外获得{Extra:diff()}点格挡并抽1张牌。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move),new DynamicVar("Extra",5)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Block(play);
        int cancelled=await FinalMechanics.ConsumeSelectedContracts(ctx,Owner,this,2);
        if(cancelled>0&&FinalMechanics.Live){await CreatureCmd.GainBlock(Owner.Creature,cancelled*V("Extra"),ValueProp.Unpowered,null);await CardPileCmd.Draw(ctx,cancelled,Owner);}
    }
    protected override void OnUpgrade(){Up("Block",3);Up("Extra",2);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class DecayStagnation() : FinalCard(1,CardType.Power,CardRarity.Rare,TargetType.Self,"腐朽停滞","你的回合内，每次施加[gold]磨损[/gold]：额外施加{Extra:diff()}层[gold]磨损[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Extra",5)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>Buff<DecayStagnationPower>(ctx,(int)V("Extra"));
    protected override void OnUpgrade()=>Up("Extra",3);
}

[Pool(typeof(RonovaCardPool))]
public sealed class BeyondCollection() : FinalCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"以契蚀命","消耗1张手牌。\n施加{Wear:diff()}层[gold]磨损[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Wear",20)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){if(await FinalMechanics.ConsumeOneFromHand(ctx,Owner,this,null,1,1)!=null)await DeathMechanics.ApplyWear(ctx,play.Target!,(int)V("Wear"),this);}
    protected override void OnUpgrade()=>Up("Wear",8);
}

[Pool(typeof(RonovaCardPool))]
public sealed class WearPaysDebt() : FinalCard(2,CardType.Skill,CardRarity.Uncommon,TargetType.AnyEnemy,"腐朽增殖","使目标的[gold]磨损[/gold]翻倍。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
        // Add exactly the current reserve through the shared Wear path. Fixed
        // application bonuses must not turn "double" into "double plus bonus".
        =>DeathMechanics.ApplyWear(ctx,play.Target!,DeathMechanics.Wear(play.Target!),Owner,this,includeCardBonus:false);
    protected override void OnUpgrade()=>RemoveKeyword(CardKeyword.Exhaust);
}

[Pool(typeof(RonovaCardPool))]
public sealed class LivingRepayment() : FinalCard(1,CardType.Skill,CardRarity.Uncommon,TargetType.Self,"生者偿债","获得{Block:diff()}点格挡。\n将弃牌堆中至多2张状态牌变为[gold]生契[/gold]。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(6,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await Block(play);
        if(!FinalMechanics.Live)return;
        var candidates=PileType.Discard.GetPile(Owner).Cards.Where(c=>c.Owner==Owner&&c.Type==CardType.Status&&c is not LifeContract&&c.IsTransformable).ToArray();
        if(candidates.Length>0)
        {
            var selected=(await CardSelectCmd.FromSimpleGrid(ctx,candidates,Owner,new CardSelectorPrefs(SelectionScreenPrompt,0,2))).Distinct().Take(2).ToArray();
            foreach(var card in selected)
            {
                if(!FinalMechanics.Live||!Owner.Creature.IsAlive)break;
                if(candidates.Contains(card)&&card.Owner==Owner&&card.Pile?.Type==PileType.Discard&&card.IsTransformable)
                    await CardCmd.TransformTo<LifeContract>(card);
            }
        }

    }
    protected override void OnUpgrade()=>Up("Block",3);
}

[Pool(typeof(RonovaCardPool))]
public sealed class ReverseFate() : FinalCard(1,CardType.Attack,CardRarity.Rare,TargetType.AnyEnemy,"终末反转","造成{Damage:diff()}点伤害。\n本回合下一张攻击牌：攻击伤害+{Bonus:diff()}%。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(10,ValueProp.Move),new DynamicVar("Bonus",50)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Hit(ctx,play);if(FinalMechanics.Live){State.NextAttack.Arm();State.NextAttackBonus=(int)V("Bonus");await SetPower<NextAttackDoublePower>(ctx,(int)V("Bonus"));}}
    protected override void OnUpgrade(){Up("Damage",4);Up("Bonus",25);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class RefuseDeath() : FinalCard(1,CardType.Skill,CardRarity.Rare,TargetType.Self,"不许死去","获得{Block:diff()}点格挡。\n下回合前首次受到致命伤害：剩1点生命，将2张[gold]死契[/gold]加入弃牌堆。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(10,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Block(play);await Buff<RefuseDeathPower>(ctx);State.Protected=true;State.ProtectionSource=this;}
    protected override void OnUpgrade()=>Up("Block",4);
}
[Pool(typeof(RonovaCardPool))]
public sealed class BorrowedTomorrow() : FinalCard(1,CardType.Skill,CardRarity.Rare,TargetType.Self,"借来的明日","将1张[gold]死契[/gold]加入弃牌堆。\n从{IfUpgraded:show:抽牌堆或弃牌堆|抽牌堆}选1张牌加入手牌，本回合0费。\n每回合限用一次。")
{
    protected override bool IsPlayable=>!IsMutable||Owner?.Creature.CombatState==null||!State.TomorrowsUsed.Contains(this);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){if(!State.TomorrowsUsed.Add(this))return;await FinalMechanics.CreateContracts(ctx,Owner,1,PileType.Discard);if(!FinalMechanics.Live||!Owner.Creature.IsAlive)return;var cards=PileType.Draw.GetPile(Owner).Cards.AsEnumerable();if(IsUpgraded)cards=cards.Concat(PileType.Discard.GetPile(Owner).Cards);foreach(var c in await FinalMechanics.Choose(ctx,Owner,cards,1,1)){FinalMechanics.FreeThisTurn(c);await CardPileCmd.Add(c,PileType.Hand);}}
}
[Pool(typeof(RonovaCardPool))]
// Preserve the old model ID so existing decks and art paths migrate to the redesign.
public sealed class DeathPostponed() : FinalCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy,"死亡宣告","造成{Damage:diff()}点伤害。\n目标至少15层[gold]磨损[/gold]：消耗15层，使其[red]暂死[/red]{SleepTurns}回合。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(10,ValueProp.Move)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.SleepByWearAvailable(this,15);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Hit(ctx,play);var t=play.Target!;if(t.IsAlive&&DeathMechanics.CanApplySleep(t,this)&&DeathMechanics.Wear(t)>=15&&await DeathMechanics.ConsumeExactWear(ctx,t,15,this))await DeathMechanics.Sleep(ctx,t,this);}
    protected override void OnUpgrade()=>Up("Damage",4);
}

[Pool(typeof(RonovaCardPool))]
public sealed class DueRepayment() : FinalCard(1,CardType.Skill,CardRarity.Common,TargetType.Self,"余晖庇护","获得{Block:diff()}点格挡。\n下回合开始时再获得{Block:diff()}点格挡。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(7,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await Block(play);State.NextBlock+=(int)V("Block");}
    protected override void OnUpgrade()=>Up("Block",2);
}
[Pool(typeof(RonovaCardPool))]
public sealed class SealedLife() : FinalCard(1,CardType.Power,CardRarity.Rare,TargetType.Self,"余命封存","回合结束：保存至多{Count:diff()}点剩余能量至下回合。\n本场战斗首次保存：下回合获得1张[gold]延死敕令[/gold]。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Count",1)];
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>Buff<SealedLifePower>(ctx,(int)V("Count"));
    protected override void OnUpgrade()=>Up("Count",1);
}
[Pool(typeof(RonovaCardPool))]
public sealed class DeathNeverHappened() : FinalCard(3,CardType.Power,CardRarity.Rare,TargetType.Self,"死执形态","你施加的[red]暂死[/red]额外持续1回合，期间敌人可以受到伤害。{IfUpgraded:show:\n每回合你生成的第一张[gold]死契[/gold]改为[gold]生契[/gold]。|}")
{
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>FinalMechanics.ActivateTerminalForm(ctx,Owner,this,IsUpgraded);
}








