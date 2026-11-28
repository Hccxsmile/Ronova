using Godot;
using HarmonyLib;
namespace Ronova.Game;

// Both API snapshots ask for compressed_atlas paths, while the installed game's PCK
// exposes the same official art under compressed/card_template. Do not ship copied art
// or replace NCard: use a fallback only if the native path is genuinely absent.
internal static class AncientVisualCompatibility
{
    internal static string BorderPath="res://images/atlases/compressed_atlas.sprites/ancient_card_border.png.tres";
    internal static string TextPath(CardType type)=>$"res://images/atlases/compressed_atlas.sprites/ancient_text_bg_{type.ToString().ToLowerInvariant()}.png.tres";
    internal static string Resolve(string native,string fallback,Func<string,bool> exists)
        =>!exists(native)&&exists(fallback)?fallback:native;
    private static bool UseFallback(CardModel card,string native,string fallback,ref Texture2D result)
    {
        if(card is not Ronova.Cards.V0Card||card.Rarity!=CardRarity.Ancient)return true;
        string path=Resolve(native,fallback,p=>ResourceLoader.Exists(p));
        if(path==native)return true;
        result=ResourceLoader.Load<Texture2D>(path);return false;
    }
    [HarmonyPatch(typeof(CardModel),nameof(CardModel.AncientBorder),MethodType.Getter)]
    private static class Border
    {
        private static bool Prefix(CardModel __instance,ref Texture2D __result)
            =>UseFallback(__instance,BorderPath,"res://images/atlases/compressed.sprites/card_template/ancient_card_border.tres",ref __result);
    }
    [HarmonyPatch(typeof(CardModel),nameof(CardModel.AncientTextBg),MethodType.Getter)]
    private static class TextBackground
    {
        private static bool Prefix(CardModel __instance,ref Texture2D __result)
            =>UseFallback(__instance,TextPath(__instance.Type),$"res://images/atlases/compressed.sprites/card_template/ancient_card_text_bg_{__instance.Type.ToString().ToLowerInvariant()}.tres",ref __result);
    }
}
