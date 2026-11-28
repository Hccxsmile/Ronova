using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Modding;
using Ronova.Cards;

namespace Ronova.Game;

// Keep the existing rule implementation as one listener, even after the starter
// relic is traded away. This surrogate is never added to inventory or rewards.
// Other characters get the listener only in combats involving a Ronova card.
// Once activated it remains present for the whole combat, including after the
// last card is exhausted or a power card leaves the piles.
public static class RonovaRuleHooks
{
    private static readonly ConditionalWeakTable<Player,DeferAuthority> fallback=new();
    private sealed class Activation { public ICombatState? Combat; }
    private static readonly ConditionalWeakTable<Player,Activation> activations=new();
    private static readonly PileType[] combatPiles=[PileType.Hand,PileType.Draw,PileType.Discard,PileType.Exhaust,PileType.Play];

    private static bool NeedsBorrowedRules(Player player)
    {
        if(player.Creature.CombatState is not {} combat || player.PlayerCombatState is null)return false;
        var activation=activations.GetValue(player,_=>new());
        if(ReferenceEquals(activation.Combat,combat))return true;
        // Native combat powers and temporary-death appliers also recover the
        // listener after a reload, even if the source card is no longer in a pile.
        bool involved=combatPiles.Any(pile=>pile.GetPile(player).Cards.Any(card=>card is V0Card))
            ||player.Creature.Powers.Any(power=>power.GetType().Assembly==typeof(V0Card).Assembly && power.GetType().Namespace==typeof(DeferAuthority).Namespace)
            ||combat.Enemies.Any(enemy=>enemy.GetPower<TemporaryDeathPower>() is {} sleep &&
                DeathMechanics.SleepTurnOwner(combat,sleep.Applier?.Player??DeathMechanics.Enemy(enemy).Caster)==player);
        if(involved)activation.Combat=combat;
        return involved;
    }
    public static DeferAuthority? MissingRules(Player player)
    {
        if(!player.IsActiveForHooks||player.Relics.Any(r=>r is DeferAuthority&&!r.IsMelted))return null;
        if(player.Character is not RonovaCharacter&&!NeedsBorrowedRules(player))return null;
        return fallback.GetValue(player,p=>{var rules=(DeferAuthority)ModelDb.Relic<DeferAuthority>().ToMutable();rules.Owner=p;return rules;});
    }
    public static void Install()
    {
        ModHelper.SubscribeForCombatStateHooks("Ronova.IntrinsicRules",combat=>Listeners(combat.Players));
        // Run hooks delegate to combat subscribers when a child combat exists.
        // Only supply the run listener outside combat to avoid double settlement.
        ModHelper.SubscribeForRunStateHooks("Ronova.IntrinsicRules",run=>Listeners(run.Players.Where(p=>p.Creature.CombatState==null)));
    }
    public static IEnumerable<AbstractModel> Listeners(IEnumerable<Player> players)
    {
        foreach(var player in players)if(MissingRules(player) is {} rules)yield return rules;
    }
}
