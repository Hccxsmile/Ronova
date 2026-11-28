using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;

namespace Ronova.Game;

// Intrinsic character rule. Keep it outside the starter relic so replacing that
// relic cannot disable wear transfer. Hook.AfterDeath runs for lethal events;
// chaining goes through the same normal wear-application path.
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
internal static class RonovaInnateWearTransfer
{
    private static void Postfix(ICombatState combatState, Creature creature, bool wasRemovalPrevented, ref Task __result)
        => __result = ApplyAfterDeath(__result, combatState, creature, wasRemovalPrevented);

    private static async Task ApplyAfterDeath(Task original, ICombatState combatState, Creature creature, bool wasRemovalPrevented)
    {
        await original;
        if (wasRemovalPrevented || creature.IsPlayer || creature.Monster == null || !FinalMechanics.Live)
            return;

        var death=DeathMechanics.Enemy(creature);
        if(death.WearDeathTransferred)return;
        death.WearDeathTransferred=true;
        int remainingWear = DeathMechanics.Wear(creature);
        var fullTransfer=death.FullWearTransfer;
        if (remainingWear <= 0 && fullTransfer == null)
            return;

        // Enemy wear is shared. One death produces one transfer; a full-transfer
        // attack replaces the half transfer, rather than adding a copy per Ronova.
        var owners=combatState.Players.Where(p=>p.Character is RonovaCharacter&&p.Creature.IsAlive).ToArray();
        var owner=owners.FirstOrDefault(p=>p==fullTransfer?.Owner)
            ??owners.FirstOrDefault(p=>p.Creature==death.DeathDealer)
            ??owners.FirstOrDefault(); // Stable native player order for environmental/other-character kills.
        death.DeathDealer=null;
        if(owner!=null)
        {
            int transfer=fullTransfer?.Owner==owner ? fullTransfer.Amount
                : owner.Relics.Any(r=>r is DeferAuthorityEdict&&!r.IsMelted) ? remainingWear : remainingWear/2;
            if(transfer<=0)return;
            var target = combatState.Enemies
                .Where(e => e.IsAlive)
                .OrderByDescending(DeathMechanics.Wear)
                .FirstOrDefault();
            if (target == null)
                return;

            ModEntry.Log.Info($"InnateWearTransfer {creature.Name} -> {target.Name} amount={transfer}");
            await DeathMechanics.ApplyWear(new ThrowingPlayerChoiceContext(), target, transfer, owner, null);
        }
    }
}
