using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;
using Ronova.Cards;
namespace Ronova.Game;

// BaseLib's ITranscendenceCard extends the native map. Native creation/upgrade/enchantment/transform remain intact.
[HarmonyPatch(typeof(ArchaicTooth),"GetTranscendenceStarterCard")]
internal static class RonovaAncientToothCandidate
{
    static bool Prefix(Player player,ref CardModel? __result)
    {
        if(player.Character is not RonovaCharacter)return true;
        __result=player.Deck.Cards.OfType<TemporaryDeathEdict>().FirstOrDefault();
        return false;
    }
}

public sealed record TerminalEdictReturn(CardModel Source,int MinimumWear,int Weak,int Vulnerable);
