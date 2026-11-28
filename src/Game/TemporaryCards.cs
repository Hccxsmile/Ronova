using System.Runtime.CompilerServices;
namespace Ronova.Game;
public static class TemporaryCards
{
    private sealed class Marker { }
    private static readonly ConditionalWeakTable<CardModel,Marker> marked=new();
    // Official combat clones already disappear with combat. Explicit marker covers all Ronova-created copies.
    public static bool IsTemporary(CardModel card)=>card.IsClone||marked.TryGetValue(card,out _);
    public static bool CanRecord(CardModel card)=>!IsTemporary(card)&&card.Type is CardType.Attack or CardType.Skill;
    public static CardModel Create(CardModel source)
    {
        var copy=source.CreateClone();copy.EndOfTurnCleanup();copy.AddKeyword(CardKeyword.Ethereal);
        marked.GetValue(copy,_=>new());return copy;
    }
}
