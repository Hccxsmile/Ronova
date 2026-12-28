using HarmonyLib;
using System.Reflection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Ronova.Cards;
namespace Ronova.Game;
public static class MechanicPatches
{
    public static void Install(Harmony harmony)
    {
        harmony.PatchAll(typeof(MechanicPatches).Assembly);
        InstallPowerFreezes(harmony);
    }
    public static void InstallPowerFreezes(Harmony harmony)
    {
        // Freeze complete turn callbacks, including custom duration fields, not just Weak/Vulnerable counters.
        var names=new HashSet<string>{"BeforeSideTurnStart","AfterSideTurnStart","AfterSideTurnStartLate","BeforeSideTurnEndVeryEarly","BeforeSideTurnEndEarly","BeforeSideTurnEnd","AfterSideTurnEnd","AfterSideTurnEndLate","AfterPlayerTurnStartEarly","AfterPlayerTurnStart","AfterPlayerTurnStartLate"};
        // Discrete reactions pause; stat modifiers and Apply/Remove lifecycle still
        // resolve incoming player effects normally (including Artifact consumption).
        var reactions=new HashSet<string>{
            "BeforeAttack","AfterAttack","BeforeCardPlayed","AfterCardPlayed","AfterCardPlayedLate",
            "AfterCardDiscarded","AfterCardDrawnEarly","AfterCardDrawn","AfterCardExhausted",
            "AfterCardGeneratedForCombat","AfterHandEmptied","AfterShuffle","AfterEnergySpent",
            "BeforeDamageReceived","AfterDamageReceived","AfterDamageReceivedLate","AfterDamageGiven","AfterCurrentHpChanged",
            "BeforeBlockGained","AfterBlockGained","AfterBlockBroken","AfterBlockCleared",
            "AfterPowerAmountChanged","BeforePotionUsed","AfterPotionUsed",
            "AfterOrbChanneled","AfterOrbEvoked","AfterStarsSpent","AfterStarsGained","AfterForge","AfterSummon"
        };
        names.UnionWith(reactions);
        var patched=new HashSet<MethodInfo>();
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;try{types=assembly.GetTypes();}catch(ReflectionTypeLoadException e){types=e.Types.OfType<Type>().ToArray();}
            foreach(var type in types.Where(t=>typeof(PowerModel).IsAssignableFrom(t)&&!t.IsAbstract))
                foreach(var method in type.GetMethods(BindingFlags.Instance|BindingFlags.Public).Where(m=>names.Contains(m.Name)&&m.ReturnType==typeof(Task)&&m.DeclaringType!=typeof(AbstractModel)))
                {
                    var declared=method.DeclaringType!.GetMethod(method.Name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly,null,method.GetParameters().Select(p=>p.ParameterType).ToArray(),null)!;
                    if(declared.GetMethodBody()!=null&&patched.Add(declared))harmony.Patch(declared,prefix:new HarmonyMethod(typeof(MechanicPatches),reactions.Contains(declared.Name)?nameof(FreezePowerResponse):nameof(FreezePowerTurn)));
                }
        }
    }
    public static bool FreezePowerTurn(PowerModel __instance,ref Task __result)
    {if(!DeathMechanics.Sleeping(__instance.Owner))return true;__result=Task.CompletedTask;return false;}
    private static readonly FieldInfo? powerInternalData=AccessTools.Field(typeof(PowerModel),"_internalData");
    private static readonly FieldInfo? curlPlayedCard=AccessTools.Field(AccessTools.Inner(typeof(MegaCrit.Sts2.Core.Models.Powers.CurlUpPower),"Data"),"playedCard");
    public static bool FreezePowerResponse(PowerModel __instance,MethodBase __originalMethod,ref Task __result)
    {
        if(!DeathMechanics.Sleeping(__instance.Owner))return true;
        // Curl Up records a hit before the card ends. Discard that pending card
        // when the reaction is skipped, so return cannot replay it or strand Curl Up.
        if(__instance is MegaCrit.Sts2.Core.Models.Powers.CurlUpPower&&__originalMethod.Name=="AfterCardPlayed"&&
            powerInternalData?.GetValue(__instance) is {} data)curlPlayedCard?.SetValue(data,null);
        __result=Task.CompletedTask;
        return false;
    }

    [HarmonyPatch(typeof(MonsterModel),nameof(MonsterModel.PerformMove))]
    private static class Move
    {
        static bool Prefix(MonsterModel __instance,ref Task __result)
        {
            var s=DeathMechanics.Enemy(__instance.Creature);
            if(DeathMechanics.Sleeping(__instance.Creature)||s.SkipAction){s.SkipAction=false;__result=Task.CompletedTask;return false;}
            s.PreserveMove=false;
            return true;
        }
        static void Postfix(MonsterModel __instance,ref Task __result)=>__result=Finish(__instance,__result);
        static async Task Finish(MonsterModel monster,Task task)
        {try{await task;}finally{if(monster.CombatState is {} c)foreach(var p in c.Players)DeathMechanics.Player(p).ActiveDeferredEnemies.Remove(monster.Creature);DeferredEdictPower.Sync(monster.Creature);}}
    }
    [HarmonyPatch(typeof(MonsterModel),nameof(MonsterModel.RollMove))]
    private static class Roll {static bool Prefix(MonsterModel __instance){var s=DeathMechanics.Enemy(__instance.Creature);return !DeathMechanics.Sleeping(__instance.Creature)&&!s.PreserveMove;}}
    [HarmonyPatch(typeof(MonsterModel),nameof(MonsterModel.SetMoveImmediate))]
    // Native death/revival phases use forceTransition even when the old move
    // cannot end. Freezing those transitions can strand a multi-phase boss.
    private static class ForceMove {static bool Prefix(MonsterModel __instance,bool forceTransition)=>forceTransition||!DeathMechanics.Sleeping(__instance.Creature);}
    [HarmonyPatch(typeof(PowerCmd),nameof(PowerCmd.TickDownDuration))]
    private static class Tick {static bool Prefix(PowerModel power,ref Task __result){if(!DeathMechanics.Sleeping(power.Owner))return true;__result=Task.CompletedTask;return false;}}
    [HarmonyPatch(typeof(PowerModel),nameof(PowerModel.SetAmount))]
    private static class CapWear {static void Prefix(PowerModel __instance,ref int amount){if(__instance is WearPower)amount=CombatRules.StoredWear(amount);}}
    // External power-amount hooks run after ApplyWear's input guard. Keep the
    // final offset safe before PowerCmd adds it to its native int counter.
    [HarmonyPatch(typeof(Hook),nameof(Hook.ModifyPowerAmountReceived))]
    private static class WearAmountBoundary
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(PowerModel canonicalPower,Creature target,ref decimal __result)
        {
            if(canonicalPower is WearPower)
                __result=Math.Clamp(__result,-DeathMechanics.Wear(target),CombatRules.MaximumStoredWear-DeathMechanics.Wear(target));
        }
    }
    [HarmonyPatch(typeof(Creature),nameof(Creature.LoseHpInternal))]
    private static class Invulnerable {static void Prefix(Creature __instance,ref decimal amount){if(DeathMechanics.SleepDamageBlocked(__instance))amount=0;}}
    [HarmonyPatch(typeof(Creature),nameof(Creature.DamageBlockInternal))]
    private static class PreserveBlock {static void Prefix(Creature __instance,ref decimal amount){if(DeathMechanics.SleepDamageBlocked(__instance))amount=0;}}
