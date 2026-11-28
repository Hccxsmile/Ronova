using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Combat;
namespace Ronova.Game;

// Keep the legacy ID and amount semantics for previously synchronized combat states.
public sealed class ImmortalCorruptionPower() : RonovaPower("不朽者的腐败（旧版兼容）","每回合首次对磨损至少30层的敌人造成未格挡的攻击伤害：额外造成{Amount}点非攻击伤害。") { }
public sealed class CorruptionGrowthPower() : RonovaPower("不朽者的腐败","每回合首次对磨损至少30层的敌人造成未格挡的攻击伤害：获得{Amount}点力量。")
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips
        =>base.ExtraHoverTips.Concat([MegaCrit.Sts2.Core.HoverTips.HoverTipFactory.FromPower<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>()]);
}
public sealed class UndyingDecayPower() : RonovaPower("残朽不灭","每回合首次用牌消耗原本30层以上磨损的敌人的磨损：本场战斗敏捷+{Amount}。") { }
public sealed class DecayOverflowPower() : RonovaPower("腐朽溢出","成功施加磨损时：超过50层的新增部分，每层造成{Amount}点非攻击伤害。") { }
public sealed class RemainingBodyPower() : RonovaPower("残存之躯","本回合失去{Amount}点力量。")
{
    public override PowerType Type=>PowerType.Debuff;
    public override async Task BeforeApplied(Creature target,decimal amount,Creature? applier,CardModel? cardSource)
        =>await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(new ThrowingPlayerChoiceContext(),target,-amount,applier,cardSource,true);
    public override async Task AfterPowerAmountChanged(PlayerChoiceContext ctx,PowerModel power,decimal amount,Creature? applier,CardModel? cardSource)
    {if(power==this&&amount!=Amount)await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(ctx,Owner,-amount,applier,cardSource,true);}
    public override async Task AfterRemoved(Creature oldOwner)
    {if(oldOwner.IsAlive&&FinalMechanics.Live)await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.StrengthPower>(new ThrowingPlayerChoiceContext(),oldOwner,Amount,oldOwner,null,true);}
}
public sealed class DeathHasNotComePower() : RonovaPower("死亡并未到来","本回合造成的伤害额外降低{Amount}%，与磨损独立相乘。")
{
    public override PowerType Type=>PowerType.Debuff;
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource
#if !STS2_API1071
        ,CardPlay? cardPlay
#endif
        )=>dealer==Owner?1m-Math.Clamp(Amount<=1?30:Amount,0,100)/100m:1m;
}

