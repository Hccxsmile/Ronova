using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
namespace Ronova.Game;

// Explicit environment opt-in for developer launch probes. No run is embarked or saved.
internal static class CompatibilityProbe
{
    private static IEnumerable<Node> Descendants(Node node)
    {
        foreach(var child in node.GetChildren()) { yield return child; foreach(var sub in Descendants(child)) yield return sub; }
    }
    public static void Start(NMainMenu menu)
    {
        if(System.Environment.GetEnvironmentVariable("RONOVA_VISUAL_PROBE") != "1") return;
        // Keep optional diagnostic references outside normal menu JIT compilation.
        // A changed optional probe API must never abort NMainMenu._Ready.
        try{_=Run(menu);}catch(Exception e){ModEntry.Log.Error("COMPAT_PROBE_FAILED "+e);}
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static async Task Run(NMainMenu menu)
    {
        Node2D? container=null;
        try
        {
            await menu.ToSignal(menu.GetTree().CreateTimer(8),SceneTreeTimer.SignalName.Timeout);
            foreach(var type in new[]{typeof(WearPower),typeof(TemporaryDeathPower),typeof(DeathHasNotComePower),typeof(DeferAuthority)})
            {
                string hook=type==typeof(TemporaryDeathPower)?"ModifyDamageCap":"ModifyDamageMultiplicative";
                var method=type.GetMethod(hook)!;
                if(method.GetBaseDefinition().DeclaringType!=typeof(AbstractModel)) throw new Exception(type.Name+" has no host virtual slot");
            }
            ModEntry.Log.Info("COMPAT_VIRTUAL_SLOTS_PASS 4 damage modifiers");
            var screen=menu.SubmenuStack.GetSubmenuType<NCharacterSelectScreen>();
            screen.InitializeSingleplayer(); menu.SubmenuStack.Push(screen);
            var button=Descendants(screen).OfType<NCharacterSelectButton>().Single(b=>b.Character is RonovaCharacter);
#if STS2_API1130
            screen.SelectCharacter(button);
#else
            screen.SelectCharacter(button,ModelDb.Character<RonovaCharacter>());
#endif
            ModEntry.Log.Info("COMPAT_CHARACTER_SELECT_PASS Ronova");
            container=new Node2D {Name="RonovaCompatibilityProbe",Position=new Vector2(-5000,-5000)};
            menu.AddChild(container);
            var player=Player.CreateForNewRun<RonovaCharacter>(UnlockState.all,1);
            _=RunState.CreateForTest([player],seed:"RONOVAVISUAL");
            var visuals=player.Creature.CreateVisuals() ?? throw new Exception("Combat visual factory returned null"); container.AddChild(visuals);
            var merchant=GD.Load<PackedScene>(player.Character.MerchantAnimPath).Instantiate();container.AddChild(merchant);
            var rest=NRestSiteCharacter.Create(player,0) ?? throw new Exception("Rest character factory returned null");container.AddChild(rest);
            await menu.ToSignal(menu.GetTree().CreateTimer(.6),SceneTreeTimer.SignalName.Timeout);
            if(rest.FindChild("RonovaActor",true,false) is not {} restActor || restActor.Get("action").AsString()!="Rest") throw new Exception("Rest renderer/pose missing");
            if(merchant.FindChild("RonovaActor",true,false) is not {} merchantActor || merchantActor.Get("animation_names").AsGodotDictionary().Count!=11) throw new Exception("Merchant eleven-action actor missing");
            if(visuals.FindChild("RonovaActor",true,false) is not {} combatActor || combatActor.Get("animation_names").AsGodotDictionary().Count!=11) throw new Exception("Combat eleven-action actor missing");
            if(rest.GetNodeOrNull<Node>("%SelectionReticle")==null) throw new Exception("Rest reticle missing");
            ModEntry.Log.Info("COMPAT_3D_COMBAT_MERCHANT_REST_PASS eleven actions, Rest pose, reticle");
            foreach(var action in new[]{"Attack","Cast","Hit","Death","Revive"}) RonovaVisualBridge.Play(visuals,action);
            var stage=new Node2D();stage.SetScript(GD.Load<Script>("res://Ronova/scenes/ronova_stage.gd"));container.AddChild(stage);
            foreach(var kind in new[]{"slash","cast","shield","sleep","wake","verdict","landing"})stage.Call("emit_fx",kind,Vector2.Zero,new Vector2(200,0),1,1);
            await menu.ToSignal(menu.GetTree().CreateTimer(1.6),SceneTreeTimer.SignalName.Timeout);
            if(stage.Get("effects").AsGodotArray().Count!=0) throw new Exception("VFX did not expire");
            ModEntry.Log.Info("COMPAT_VFX_LIFETIME_PASS");
            var tiger=ModelDb.AllCards.FirstOrDefault(c=>c.GetType().Name=="TigerDescent");
            ModEntry.Log.Info("COMPAT_TIGER_REGISTRATION "+(tiger!=null?"PASS":"MISSING"));
            if(tiger!=null)
            {
                var power=tiger.GetType().Assembly.GetTypes().Single(t=>t.Name=="TigerDescentPower");
                if(power.GetMethod("AfterOrbChanneled")!.GetBaseDefinition().DeclaringType!=typeof(AbstractModel))throw new Exception("Tiger orb hook slot missing");
                var upgraded=tiger.ToMutable();upgraded.UpgradeInternal();upgraded.FinalizeUpgradeInternal();
                if(upgraded.EnergyCost.GetWithModifiers(MegaCrit.Sts2.Core.Entities.Cards.CostModifiers.None)!=0)throw new Exception("Tiger upgrade cost mismatch");
                ModEntry.Log.Info("COMPAT_TIGER_ORB_HOOK_AND_UPGRADE_PASS");
            }
            ModEntry.Log.Info("COMPAT_PROBE_COMPLETE no battle or save started");
        }
        catch(Exception e){ModEntry.Log.Error("COMPAT_PROBE_FAILED "+e);}
        finally
        {
            if(GodotObject.IsInstanceValid(container))container!.QueueFree();
            if(System.Environment.GetEnvironmentVariable("RONOVA_PROBE_QUIT")=="1")menu.GetTree().Quit();
        }
    }
}
