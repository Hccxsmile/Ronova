using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace Ronova.Game;

// Only Ronova's explicitly named actor is routed away from the Spine API.
public static class RonovaVisualBridge
{
    public static void Style(Node? root, string clip, string effect, Vector2 focus)
    {
        var actor=root?.FindChild("RonovaActor",true,false);
        if(actor?.HasMethod("set_card_style")==true)actor.Call("set_card_style",clip,effect,focus);
    }
    public static void Impact(Node? root, float strength)
    {
        var actor=root?.FindChild("RonovaActor",true,false);
        if(actor?.HasMethod("confirm_impact")==true)actor.Call("confirm_impact",strength);
    }
    public static bool Play(Node? root, string action)
    {
        var actor = root?.FindChild("RonovaActor", true, false);
        if (actor is null || !actor.HasMethod("play_action")) return false;
        actor.Call("play_action", action);
        return true;
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class RonovaAnimationTriggerPatch
{
    private static void Postfix(NCreature __instance, string trigger) => RonovaVisualBridge.Play(__instance.Visuals, trigger);
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
internal static class RonovaDeathVisualPatch
{
    private static void Prefix(NCreature __instance)
    {
        if(RonovaVisualBridge.Play(__instance.Visuals,"Death"))RonovaPresentation.DeathCue();
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartReviveAnim))]
internal static class RonovaReviveVisualPatch
{
    private static void Postfix(NCreature __instance) => RonovaVisualBridge.Play(__instance.Visuals, "Revive");
}

[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter._Ready))]
internal static class RonovaMerchantReadyPatch
{
    private static bool Prefix(NMerchantCharacter __instance) => !RonovaVisualBridge.Play(__instance, "Idle");
}

[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
internal static class RonovaMerchantAnimationPatch
{
    private static bool Prefix(NMerchantCharacter __instance, string anim) => !RonovaVisualBridge.Play(__instance, anim);
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter._Ready))]
internal static class RonovaRestVisualPatch
{
    private static void Postfix(NRestSiteCharacter __instance)
    {
        if (__instance.Player is null || __instance.Player.Character is not RonovaCharacter) return;
        // BaseLib's NodeFactory.CopyControlProperties copies Hitbox.MouseFilter (Stop) onto the
        // auto-generated reticle, which sits after Hitbox in ControlRoot and therefore eats every
        // mouse event before Hitbox sees it. Restore the vanilla reticle filter (Ignore) so the
        // rest-site hover / MEND targeting chain can reach Hitbox.mouse_entered again.
        if (__instance.GetNodeOrNull<Control>("%SelectionReticle") is { } reticle)
            reticle.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var bubblePath in new[] { "%ThoughtBubbleLeft", "%ThoughtBubbleRight" })
            if (__instance.GetNodeOrNull<Control>(bubblePath) is { } bubble)
                bubble.MouseFilter = Control.MouseFilterEnum.Ignore;
        // Keep the vanilla UI anchors/reticle and selection behavior; replace only the figure.
        foreach (var child in __instance.GetChildren().OfType<CanvasItem>())
            if (child.GetClass().ToString() == "SpineSprite") child.Hide();
        if (__instance.FindChild("RonovaActor", true, false) != null) return;
        // Match the vanilla Ironclad's seated body size and seat contact in the actual room.
        // Ronova's tall crown and trailing skirt are outside the head-to-boot measurement.
        // Its character containers apply another 0.5 scale: a standalone actor preview
        // alone cannot establish the in-room size or the correct landing position.
        // ControlRoot includes BaseLib's reticle and both native thought anchors; FlipX
        // preserves its scale magnitude when mirroring the multiplayer seats.
        const float restSize = 2.50f;
        var seatOffset = new Vector2(0, 300 - 40 * restSize);
        var controlRoot = __instance.GetNode<Control>("ControlRoot");
        controlRoot.Position += seatOffset;
        controlRoot.Scale *= restSize;
        // Instantiate the raw actor, not the auto-converted merchant wrapper.
        var actor = GD.Load<PackedScene>("res://Ronova/scenes/actor.tscn").Instantiate<Sprite2D>();
        actor.Set("context", "rest");
        actor.Position = new Vector2(0,-110) * restSize + seatOffset;
        actor.Scale = new Vector2(.40f,.40f) * restSize;
        __instance.AddChild(actor);
        actor.Call("play_action", "Idle");
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.FlipX))]
internal static class RonovaRestFlipPatch
{
    private static void Postfix(NRestSiteCharacter __instance)
    {
        if (__instance.FindChild("RonovaActor",true,false) is Sprite2D actor) actor.FlipH = !actor.FlipH;
    }
}

