using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
namespace Ronova.Game;

/// <summary>
/// New mechanics of this character, declared the same way BaseLib declares its own keywords.
/// Each entry needs RONOVA-&lt;NAME&gt;.title / .description in localization/&lt;lang&gt;/card_keywords.json;
/// BaseLib appends the description to any card that carries the keyword.
/// </summary>
public static class RonovaKeywords
{
    // Explicit native hover tips also work when the loader's implementation
    // assembly is not included in BaseLib's custom enum discovery.
    public static IEnumerable<IHoverTip> FromText(string text)
    {
        foreach(var (word,key) in new[]{("磨损","WEAR"),("暂死","TEMPORARY_DEATH"),("死债","DEAD_DEBT"),("余朽转移","LEFTOVER_TRANSFER")})
            if(text.Contains(word))
                yield return new HoverTip(new LocString("card_keywords",$"RONOVA-{key}.title"),new LocString("card_keywords",$"RONOVA-{key}.description"));
    }

    // [CustomEnum] registers the mechanic so it can be hovered wherever the word appears in a card
    // description. KeywordProperties is deliberately NOT used: it appended the bare keyword as an extra
    // trailing line on every card that merely mentioned the mechanic, which read as noise.
    [CustomEnum("TEMPORARY_DEATH")]
    public static CardKeyword TemporaryDeath;
    [CustomEnum("WEAR")]
    public static CardKeyword Wear;
    [CustomEnum("DEATH_CONTRACT")]
    public static CardKeyword DeathContract;
    [CustomEnum("LIFE_CONTRACT")]
    public static CardKeyword LifeContract;
    [CustomEnum("DEAD_DEBT")]
    public static CardKeyword DeadDebt;
    [CustomEnum("LEFTOVER_TRANSFER")]
    public static CardKeyword LeftoverTransfer;
}
