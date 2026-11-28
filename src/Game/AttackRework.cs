using MegaCrit.Sts2.Core.Entities.Powers;
using Ronova.Cards;

namespace Ronova.Game;

public sealed record FullWearTransfer(Player Owner,int Amount);

public static class AttackRework
{
    public static int EnergyRefund(int actuallySpent)=>Math.Max(0,actuallySpent);
    public static decimal StolenBlock(decimal before,decimal after,decimal cap)
        =>Math.Clamp(before-after,0,Math.Max(0,cap));

    public static async Task WearIndependentAttack(PlayerChoiceContext ctx,CardModel source,CardPlay play,decimal damage)
    {
        var state=DeathMechanics.Player(source.Owner);
        var previousCard=state.WearIndependentCard;var previousTarget=state.WearIndependentTarget;
        state.WearIndependentCard=source;state.WearIndependentTarget=play.Target;
        try{await DamageCmd.Attack(damage).FromRonovaCard(source,play).Targeting(play.Target!).Execute(ctx);}
        finally{state.WearIndependentCard=previousCard;state.WearIndependentTarget=previousTarget;}
    }

    public static async Task FullWearAttack(PlayerChoiceContext ctx,CardModel source,CardPlay play,decimal damage)
    {
        var state=DeathMechanics.Enemy(play.Target!);
        var prior=state.FullWearTransfer;
        var current=new FullWearTransfer(source.Owner,DeathMechanics.Wear(play.Target!));
        state.FullWearTransfer=current;
        try
        {
            await DamageCmd.Attack(damage).FromRonovaCard(source,play).Targeting(play.Target!).Execute(ctx);
        }
        finally
        {
            // The existing death hook replaces its half-transfer while this
            // attack is active. A surviving hit or failed command leaves no mark.
            if(ReferenceEquals(state.FullWearTransfer,current))state.FullWearTransfer=prior;
        }
    }

}

// One native instance per promised hit retains its own damage and caster. This
// is a pending attack, not a debuff that Artifact can turn into a missing hit.
public sealed class FuneralScarPower() : RonovaPower("葬痕","在施加者下回合开始时，受到{Amount}点攻击伤害。")
{
    private CardModel? source;
    public override PowerType Type=>PowerType.None;
    public override PowerInstanceType InstanceType=>PowerInstanceType.Instanced;
    public override Task AfterApplied(Creature? applier,CardModel? cardSource)
    {source=cardSource;return Task.CompletedTask;}
    // Native power listeners remain active after the starter relic is replaced.
    // BeforeHandDraw has already returned temporarily dead enemies at this point.
    public override Task AfterPlayerTurnStart(PlayerChoiceContext ctx,Player player)=>Resolve(ctx,player);

    public async Task Resolve(PlayerChoiceContext ctx,Player player)
    {
        if(Applier!=player.Creature||!Owner.Powers.Contains(this)||DeathMechanics.Sleeping(Owner))return;
        int damage=Amount;
        var target=Owner;
        await PowerCmd.Remove(this);
        if(damage<=0||!target.IsAlive||!player.Creature.IsAlive||!FinalMechanics.Live)return;
        var card=source;
        if(card==null)
        {
            card=ModelDb.Card<FuneralScar>().ToMutable();
            card.Owner=player;
        }
        var play=new CardPlay{Card=card,
#if !STS2_API1071
            Player=player,
#endif
            Target=target,ResultPile=PileType.Discard,
            Resources=default,IsAutoPlay=true,PlayIndex=0,PlayCount=1};
        await DamageCmd.Attack(damage).FromRonovaCard(card,play).Targeting(target).Execute(ctx);
    }
}
