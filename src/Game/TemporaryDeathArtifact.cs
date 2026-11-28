using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Ronova.Game;

// Keep Temporary Death a visible debuff and use the ordinary PowerCmd path.
// Only Artifact's own rejection is bypassed; all other native/mod hooks still run.
[HarmonyPatch(typeof(ArtifactPower), nameof(ArtifactPower.TryModifyPowerAmountReceived))]
internal static class TemporaryDeathArtifact
{
    internal static bool Prefix(PowerModel canonicalPower, decimal amount,
        ref decimal modifiedAmount, ref bool __result)
    {
        if (canonicalPower is not TemporaryDeathPower) return true;
        modifiedAmount = amount;
        __result = false;
        return false;
    }
}
