using MegaCrit.Sts2.Core.Hooks;
using Ronova.Cards;

namespace Ronova.Game;

// Optional consumption: the description explicitly states the assumed count.
// Preview hooks run once on the combined hit, matching the actual AOE command.
public sealed class BreachBladeDamageVar() : DynamicVar("MaxDamage",0)
{
    public override void UpdateCardPreview(CardModel card,CardPreviewMode previewMode,Creature? target,bool runGlobalHooks)
    {
        int count=card is BreachBlade blade?blade.AvailableContracts:0;
        decimal damage=card.DynamicVars["Damage"].BaseValue+count*card.DynamicVars["Extra"].BaseValue;
        EnchantedValue=PreviewValue=damage;
        if(!runGlobalHooks||!card.IsMutable||card.Owner?.Creature is not {} dealer)return;
        PreviewValue=Hook.ModifyDamage(card.Owner.RunState,card.CombatState,target,dealer,
            damage,ValueProp.Move,card,
#if !STS2_API1071
            null,
#endif
            ModifyDamageHookType.All,previewMode,out _);
    }
}
