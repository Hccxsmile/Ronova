using MegaCrit.Sts2.Core.HoverTips;
using Ronova.Cards;
namespace Ronova.Game;

// Use native card previews for named cards, rather than custom keyword explanations.
public static class CardReferences
{
    public static IEnumerable<IHoverTip> FromText(string text,CardModel? self=null)
    {
        // Terminal Form names the contracts only in its upgrade-only paragraph.
        // The native side previews must follow the visible card text as well.
        bool showContracts=self is not DeathNeverHappened||self.IsUpgraded;
        if(showContracts&&text.Contains("死契")&&self is not DeathContract)yield return HoverTipFactory.FromCard<DeathContract>();
        if(showContracts&&text.Contains("生契")&&self is not LifeContract)
        {
            if(self is TransformContracts&&self.IsUpgraded)
            {
                var preview=ModelDb.Card<LifeContract>().ToMutable();
                preview.UpgradeInternal();preview.FinalizeUpgradeInternal();
                yield return HoverTipFactory.FromCard(preview);
            }
            else yield return HoverTipFactory.FromCard<LifeContract>();
        }
        if(text.Contains("延死敕令")&&self is not DelayEdict)yield return HoverTipFactory.FromCard<DelayEdict>();
        if(text.Contains("暂亡敕令")&&self is not TemporaryDeathEdict)yield return HoverTipFactory.FromCard<TemporaryDeathEdict>();
        if(text.Contains("终亡敕令")&&self is not TerminalDeathEdict)yield return HoverTipFactory.FromCard<TerminalDeathEdict>();
    }
}
