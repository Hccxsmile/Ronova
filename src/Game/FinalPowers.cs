using MegaCrit.Sts2.Core.Entities.Powers;
namespace Ronova.Game;
public sealed class LifeDeathBoundaryPower() : RonovaPower("生死交界","每次出牌用牌消耗磨损：降低手牌本回合费用。")
{
    public override MegaCrit.Sts2.Core.Localization.LocString Description=>CurrentPowerDescriptions.Boundary(this);
    protected override string SmartDescriptionLocKey=>CurrentPowerDescriptions.SmartKey(this);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CurrentStatusVar("Chosen"),new CurrentStatusVar("Random")];
}
public sealed class RebornPower() : RonovaPower("永夜庇佑","每回合开始时，获得{Amount}点格挡。") { }
public sealed class FulfillmentEchoPower() : RonovaPower("履约回响","每当你打出[gold]死契[/gold]时，对所有敌人施加{Amount}层磨损。") { }
public sealed class BreachGiftPower() : RonovaPower("销契馈赠","每次出牌由其他卡牌消耗[gold]死契[/gold]：获得1点能量。")
{
    public override MegaCrit.Sts2.Core.Localization.LocString Description=>CurrentPowerDescriptions.Gift(this);
    protected override string SmartDescriptionLocKey=>Id.Entry+(IsMutable&&Amount>=2?".withDraw.smartDescription":".smartDescription");
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
    public override int DisplayAmount=>1;
}
public sealed class DeathTermsPower() : RonovaPower("死亡条款","你的回合首次消耗牌时，获得{Amount}点格挡，抽1张牌。")
{
    // Preserve each copy's normal/upgraded Block value using native instances.
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
}
public sealed class DecayStagnationPower() : RonovaPower("腐朽停滞","你的回合每次施加磨损时，额外施加{Amount}层磨损。") { }
public sealed class SealedLifePower() : RonovaPower("余命封存","回合结束时，保留至多{Amount}点能量至下回合。本场战斗首次保留时，下回合获得1张[gold]延死敕令[/gold]。")
{
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
}
public sealed class DeathNeverHappenedPower() : RonovaPower("死执形态","你施加的暂死额外持续1回合，期间敌人可以受到伤害。")
{
    public override MegaCrit.Sts2.Core.Localization.LocString Description=>CurrentPowerDescriptions.Form(this);
    protected override string SmartDescriptionLocKey=>Id.Entry+(IsMutable&&Amount>=2?".withContracts.smartDescription":".smartDescription");
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips=>base.ExtraHoverTips.Concat(IsMutable&&Amount>=2?CardReferences.FromText("死契、生契"):[]);
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
    public override int DisplayAmount=>1;
}
public sealed class RecurrenceLawPower() : RonovaPower("轮回法则","每层分别累计消耗张数（生契除外）。\n达到该层要求时，将1张[gold]生契[/gold]加入手牌。") { }
public sealed class RefuseDeathPower() : RonovaPower("不许死去","下回合开始前，首次受到致命伤害时剩1点生命，并将2张[gold]死契[/gold]加入弃牌堆。") { }
public sealed class NextAttackDoublePower() : RonovaPower("终末反转","本回合下一张攻击牌伤害提高{Amount}%。") { }
public sealed class RequiemPower() : RonovaPower("还魂诗","回合开始时，取回弃牌堆中的任意牌。")
{
    public override MegaCrit.Sts2.Core.Localization.LocString Description=>CurrentPowerDescriptions.Requiem(this);
    protected override string SmartDescriptionLocKey=>CurrentPowerDescriptions.SmartKey(this);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new CurrentStatusVar("Cards"),new CurrentStatusVar("Discounted")];
}