#if STS2_API1140
    private enum DeferredSettlementKind { Delay, Protect }
    private readonly record struct DeferredSettlement(Player Player,DeferredSettlementKind Kind,decimal Amount,bool ConsumeNextHit);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DamageResult,List<DeferredSettlement>> pendingDamageSettlements=new();

    [HarmonyPatch(typeof(CreatureCmd),nameof(CreatureCmd.GetDamageResultsPreview))]
    private static class DamagePreview
    {
        [ThreadStatic] internal static int Depth;
        static void Prefix()=>Depth++;
        static void Finalizer()=>Depth--;
    }
    // v0.115.0 calls CreatureCmd.GetDamageResults twice per real hit (once before
    // BeforeDamageReceived for VFX, then again for actual settlement). Keep
    // ModifyHpLost pure during GetDamageResults and commit side effects once in
    // ApplyDamageResults for the surviving DamageResults instance.
    [HarmonyPatch(typeof(CreatureCmd),"GetDamageResults")]
    private static class DamageCompute
    {
        [ThreadStatic] private static Stack<List<DeferredSettlement>?>? frames;
        internal static bool Active=>frames is { Count: > 0 };
        internal static void Record(DeferredSettlement settlement)
        {
            if(frames is not { Count: > 0 })return;
            var list=frames.Pop()??[];
            list.Add(settlement);
            frames.Push(list);
        }
        static void Prefix()=>(frames??=new()).Push(null);
        static void Postfix(DamageResults __result)
        {
            if(frames is not { Count: > 0 }||DamagePreview.Depth>0)return;
            var list=frames.Peek();
            if(list is not { Count: > 0 })return;
            var key=__result.original??__result.unblockedRedirect??__result.preBlockRedirect??__result.blockRedirect;
            if(key!=null)pendingDamageSettlements.AddOrUpdate(key,list);
        }
        static void Finalizer()
        {
            if(frames is { Count: > 0 })frames.Pop();
        }
    }
    [HarmonyPatch(typeof(CreatureCmd),"ApplyDamageResults")]
    private static class DamageCommit
    {
        static void Prefix(DamageResults results)
        {
            var key=results.original??results.unblockedRedirect??results.preBlockRedirect??results.blockRedirect;
            if(key==null||!pendingDamageSettlements.TryGetValue(key,out var list))return;
            pendingDamageSettlements.Remove(key);
            foreach(var item in list)
            {
                if(item.Kind==DeferredSettlementKind.Delay)
                {
                    if(item.ConsumeNextHit)FinalMechanics.State(item.Player).DelayNextHit=false;
                    FinalMechanics.Delay(item.Player,item.Amount);
                }
                else FinalMechanics.CommitProtection(item.Player);
            }
        }
    }
