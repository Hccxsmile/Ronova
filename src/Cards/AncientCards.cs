using MegaCrit.Sts2.Core.Models.Powers;
namespace Ronova.Cards;

// Only Archaic Tooth generates this model; native Ancient rarity supplies the full official appearance.
[Pool(typeof(RonovaCardPool))]
public sealed class TerminalDeathEdict() : V0Card(0,CardType.Skill,CardRarity.Ancient,TargetType.AnyEnemy,"终亡敕令","使目标[red]暂死[/red]{SleepTurns}回合。\n归来时：[gold]磨损[/gold]提高至至少{Minimum:diff()}层，施加{Weak:diff()}层虚弱和{Vulnerable:diff()}层易伤，抽2张牌。"),ISleepApplying
{
    public override IEnumerable<CardKeyword> CanonicalKeywords=>base.CanonicalKeywords.Concat([CardKeyword.Exhaust]);
    protected override IEnumerable<DynamicVar> CanonicalVars=>[new DynamicVar("Minimum",30),new DynamicVar("Weak",2),new DynamicVar("Vulnerable",2)];
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        if(!await DeathMechanics.Sleep(ctx,play.Target!,this))return;
        DeathMechanics.Enemy(play.Target!).TerminalEdict=new(this,(int)V("Minimum"),(int)V("Weak"),(int)V("Vulnerable"));
    }
    protected override void OnUpgrade(){Up("Minimum",5);Up("Weak",1);Up("Vulnerable",1);}
    public static async Task SettleReturn(PlayerChoiceContext ctx,Creature target,TerminalEdictReturn reward)
    {
        var source=reward.Source;
        if(!source.Owner.Creature.IsAlive||!FinalMechanics.Live)return;
        int increase=CombatRules.MinimumWearIncrease(DeathMechanics.Wear(target),reward.MinimumWear);
        if(target.IsAlive&&increase>0)await DeathMechanics.ApplyWear(ctx,target,increase,source.Owner,source,includeCardBonus:false);
        if(target.IsAlive&&FinalMechanics.Live)await PowerCmd.Apply<WeakPower>(ctx,target,reward.Weak,source.Owner.Creature,source);
        if(target.IsAlive&&FinalMechanics.Live)await PowerCmd.Apply<VulnerablePower>(ctx,target,reward.Vulnerable,source.Owner.Creature,source);
        // Other return triggers may kill this enemy while the fight continues.
        // Enemy debuffs stop, but the edict's return draw still belongs to its player.
        if(source.Owner.Creature.IsAlive&&FinalMechanics.Live)await CardPileCmd.Draw(ctx,2,source.Owner);
    }
}

// Like WraithForm/Corruption: part of the character's canonical pool, filtered out of ordinary
// rewards by Ancient rarity. DustyTome selects these cards natively, excluding Tooth results.
[Pool(typeof(RonovaCardPool))]
public sealed class UndyingCurse() : V0Card(2,CardType.Power,CardRarity.Ancient,TargetType.Self,"不死诅咒","本场战斗，[gold]磨损[/gold]效果上限提高至75%。")
{
    protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play)
    {
        if(!Owner.Creature.HasPower<UndyingCursePower>())
            await PowerCmd.Apply<UndyingCursePower>(ctx,Owner.Creature,1,Owner.Creature,this);
    }
    protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
}
