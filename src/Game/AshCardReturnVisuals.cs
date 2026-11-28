using Godot;
using HarmonyLib;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
namespace Ronova.Game;

// Native Power fly VFX asynchronously shrinks and frees its card node. A card
// returning to Hand must keep a separate node from that visual-only lifetime.
internal static class AshCardReturnVisuals
{
    private static readonly ConditionalWeakTable<CardModel,WeakReference<NCard>> hiddenCards=new();
    private static bool logged;
    internal static bool NeedsSeparateFly(CardModel card,bool isTableCard)=>isTableCard&&card.IsMutable&&card.Type==CardType.Power&&
        card.Owner?.Creature.Powers.OfType<DecayedShelterPower>().Any(power=>power.Returns(card))==true;
    internal static void IsolateFly(ref NCard card)
    {
        try
        {
            if(!GodotObject.IsInstanceValid(card)||card.Model is not {} model)return;
            var room=NCombatRoom.Instance;
            if(!GodotObject.IsInstanceValid(room))return;
            if(!NeedsSeparateFly(model,NCard.FindOnTable(model,PileType.Play)==card))return;
            var copy=NCard.Create(model);
            if(copy==null)return;
            room!.CombatVfxContainer.AddChild(copy);
            copy.GlobalPosition=card.GlobalPosition;copy.Scale=card.Scale;copy.Rotation=card.Rotation;
            copy.Visibility=card.Visibility;
            copy.UpdateVisuals(PileType.Play,CardPreviewMode.Normal);
            hiddenCards.Remove(model);hiddenCards.Add(model,new WeakReference<NCard>(card));
            card.Hide();
            card=copy;
        }
        catch(Exception e)
        {
            if(!logged){logged=true;ModEntry.Log.Warn("Ash Recovery fly isolation: "+e);}
        }
    }
    internal static void Restore(CardModel model)
    {
        if(!hiddenCards.TryGetValue(model,out var reference))return;
        hiddenCards.Remove(model);
        if(reference.TryGetTarget(out var card)&&GodotObject.IsInstanceValid(card)&&card.Model==model)card.Show();
    }
}
[HarmonyPatch(typeof(NCardFlyPowerVfx),nameof(NCardFlyPowerVfx.Create))]
internal static class AshCardPowerFlyPatch
{
    private static void Prefix(ref NCard card)=>AshCardReturnVisuals.IsolateFly(ref card);
}