#endif
    [HarmonyPatch(typeof(Hook),nameof(Hook.ModifyHpLost))]
    private static class DeferLoss
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(Creature target,Creature? dealer,ValueProp props,HpLossHookPhase phases,ref decimal __result)
        {
#if STS2_API1140
            // The new native preview runs HP-loss hooks. Aiming must not create
            // deferred debt or spend the one-shot protection before the hit.
            if(DamagePreview.Depth>0)return;
#endif
            if(!phases.HasFlag(HpLossHookPhase.AfterOsty)||__result<=0||target.Player is not {} p)return;
            var state=DeathMechanics.Player(p);
            var final=FinalMechanics.State(p);
#if STS2_API1140
            if(DamageCompute.Active)
            {
                if(props.IsPoweredAttack()&&dealer!=null&&(state.ActiveDeferredEnemies.Contains(dealer)||final.DelayNextHit))
                {
                    DamageCompute.Record(new(p,DeferredSettlementKind.Delay,__result,!state.ActiveDeferredEnemies.Contains(dealer)));
                    __result=0;
                    return;
                }
                if(FinalMechanics.CanProtectDamage(p,__result))
                {
                    DamageCompute.Record(new(p,DeferredSettlementKind.Protect,0m,false));
                    __result=CombatRules.SurviveDamage(p.Creature.CurrentHp,__result);
                }
                return;
            }
#endif
            if(props.IsPoweredAttack()&&dealer!=null&&(state.ActiveDeferredEnemies.Contains(dealer)||final.DelayNextHit))
            {if(!state.ActiveDeferredEnemies.Contains(dealer))final.DelayNextHit=false;FinalMechanics.Delay(p,__result);__result=0;return;}
            __result=FinalMechanics.ProtectDamage(p,__result);
        }
    }
    [HarmonyPatch(typeof(CardModel),nameof(CardModel.IsValidTarget))]
    private static class RequiemTarget
    {
        static void Postfix(CardModel __instance,Creature? target,ref bool __result)
        {
            if(__instance is SoulReturns)__result&=target!=null&&DeathMechanics.ReturnProtected(target);
            if(__instance is ISleepApplying applying)
            {
                if(target!=null)
                {
                    __result&=(!DeathMechanics.Sleeping(target)||__instance is ReturnMoment)&&(!DeathMechanics.ReturnProtected(target)||__instance is GrantDeathAgain);
                }
            }
        }
    }
}
