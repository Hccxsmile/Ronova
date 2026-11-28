using MegaCrit.Sts2.Core.Hooks;

namespace Ronova.Game;

// Display only: neither the Ratio used by OnPlay nor the target's Wear is changed.
public sealed class FinalRepaymentDamageVar() : DynamicVar("TotalDamage",0)
{
    public bool HasTarget { get; private set; }

    public override void UpdateCardPreview(CardModel card,CardPreviewMode previewMode,Creature? target,bool runGlobalHooks)
    {
        HasTarget=false;
        EnchantedValue=PreviewValue=0;
        if(!runGlobalHooks||!card.IsMutable||card.Owner?.Creature is not {} dealer||target?.IsAlive!=true)return;

        decimal damage=(DeathMechanics.Wear(target)/2)*card.DynamicVars["Ratio"].BaseValue;
        EnchantedValue=damage;
        // Match the existing attack scope while the native preview reads powers.
        // Target Wear is still present during aiming, so exclude its bonus here;
        // Strength, Weak, Vulnerable, enchantments and native caps still apply.
        var state=DeathMechanics.Player(card.Owner);
        var previousCard=state.WearIndependentCard;
        var previousTarget=state.WearIndependentTarget;
        state.WearIndependentCard=card;
        state.WearIndependentTarget=target;
        try
        {
            PreviewValue=DeathMechanics.SleepDamageBlocked(target)?0:Hook.ModifyDamage(card.Owner.RunState,
                card.CombatState,target,dealer,damage,ValueProp.Move,card,
#if !STS2_API1071
                null,
#endif
                ModifyDamageHookType.All,previewMode,out _);
            HasTarget=true;
        }
        finally
        {
            state.WearIndependentCard=previousCard;
            state.WearIndependentTarget=previousTarget;
        }
    }
}
