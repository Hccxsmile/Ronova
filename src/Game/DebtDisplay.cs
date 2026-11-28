using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Powers;
namespace Ronova.Game;

// A projection of the ledger, never a source of damage or scheduling data.
public sealed class FateApproachesPower() : RonovaPower("死期将至","待结算伤害：{Amount}。结算时可用格挡抵挡。")
{
    public override PowerType Type=>PowerType.Debuff;
    public override PowerStackType StackType=>PowerStackType.Counter;
    public int LedgerTotal { get; set; }
    public override int DisplayAmount=>LedgerTotal;
}
public static class DebtDisplay
{
    public static void Sync(Player player)
    {
        int total=DeathMechanics.Player(player).Debt.Amount;
        RonovaPresentation.Mark("debt",player.Creature,total);
        var power=player.Creature.GetPower<FateApproachesPower>();
        if(total<=0){power?.RemoveInternal();return;}
        if(power==null)
        {
            power=(FateApproachesPower)ModelDb.Power<FateApproachesPower>().ToMutable();
            power.LedgerTotal=total;
            // UI-only projection: use model lifecycle/events without applying a gameplay debuff through Artifact.
            power.ApplyInternal(player.Creature,total,true);
        }
        else {power.LedgerTotal=total;power.SetAmount(total,true);}
    }
    [HarmonyPatch(typeof(PowerModel),nameof(PowerModel.SetAmount))]
    private static class KeepLedgerAmount
    {static void Prefix(PowerModel __instance,ref int amount){if(__instance is FateApproachesPower display)amount=display.LedgerTotal;}}
    [HarmonyPatch(typeof(PowerModel),nameof(PowerModel.RemoveInternal))]
    private static class KeepUnsettledDebtVisible
    {
        static void Postfix(PowerModel __instance)
        {if(__instance is FateApproachesPower&&__instance.Owner.Player is {} p&&FinalMechanics.Live&&DeathMechanics.Player(p).Debt.Amount>0)Sync(p);}
    }
}
