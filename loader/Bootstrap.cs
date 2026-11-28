using System.Reflection;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Logging;
namespace Ronova.Loader;

// Host-shape detection avoids a fragile branch-name/version-string heuristic.
[ModInitializer(nameof(Initialize))]
public static class Bootstrap
{
    private static Assembly? implementation;
    private static bool initialized;
    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        var model = typeof(ModManager).Assembly.GetType("MegaCrit.Sts2.Core.Models.AbstractModel", true)!;
        var damageHook = model.GetMethods().Single(m => m.Name == "ModifyDamageMultiplicative");
        var arity = damageHook.GetParameters().Length;
        var deathArity=model.GetMethods().Single(m=>m.Name=="AfterDeath").GetParameters().Length;
        string target = (arity,deathArity) switch { (5,4) => "1071", (6,4) => "1110", (6,5) => "1130", _ => throw new NotSupportedException($"Ronova: unknown damage/death API ({arity}/{deathArity} parameters)") };
        using var data = typeof(Bootstrap).Assembly.GetManifestResourceStream("Ronova.Api" + target)
            ?? throw new InvalidDataException("Ronova: missing embedded API implementation " + target);
        implementation = (AssemblyLoadContext.GetLoadContext(typeof(Bootstrap).Assembly) ?? AssemblyLoadContext.Default).LoadFromStream(data);
        // Stable exposes one assembly per Mod; Beta exposes an association API.
        var associate = typeof(ModManager).GetMethod("AssociateAssemblyWithMod", BindingFlags.Public | BindingFlags.Static);
        if (associate != null) associate.Invoke(null, ["Ronova", implementation]);
        else ModManager.OnModDetected += AssociateStable;
        implementation.GetType("Ronova.ModEntry", true)!.GetMethod("Initialize")!.Invoke(null, null);
        Log.Info($"[Ronova.Loader] selected API {target}; damage virtual slot={arity}");
    }
    private static void AssociateStable(Mod mod)
    {
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var manifest = mod.GetType().GetField("manifest", flags)?.GetValue(mod);
        if (manifest?.GetType().GetField("id", flags)?.GetValue(manifest) as string != "Ronova") return;
        var assemblyField = mod.GetType().GetField("assembly", flags)
            ?? throw new MissingFieldException("Ronova: Stable Mod.assembly is unavailable");
        assemblyField.SetValue(mod, implementation);
        ModManager.OnModDetected -= AssociateStable;
        Log.Info("[Ronova.Loader] Stable model discovery associated with selected implementation");
    }
}
