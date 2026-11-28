using HarmonyLib;
using System.Diagnostics;
using MegaCrit.Sts2.Core.Combat;
namespace Ronova.Game;

// Observe only: never alter vanilla block removal or potion behavior.
[HarmonyPatch(typeof(Creature), nameof(Creature.Block), MethodType.Setter)]
internal static class BlockDiagnostics
{
    private static void Prefix(Creature __instance, int value)
    {
        if(Environment.GetEnvironmentVariable("RONOVA_DIAGNOSTICS")!="1")return;
        if(__instance.Player?.Character is not RonovaCharacter || value>=__instance.Block || !FinalMechanics.Live)return;
        var p=__instance.Player;
        var frames=new StackTrace().GetFrames()?.Skip(1).Take(10)
            .Select(f=>$"{f.GetMethod()?.DeclaringType?.Name}.{f.GetMethod()?.Name}");
        ModEntry.Log.Info($"RONOVA_BLOCK_LOSS before={__instance.Block} after={value} side={__instance.CombatState?.CurrentSide} turn={p.PlayerCombatState?.TurnNumber} debt={DeathMechanics.Player(p).Debt.Amount} path={string.Join('>',frames??[])}");
    }
}

[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Models.Powers.TemporaryDexterityPower), "AfterSideTurnEnd")]
internal static class SpeedPotionExpiryDiagnostics
{
    private static void Postfix(MegaCrit.Sts2.Core.Models.Powers.TemporaryDexterityPower __instance, ref Task __result)
    {
        if(Environment.GetEnvironmentVariable("RONOVA_DIAGNOSTICS")!="1")return;
        if(__instance is not MegaCrit.Sts2.Core.Models.Powers.SpeedPotionPower || __instance.Owner.Player?.Character is not RonovaCharacter)return;
        var owner=__instance.Owner;
        ModEntry.Log.Info($"SPEED_EXPIRY_TASK block={owner.Block} completed={__result.IsCompleted} side={owner.CombatState?.CurrentSide}");
        __result=Observe(__result,owner);
    }
    private static async Task Observe(Task task,Creature owner)
    {
        try{await task;}
        finally{ModEntry.Log.Info($"SPEED_EXPIRY_FINISHED block={owner.Block} side={owner.CombatState?.CurrentSide}");}
    }
    private static void Prefix(MegaCrit.Sts2.Core.Models.Powers.TemporaryDexterityPower __instance)
    {
        if(Environment.GetEnvironmentVariable("RONOVA_DIAGNOSTICS")!="1")return;
        if(__instance is MegaCrit.Sts2.Core.Models.Powers.SpeedPotionPower && __instance.Owner.Player?.Character is RonovaCharacter)
            ModEntry.Log.Info($"SPEED_EXPIRY_BEGIN block={__instance.Owner.Block} side={__instance.Owner.CombatState?.CurrentSide}");
    }
}
