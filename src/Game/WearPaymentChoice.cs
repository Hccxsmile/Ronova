using MegaCrit.Sts2.Core.Localization;
namespace Ronova.Game;

// Ephemeral choice models only: no rewards, deck entry, or generated playable card.
[Pool(typeof(RonovaCardPool))]
public sealed class WearPaymentChoice() : CustomCardModel(0,CardType.Skill,CardRarity.Token,TargetType.Self,showInCardLibrary:false,autoAdd:false)
{
    // UI needs a pool for the frame and energy icon, even for unregistered choices.
    public override CardPoolModel Pool=>ModelDb.CardPool<RonovaCardPool>();
    public Creature? Enemy {get;set;}
    public int Payment {get;set;}
    public int EnemyIndex {get;set;}
    public LocString ChoicePrompt=>SelectionScreenPrompt;
    public override string Title => Enemy == null
        ? new LocString("cards", "RONOVA-WEAR_PAYMENT_CHOICE.title").GetRawText()
        : RonovaLocalization.Language switch
        {
            "rus" => $"{Enemy.Name} (слева: {EnemyIndex})",
            "esp" or "spa" => $"{Enemy.Name} (desde la izquierda: {EnemyIndex})",
            "deu" => $"{Enemy.Name} (von links: {EnemyIndex})",
            "fra" => $"{Enemy.Name} (depuis la gauche : {EnemyIndex})",
            "jpn" => $"{Enemy.Name}（左から{EnemyIndex}番目）",
            "kor" => $"{Enemy.Name} (왼쪽에서 {EnemyIndex}번째)",
            "zhs" or "zht" => $"{Enemy.Name}（左起{EnemyIndex}）",
            _ => $"{Enemy.Name} (from left: {EnemyIndex})"
        };
    public override int MaxUpgradeLevel=>0;
    public override string PortraitPath=>"res://Ronova/images/card_portraits/SilenceRitual.png";
    public override string CustomPortraitPath=>"res://Ronova/images/card_portraits/big/SilenceRitual.png";
    protected override void AddExtraArgsToDescription(LocString description)
    {base.AddExtraArgsToDescription(description);description.Add("Current",Enemy==null?0:DeathMechanics.Wear(Enemy));description.Add("Payment",Payment);}
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play)=>Task.CompletedTask;
}
