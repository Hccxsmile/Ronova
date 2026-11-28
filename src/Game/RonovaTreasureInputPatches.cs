using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;

namespace Ronova.Game;

// Vanilla hides the mouse because a long pointing arm replaces it. Keep a precise
// pointer for the local Ronova player; CursorManager still respects controller mode.
[HarmonyPatch(typeof(NHandImageCollection), "UpdateHandVisibility")]
internal static class RonovaTreasureCursorPatch
{
    private static void Postfix(NHandImageCollection __instance)
    {
        if (LocalContext.NetId is not { } localId) return;
        if (__instance.GetHand(localId)?.Player.Character is not RonovaCharacter) return;
        NGame.Instance?.CursorManager.SetCursorShown(true);
    }
}