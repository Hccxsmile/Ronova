using MegaCrit.Sts2.Core.CardSelection;
namespace Ronova.Cards;

// 本轮架构重构新增的 6 张"消耗"工具牌（替代删除的 6 张同质牌）。
[Pool(typeof(RonovaCardPool))]
public sealed class GraveBurial() : V0Card(1,CardType.Skill,CardRarity.Common,TargetType.Self,"归葬","获得{Block:diff()}点格挡。\n消耗手牌中的1张牌。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(6,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {await Block(play);await FinalMechanics.ConsumeOneFromHand(ctx,Owner,this,null,1,1);}
    protected override void OnUpgrade()=>Up("Block",3);
}

[Pool(typeof(RonovaCardPool))]
public sealed class ContractSever() : V0Card(0,CardType.Skill,CardRarity.Common,TargetType.AnyEnemy,"立契","给予目标{Vulnerable:diff()}层易伤。\n将1张[gold]死契[/gold]加入弃牌堆。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Vulnerable",2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        if(play.Target!.IsAlive)
            await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.VulnerablePower>(ctx,play.Target,V("Vulnerable"),Owner.Creature,this);
        await FinalMechanics.CreateContracts(ctx,Owner,1,PileType.Discard);
    }
    protected override void OnUpgrade()=>Up("Vulnerable",1);
}

[Pool(typeof(RonovaCardPool))]
public sealed class GraveBlade() : V0Card(1,CardType.Attack,CardRarity.Common,TargetType.AnyEnemy,"葬刃","造成{Damage:diff()}点伤害。\n本回合消耗过牌：再造成{Extra:diff()}点伤害。")
{
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(9,ValueProp.Move),new DynamicVar("Extra",5)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.ExhaustedThisTurn(this);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        bool consumed=FinalMechanics.State(Owner).ConsumedThisTurn>0;
        await Hit(ctx,play,V("Damage"));
        if(consumed&&play.Target!.IsAlive)await Hit(ctx,play,V("Extra"));
    }
    protected override void OnUpgrade(){Up("Damage",3);Up("Extra",1);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class DeadCurtain() : V0Card(1,CardType.Skill,CardRarity.Common,TargetType.Self,"死者之幕","获得{Block:diff()}点格挡。\n本回合消耗过牌：额外获得{Extra:diff()}点格挡。")
{
    public override bool GainsBlock=>true;
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new BlockVar(8,ValueProp.Move),new DynamicVar("Extra",4)];
    protected override bool ShouldGlowGoldInternal=>RonovaCardGlow.ExhaustedThisTurn(this);
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        bool consumed=FinalMechanics.State(Owner).ConsumedThisTurn>0;
        await Block(play,V("Block")+(consumed?V("Extra"):0));
    }
    protected override void OnUpgrade(){Up("Block",3);Up("Extra",1);}
}

[Pool(typeof(RonovaCardPool))]
public sealed class CoffinSort() : V0Card(0,CardType.Skill,CardRarity.Common,TargetType.Self,"灵柩整理","抽{Cards:diff()}张牌。\n然后选择1张手牌，放到抽牌堆顶。")
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CardsVar(2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        await CardPileCmd.Draw(ctx,V("Cards"),Owner);
        var card=(await FinalMechanics.SelectHand(ctx,Owner,this,1,1,prompt:SelectionScreenPrompt)).FirstOrDefault();
        if(card!=null)await CardPileCmd.Add(card,PileType.Draw,CardPilePosition.Top,this);
    }
    protected override void OnUpgrade()=>Up("Cards",1);
}

// Retired from rewards; keep the old ID readable for existing saves.
public sealed class AshRecovery() : V0Card(1,CardType.Skill,CardRarity.Rare,TargetType.Self,"遗灰回收","从消耗堆取回1张非临时攻击或技能牌，赋予消耗。\n不能取回遗灰回收。",autoAdd:false)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override bool IsPlayable=>Candidates().Length>0;
    private CardModel[] Candidates()=>PileType.Exhaust.GetPile(Owner).Cards
        .Where(c=>c is not AshRecovery&&!TemporaryCards.IsTemporary(c)&&(c.Type is CardType.Attack or CardType.Skill)).ToArray();
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        var pool=Candidates();
        if(pool.Length==0)return;
        var picked=(await CardSelectCmd.FromSimpleGrid(ctx,pool,Owner,new CardSelectorPrefs(SelectionScreenPrompt,1,1))).FirstOrDefault();
        if(picked is null)return;
        picked.AddKeyword(CardKeyword.Exhaust);
        await CardPileCmd.Add(picked,PileType.Hand);
    }
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}
