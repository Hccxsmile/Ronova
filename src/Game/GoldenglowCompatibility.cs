using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;

namespace Ronova.Game;

// Enemy-attached Buoys pass their holder as both target and dealer. Identify
// only their two damage calls; leave native attribution and all other damage
// rules intact, including Buoys remaining after their creating player dies.
public static class GoldenglowCompatibility
{
    private sealed class Hit(Creature target,Creature dealer,ValueProp props)
    {
        public readonly Creature Target=target,Dealer=dealer;
        public readonly ValueProp Props=props;
        public bool Used;
    }
    private static readonly AsyncLocal<Hit?> pending=new();
    // ModifyDamage is synchronous. Each nested query installs its own frame,
    // so subsequent reactions/self damage cannot inherit the Buoy exemption.
    [ThreadStatic]private static Hit? active;
    private static Harmony? harmony;
    private static bool queryPatched;
    private static readonly object gate=new();
    private static readonly HashSet<MethodBase> sites=[];

    public static void Install(Harmony patcher)
    {
        if(harmony!=null)return;
        harmony=patcher;
        AppDomain.CurrentDomain.AssemblyLoad+=AssemblyLoaded;
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())TryPatch(assembly);
    }
    private static void AssemblyLoaded(object? sender,AssemblyLoadEventArgs args)=>TryPatch(args.LoadedAssembly);
    private static void TryPatch(Assembly assembly)
    {
        if(assembly.GetName().Name!="Goldenglow")return;
        lock(gate)
        {
            try
            {
                var orb=assembly.GetType("Goldenglow.Orb.BuoyOrb",false);
                if(orb==null)return;
                foreach(string name in new[]{"Passive","Evoke"})
                {
                    var state=orb.GetMethod(name)?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
                    var move=state?.GetMethod("MoveNext",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
                    if(move==null||sites.Contains(move))continue;
                    if(!queryPatched)
                    {
                        harmony!.Patch(AccessTools.Method(typeof(Hook),nameof(Hook.ModifyDamage)),
                            prefix:new HarmonyMethod(typeof(GoldenglowCompatibility),nameof(QueryPrefix)),
                            postfix:new HarmonyMethod(typeof(GoldenglowCompatibility),nameof(QueryPostfix)),
                            finalizer:new HarmonyMethod(typeof(GoldenglowCompatibility),nameof(QueryFinalizer)));
                        queryPatched=true;
                    }
                    harmony!.Patch(move,transpiler:new HarmonyMethod(typeof(GoldenglowCompatibility),nameof(Transpile)));
                    sites.Add(move);
                    ModEntry.Log.Info("Goldenglow compatibility: isolated Buoy "+name+" Wear calculation.");
                }
            }
            catch(Exception error)
            {
                // Optional/changed third-party code must not stop Ronova loading.
                ModEntry.Log.Info("Goldenglow compatibility not applied: "+error.GetType().Name+": "+error.Message);
            }
        }
    }
    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var matches=code.Where(i=>i.operand is MethodInfo method&&method.DeclaringType==typeof(CreatureCmd)&&
            method.Name=="Damage"&&method.GetParameters() is var p&&p.Length==5&&p[1].ParameterType==typeof(Creature)&&p[2].ParameterType==typeof(decimal)&&p[4].ParameterType==typeof(Creature)).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException("Unsupported Buoy damage call shape; expected one native damage call.");
        matches[0].opcode=OpCodes.Call;
        matches[0].operand=AccessTools.Method(typeof(GoldenglowCompatibility),nameof(BuoyDamage));
        return code;
    }
    private static async Task<IEnumerable<DamageResult>> BuoyDamage(PlayerChoiceContext choiceContext,Creature target,decimal amount,ValueProp props,Creature dealer)
    {
        var previous=pending.Value;
        pending.Value=new Hit(target,dealer,props);
        try{return await CreatureCmd.Damage(choiceContext,target,amount,props,dealer);}
        finally{pending.Value=previous;}
    }
    private static void QueryPrefix(Creature? target,Creature? dealer,ValueProp props,CardModel? cardSource,out Hit? __state)
    {
        __state=active;
        active=null;
        if(pending.Value is {Used:false} hit&&hit.Target==target&&hit.Dealer==dealer&&hit.Props==props&&cardSource==null)
        {
            hit.Used=true;
            active=hit;
        }
    }
    private static void QueryPostfix(Hit? __state)=>active=__state;
    private static Exception? QueryFinalizer(Exception? __exception,Hit? __state)
    {active=__state;return __exception;}
    public static bool IsBuoySelfDamage(Creature? target,Creature? dealer,ValueProp props,CardModel? cardSource)
        =>active is {} hit&&hit.Target==target&&hit.Dealer==dealer&&hit.Props==props&&target==dealer&&target?.IsMonster==true&&cardSource==null;
}
