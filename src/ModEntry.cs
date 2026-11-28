using MegaCrit.Sts2.Core.Modding;
namespace Ronova;
[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static readonly MegaCrit.Sts2.Core.Logging.Logger Log = new("Ronova", MegaCrit.Sts2.Core.Logging.LogType.Generic);
    public static void Initialize()
    {
        MechanicPatches.Install(new HarmonyLib.Harmony("Ronova.V0.DeathMechanics"));
        RonovaRuleHooks.Install();
        GoldenglowCompatibility.Install(new HarmonyLib.Harmony("Ronova.Compatibility.Goldenglow"));
        Log.Info("Ronova 0.13.101: lavender Death Contract text and live Temporary Death duration previews; supports 1071/1110/1130 APIs.");
    }
}







