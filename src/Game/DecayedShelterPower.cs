using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Combat;
namespace Ronova.Game;

// Native Rebound owns the same result-modification timing. Here every next
// card type qualifies, including Powers and cards that would Exhaust.
public sealed class DecayedShelterPower() : RonovaPower("遗灰回收","本回合打出的下一张牌在结算后返回手牌。\n（能力牌和消耗牌也可以）")
{
    private CardModel? protectedCard;
    private bool resolved;
    public override PowerType Type=>PowerType.Buff;
    public override PowerStackType StackType=>PowerStackType.Single;
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
    private bool Matches(CardModel card)=>!resolved&&card.Owner?.Creature==Owner&&(protectedCard==null||ReferenceEquals(card,protectedCard));
    internal bool Returns(CardModel card)=>Matches(card);
    private void Reserve(CardModel card){if(protectedCard==null&&Matches(card))protectedCard=card;}
#if STS2_API1071
    public override (PileType,CardPilePosition) ModifyCardPlayResultPileTypeAndPosition(CardModel card,bool isAutoPlay,ResourceInfo resources,PileType pileType,CardPilePosition position)
    {
        if(Matches(card))return (PileType.Hand,CardPilePosition.Bottom);
        return (pileType,position);
    }
    public override Task AfterModifyingCardPlayResultPileOrPosition(CardModel card,PileType pileType,CardPilePosition position)
    {Reserve(card);return Task.CompletedTask;}
#else
    public override CardLocation ModifyCardPlayResultLocation(CardModel card,bool isAutoPlay,ResourceInfo resources,CardLocation location)
    {
        if(!Matches(card))return location;
        location.pileType=PileType.Hand;
        location.position=CardPilePosition.Bottom;
        location.player=Owner.Player!;
        return location;
    }
    public override Task AfterModifyingCardPlayResultLocation(CardModel card,CardLocation location)
    {Reserve(card);return Task.CompletedTask;}
#endif
    // Also reserve an already-Hand result: the native modifier callback only
    // runs when this modifier actually changed the location.
    public override Task BeforeCardPlayed(CardPlay play)
    {if(play.IsFirstInSeries)Reserve(play.Card);return Task.CompletedTask;}
    public override async Task AfterCardPlayed(PlayerChoiceContext ctx,CardPlay play)
    {
        if(!resolved&&ReferenceEquals(play.Card,protectedCard)&&play.IsLastInSeries)
        {
            resolved=true;
            // Resolve once after the full series, even if a Power or another
            // effect used its own departure path. Native Add handles a full hand.
            if(FinalMechanics.Live&&Owner.IsAlive&&play.Card.Owner?.Creature==Owner)
            {
                try
                {
                    AshCardReturnVisuals.Restore(play.Card);
                    if(play.Card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(play.Card,PileType.Hand,CardPilePosition.Bottom,this);
                }
                catch(System.Exception e){Godot.GD.PrintErr($"[Ronova] Ash Recovery return failed: {e.GetType().Name}: {e.Message}");}
            }
            await PowerCmd.Remove(this);
        }
    }
    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx,CombatSide side,IEnumerable<Creature> participants)
    {
        if(side==CombatSide.Player&&participants.Contains(Owner))await PowerCmd.Remove(this);
    }
}

