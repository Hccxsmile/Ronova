using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Nodes.Cards;
namespace Ronova.Game;

// Only genuine 1071/1110 API differences belong here; card behavior stays shared.
internal static class GameApi
{
    public static Task LoseBlock(PlayerChoiceContext ctx, Creature target, decimal amount, Creature remover)
    {
#if STS2_API1071
        return CreatureCmd.LoseBlock(target, amount);
#else
        return CreatureCmd.LoseBlock(ctx, target, amount, remover);
#endif
    }
    public static AttackCommand FromRonovaCard(this AttackCommand command, CardModel card, CardPlay play)
    {
#if STS2_API1071
        return command.FromCard(card);
#else
        return command.FromCard(card, play);
#endif
    }
    public static Task<IEnumerable<DamageResult>> Damage(PlayerChoiceContext ctx, Creature target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? source, CardPlay? play = null)
    {
#if STS2_API1071
        return CreatureCmd.Damage(ctx, target, amount, props, dealer, source);
#else
        return CreatureCmd.Damage(ctx, target, amount, props, dealer, source, play);
#endif
    }
    public static void Retain(CardModel card)
    {
#if STS2_API1071
        card.GiveSingleTurnRetain();
        NCard.FindOnTable(card)?.UpdateVisuals(card.Pile!.Type, CardPreviewMode.Normal);
#else
        CardCmd.ApplySingleTurnRetain(card);
#endif
    }
}
