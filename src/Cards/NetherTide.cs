namespace Ronova.Cards;

[Pool(typeof(RonovaCardPool))]
public sealed class NetherTide() : CompletionCard(1,CardType.Attack,CardRarity.Uncommon,TargetType.AllEnemies,"亡契冥潮","对所有敌人造成{Damage:diff()}点伤害。\n将2张死契加入手牌。")
{
    public override string PortraitPath=>CardImage(nameof(DecayedShelter));
    public override string CustomPortraitPath=>BigCardImage(nameof(DecayedShelter));
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DamageVar(18,ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){await AllHit(ctx,play,V("Damage"));await FinalMechanics.CreateContracts(ctx,Owner,2,PileType.Hand);}
    protected override void OnUpgrade()=>Up("Damage",6);
}
