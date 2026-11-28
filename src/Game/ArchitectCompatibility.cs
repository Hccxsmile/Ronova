using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Models.Events;

namespace Ronova.Game;

// Both native versions offer Proceed when no dialogue exists, but WinRun still
// reads Dialogue.EndAttackers. Preserve their distinct native ending pipelines.
[HarmonyPatch(typeof(TheArchitect), "WinRun")]
internal static class RonovaArchitectCompatibility
{
    internal static AncientDialogue? EnsureDialogue(CharacterModel? character, AncientDialogue? dialogue)
    {
        if (dialogue is not null || character is not RonovaCharacter) return dialogue;
        // Created only on Proceed, after the dialogue UI has finished. No text,
        // localization lookup, attack, score, save or reward is fabricated here.
        return new AncientDialogue("")
        {
            StartAttackers = ArchitectAttackers.None,
            EndAttackers = ArchitectAttackers.None
        };
    }

    private static void Prefix(TheArchitect __instance, ref AncientDialogue? ____dialogue)
        => ____dialogue = EnsureDialogue(__instance.Owner?.Character, ____dialogue);
}
