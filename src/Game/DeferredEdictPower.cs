using MegaCrit.Sts2.Core.Entities.Powers;
namespace Ronova.Game;

// Display projection only; the existing per-player sets own the effect.
public sealed class DeferredEdictPower() : RonovaPower("延死", "下次攻击行动（含连击）对出牌者的未格挡伤害，改在出牌者的下回合结束时结算。\n结算时可用格挡抵挡，不算攻击。行动结束后移除此标记；战斗结束时清除未结算伤害。")
{
    public override PowerType Type => PowerType.Debuff;
    public static void Sync(Creature target)
    {
        bool pending = target.CombatState?.Players.Any(p =>
            DeathMechanics.Player(p).DeferredEnemies.Contains(target) ||
            DeathMechanics.Player(p).ActiveDeferredEnemies.Contains(target)) == true;
        var power = target.GetPower<DeferredEdictPower>();
        RonovaPresentation.Mark("delay",target,pending?1:0);
        if (!pending) { power?.RemoveInternal(); return; }
        if (power is null)
            ((DeferredEdictPower)ModelDb.Power<DeferredEdictPower>().ToMutable()).ApplyInternal(target, 1, true);
    }
}

