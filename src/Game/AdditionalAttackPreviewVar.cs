using Ronova.Cards;
namespace Ronova.Game;

// Native preview target only; this variable never changes the combat hit count.
public sealed class AdditionalAttackPreviewVar() : DynamicVar("RepeatPreview",0)
{
    private WeakReference<Creature>? target;
    public override void UpdateCardPreview(CardModel card,CardPreviewMode mode,Creature? enemy,bool hooks)
    {
        target=enemy is null?null:new(enemy);
        EnchantedValue=PreviewValue=Count(card);
    }
    public int Count(CardModel card)
    {
        if(!card.IsMutable||card.Owner?.Creature.CombatState==null)return 0;
        return card switch {
            AdvanceEdge=>Math.Max(0,FinalMechanics.State(card.Owner).ContractsExhaustedThisTurn),
            FinalFlurry flurry=>flurry.CurrentExtraHits,
            BorrowedSweep when target?.TryGetTarget(out var enemy)==true&&enemy.IsAlive=>DeathMechanics.Wear(enemy)/25,
            _=>0
        };
    }
}