[HarmonyPatch(typeof(NCardFlyShuffleVfx), nameof(NCardFlyShuffleVfx.Create))]
internal static class RonovaShuffleTrailPatch
{
    private static void Postfix(CardPile? startPile, CardPile? targetPile, NCardFlyShuffleVfx? __result)
    {
        try
        {
            if (__result == null) return;
            var isRonova = (startPile?.Cards.Any(c => c.Owner?.Character is RonovaCharacter) == true)
                || (targetPile?.Cards.Any(c => c.Owner?.Character is RonovaCharacter) == true);
            if (isRonova) __result.SetMeta("ronova_trail", true);
        }
        catch { }
    }
}

[HarmonyPatch(typeof(NCardTrailVfx), nameof(NCardTrailVfx.Create))]
internal static class RonovaCardTrailStylePatch
{
    private static Texture2D? featherTexture;
    private static bool featherLoaded;
    private static Gradient? bigSparkRamp;
    private static Gradient? littleSparkRamp;

    private static void EnsureResources()
    {
        if (!featherLoaded)
        {
            featherLoaded = true;
            const string path = "res://Ronova/images/vfx/ronova_trail_feather.png";
            if (ResourceLoader.Exists(path))
                featherTexture = ResourceLoader.Load<Texture2D>(path);
        }
        bigSparkRamp ??= new Gradient
        {
            Offsets = [0f, 0.55f, 0.85f, 1f],
            Colors =
            [
                new Color(0.88f, 0.09f, 0.22f, 0.95f),
                new Color(0.68f, 0.06f, 0.16f, 0.55f),
                new Color(0.48f, 0.04f, 0.12f, 0.30f),
                new Color(0.32f, 0.02f, 0.08f, 0f)
            ]
        };
        littleSparkRamp ??= new Gradient
        {
            Offsets = [0f, 0.45f, 1f],
            Colors =
            [
                new Color(1.0f, 0.86f, 0.80f, 0.95f),
                new Color(0.88f, 0.09f, 0.22f, 0.65f),
                new Color(0.48f, 0.04f, 0.12f, 0f)
            ]
        };
    }

    private static void Postfix(Control? card, NCardTrailVfx? __result)
    {
        try
        {
            if (__result == null || card == null) return;
            var isRonova = (card is NCard nc && nc.Model?.Owner?.Character is RonovaCharacter)
                || card.HasMeta("ronova_trail");
            if (!isRonova) return;

            EnsureResources();
            if (__result.GetNodeOrNull<Line2D>("Trails/OuterTrail") is { } outer)
                outer.Modulate = new Color(0.88f, 0.09f, 0.22f, 0.78f);
            if (__result.GetNodeOrNull<Line2D>("Trails/InnerTrail") is { } inner)
                inner.Modulate = new Color(0.95f, 0.91f, 0.87f, 0.62f);
            if (__result.GetNodeOrNull<CpuParticles2D>("Sprites/BigSparks") is { } big)
            {
                big.Amount = 28;
                if (featherTexture != null) big.Texture = featherTexture;
                big.ScaleAmountMin = 0.28f;
                big.ScaleAmountMax = 0.60f;
                big.ColorRamp = bigSparkRamp;
            }
            if (__result.GetNodeOrNull<CpuParticles2D>("Sprites/LittleSparks") is { } little)
            {
                little.Amount = 28;
                little.ColorRamp = littleSparkRamp;
            }
            if (__result.GetNodeOrNull<Sprite2D>("Sprites/Sprite2D2") is { } s2)
                s2.Modulate = new Color(0.88f, 0.09f, 0.22f, 0.72f);
            if (__result.GetNodeOrNull<Sprite2D>("Sprites/Sprite2D3") is { } s3)
                s3.Modulate = new Color(0.95f, 0.91f, 0.87f, 0.45f);
        }
        catch { }
    }
}
