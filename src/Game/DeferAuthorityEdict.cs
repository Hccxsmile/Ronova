using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Relics;
using Ronova.Cards;
namespace Ronova.Game;

// Only the native starter-upgrade replacement grants this Starter-rarity relic.
// Shared intrinsic rules supply its single listener; no duplicate turn hooks.
[Pool(typeof(RonovaRelicPool))]
public sealed class DeferAuthorityEdict : CustomRelicModel
{
    private HashSet<Creature> rewarded=[];
    protected override void DeepCloneFields(){base.DeepCloneFields();rewarded=[];}
    public override RelicRarity Rarity=>RelicRarity.Starter;
    internal static GrantDeathAgain RewardPreview()
    {
        var card=(GrantDeathAgain)ModelDb.Card<GrantDeathAgain>().ToMutable();
        card.AddKeyword(CardKeyword.Ethereal);
        return card;
    }
    protected override IEnumerable<IHoverTip> ExtraHoverTips=>[HoverTipFactory.FromCard<DelayEdict>(),HoverTipFactory.FromCard(RewardPreview())];
    public override string PackedIconPath=>"res://Ronova/images/relics/DeferAuthorityEdict.png";
    protected override string PackedIconOutlinePath=>"res://Ronova/images/relics/DeferAuthorityEdict_outline.png";
    protected override string BigIconPath=>"res://Ronova/images/relics/big/DeferAuthorityEdict.png";
    public override Task BeforeCombatStart(){rewarded.Clear();return Task.CompletedTask;}
    public override Task BeforeDamageReceived(PlayerChoiceContext ctx,Creature target,decimal amount,ValueProp props,Creature? dealer,CardModel? source)
    {
        // A genuinely revived enemy can be killed again; repeated callbacks for
        // the same death cannot grant a second card.
        if(target.IsAlive)rewarded.Remove(target);
        return Task.CompletedTask;
    }
    public override async Task AfterDeath(PlayerChoiceContext ctx,Creature creature,
#if STS2_API1130
        CardModel? source,
#endif
        bool wasRemovalPrevented,float deathAnimLength)
    {
        if(wasRemovalPrevented||!creature.IsMonster||!creature.IsDead||IsMelted||!Owner.Creature.IsAlive||!FinalMechanics.Live)
            return;
        if(DeathMechanics.Enemy(creature).DeathDealer!=Owner.Creature||!rewarded.Add(creature))return;
        var card=Owner.Creature.CombatState!.CreateCard<GrantDeathAgain>(Owner);
        card.AddKeyword(CardKeyword.Ethereal);
        await CardPileCmd.AddGeneratedCardToCombat(card,PileType.Hand,Owner);
    }
}

[HarmonyPatch(typeof(TouchOfOrobas),nameof(TouchOfOrobas.GetUpgradedStarterRelic))]
internal static class RonovaStarterUpgrade
{
    static void Postfix(RelicModel __0,ref RelicModel __result)
    {
        if(__0 is DeferAuthority)__result=ModelDb.Relic<DeferAuthorityEdict>();
    }
}
