using MegaCrit.Sts2.Core.Hooks;

namespace Ronova.Game;

// Read all eligible contracts before native damage preview. Never exhaust cards
// or reuse the already-modified Damage.PreviewValue, which would apply Wear twice.
public sealed class FinalSettlementDamageVar() : DynamicVar("TotalDamage",0)
{
    public override void UpdateCardPreview(CardModel card,CardPreviewMode previewMode,Creature? target,bool runGlobalHooks)
    {
        EnchantedValue=PreviewValue=0;
        if(!runGlobalHooks||!card.IsMutable||card.Owner?.Creature is not {} dealer||target?.IsAlive!=true)return;
        decimal damage=card.DynamicVars["Damage"].BaseValue+
            FinalMechanics.ContractsInCombat(card.Owner).Count()*card.DynamicVars["Extra"].BaseValue+
            FinalMechanics.SettlementExhaustCount(card.Owner)*card.DynamicVars["History"].BaseValue;
        EnchantedValue=damage;
        PreviewValue=Hook.ModifyDamage(card.Owner.RunState,card.CombatState,target,dealer,
            damage,ValueProp.Move,card,
#if !STS2_API1071
            null,
#endif
            ModifyDamageHookType.All,previewMode,out _);
    }
}
