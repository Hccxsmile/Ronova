using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.Powers;
using Ronova.Cards;
namespace Ronova.Game;

public static class BalanceRevision
{
    public static bool ReturnedThisTurn(Creature target,Player player)=>!DeathMechanics.Sleeping(target)&&target.GetPower<ReturnProtectionPower>()!=null;
    public static async Task TransformLife(CardModel card,bool upgraded)
    {
        var pile=card.Pile;var owner=card.Owner;
        var before=pile!.Cards.ToHashSet();
        await CardCmd.TransformTo<LifeContract>(card);
        if(upgraded)
            foreach(var life in pile.Cards.OfType<LifeContract>().Where(c=>!before.Contains(c))){life.UpgradeInternal();life.FinalizeUpgradeInternal();}
    }
    public static async Task Returned(PlayerChoiceContext ctx,Creature target,Player caster)
    {
        if(caster.Creature.IsAlive&&caster.Creature.GetPower<ErosionEchoPower>()!=null)
        {
            int count=caster.Creature.Powers.OfType<ErosionEchoPower>().Sum(p=>p.Amount);
            await PowerCmd.Apply<StrengthPower>(ctx,caster.Creature,count,caster.Creature,null);
            await PowerCmd.Apply<DexterityPower>(ctx,caster.Creature,count,caster.Creature,null);
        }
    }
}

public sealed class SilencePromisePower() : RonovaPower("终寂余波","施加者的下回合，受到的伤害翻倍。")
{
    private int due;
    private Player? caster;
    public override PowerType Type=>PowerType.Debuff;
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
    public override Task AfterApplied(Creature? applier,CardModel? cardSource)
    {caster=applier?.Player??cardSource?.Owner;due=caster==null?int.MaxValue:DeathMechanics.Player(caster).Turn+1;return Task.CompletedTask;}
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
    )=>target==Owner&&caster!=null&&DeathMechanics.Player(caster).Turn==due&&Owner.CombatState?.CurrentSide==MegaCrit.Sts2.Core.Combat.CombatSide.Player?2m:1m;
    public override async Task AfterSideTurnEnd(PlayerChoiceContext ctx,MegaCrit.Sts2.Core.Combat.CombatSide side,IEnumerable<Creature> participants)
    {if(side==MegaCrit.Sts2.Core.Combat.CombatSide.Player&&caster!=null&&participants.Contains(caster.Creature)&&DeathMechanics.Player(caster).Turn>=due)await PowerCmd.Remove(this);}
}
