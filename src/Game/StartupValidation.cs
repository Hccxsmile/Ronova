using HarmonyLib;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using Ronova.Cards;
namespace Ronova.Game;
[HarmonyPatch(typeof(NMainMenu),"_Ready")]
public static class StartupValidation
{
    static void Postfix(NMainMenu __instance)
    {
        // Full card upgrade/description audits run in the release tool. Avoid
        // rebuilding every preview on each menu visit in a normal player's game.
        if(Environment.GetEnvironmentVariable("RONOVA_DIAGNOSTICS")!="1"&&Environment.GetEnvironmentVariable("RONOVA_VISUAL_PROBE")!="1")
            return;
        try { RunDiagnostics(); }
        catch(Exception e) { ModEntry.Log.Error("V0_MODEL_CHECK FAILED: "+e); }
        CompatibilityProbe.Start(__instance);
    }

    // An optional API reference must not be JIT-bound on the normal menu path.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunDiagnostics()
    {
        static string Snapshot(CardModel card)
        {
            var parts=new List<string>();
            parts.Add("cost="+card.EnergyCost.GetWithModifiers(MegaCrit.Sts2.Core.Entities.Cards.CostModifiers.None));
            parts.Add("description="+card.GetDescriptionForPile(PileType.None));
            foreach(var v in card.DynamicVars.Values.OrderBy(v=>v.Name))parts.Add($"{v.Name}={v.BaseValue}");
            parts.Add("kw="+string.Join("+",card.Keywords.OrderBy(k=>k.ToString())));
            return string.Join("|",parts);
        }
        var asm=typeof(V0Card).Assembly;
        var types=asm.GetTypes().Where(t=>!t.IsAbstract&&typeof(V0Card).IsAssignableFrom(t)).ToArray();
        int upgraded=0;
        // Do NOT Activator.CreateInstance: a CardModel registers itself in ModelDb from its constructor, so a
        // second instance throws DuplicateModelException. Validate the already-registered canonical models instead.
        var registered=ModelDb.AllCards.Where(c=>c.GetType().Assembly==asm).ToArray();
        foreach(var card in registered)
        {
            var copy=card.ToMutable();
            if(copy.MaxUpgradeLevel>0){copy.UpgradeInternal();copy.FinalizeUpgradeInternal();if(!copy.IsUpgraded)throw new Exception(copy.GetType().Name);upgraded++;}
        }
        // 94 个类型含 5 张退池旧ID；两张Ancient均按原版规则注册以供图鉴查看。
        // 终亡敕令由牙齿映射排除魔典来源；不死诅咒供DustyTome获取；80张奖励牌另含7张基础/状态/衍生牌。
        // registered 是实际进池数。注意：不能靠删 [Pool] 排除——框架启动会实例化所有
        // CardModel 子类，CustomCardModel 默认 autoAdd=true 会调 AddModel 并要求 [Pool]。
        if(types.Length!=94||registered.Length!=89||registered.Count(c=>c.Rarity!=CardRarity.Ancient)!=87||upgraded!=86)throw new Exception($"Unexpected card counts {types.Length}/{registered.Length}/{upgraded}");
        ModEntry.Log.Info($"V0_MODEL_CHECK PASS: {types.Length} types, {registered.Length} registered, {upgraded} upgrades, starter deck={ModelDb.Character<RonovaCharacter>().StartingDeck.Count()}");
        // Art resolution check: report exactly what the game can and cannot load.
        int artOk=0,artBad=0;
        foreach(var c in registered)
        {
            if(Godot.ResourceLoader.Exists(c.PortraitPath))artOk++;
            else {artBad++;if(artBad<=5)ModEntry.Log.Info($"V0_ART_MISSING {c.GetType().Name} -> {c.PortraitPath}");}
        }
        var sample=registered.OfType<V0Card>().FirstOrDefault(c=>c.GetType().Name=="ErodeLife");
        if(sample!=null)ModEntry.Log.Info($"V0_ART_DEBUG small={sample.PortraitPath} big={sample.CustomPortraitPath} beta={sample.BetaPortraitPath} hasPortrait={sample.HasPortrait}");
        ModEntry.Log.Info($"V0_ART_CHECK ok={artOk} bad={artBad}");
        // Upgrade audit: upgrade a mutable copy and report every card whose numbers do not move,
        // which is what a player perceives as "this upgrade does nothing".
        var dead=new List<string>();
        foreach(var card in registered)
        {
            var copy=card.ToMutable();
            var before=Snapshot(copy);
            if(copy.MaxUpgradeLevel<=0){continue;}
            copy.UpgradeInternal();
            copy.FinalizeUpgradeInternal();
            var after=Snapshot(copy);
            if(before==after)dead.Add($"{copy.GetType().Name}(cost {before})");
        }
        ModEntry.Log.Info($"V0_UPGRADE_CHECK unchanged={dead.Count}: {string.Join(", ",dead)}");
    }
}
