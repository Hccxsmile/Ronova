namespace Ronova.Game;
// Presentation only: drives the native gold card glow when a card's conditional
// bonus is available right now. Each check mirrors the rule the card already uses
// in OnPlay/IsPlayable; nothing here changes targets, costs or resolution.
internal static class RonovaCardGlow
{
    private static Player? CombatOwner(CardModel card)
        =>card.IsMutable&&card.Owner?.Creature?.CombatState!=null&&FinalMechanics.Live?card.Owner:null;
    private static bool AnyEnemy(Player owner,Func<Creature,bool> match)
        =>owner.Creature.CombatState!.Enemies.Any(e=>e.IsAlive&&match(e));

    // 葬刃、死者之幕：本回合消耗过牌。
    internal static bool ExhaustedThisTurn(CardModel card)
        =>CombatOwner(card) is {} p&&FinalMechanics.State(p).ConsumedThisTurn>0;
    // 销契裁决：本回合消耗过死契（追加攻击 > 0）。
    internal static bool ContractsExhaustedThisTurn(CardModel card)
        =>CombatOwner(card) is {} p&&FinalMechanics.State(p).ContractsExhaustedThisTurn>0;
    // 借亡续势：与其可打出条件一致。
    internal static bool EnemyReturnedThisTurn(CardModel card)
        =>CombatOwner(card) is {} p&&FinalMechanics.HasEnemyReturnedThisTurn(p);
    // 返魂追斩：至少一名敌人本回合从暂死归来，可改为攻击3次。
    internal static bool ReturnedTargetAvailable(CardModel card)
        =>CombatOwner(card) is {} p&&AnyEnemy(p,e=>BalanceRevision.ReturnedThisTurn(e,p));
    // 冥府处刑：至少一名敌人带归来保护，可造成伤害。
    internal static bool ReturnProtectedTargetAvailable(CardModel card)
        =>CombatOwner(card) is {} p&&AnyEnemy(p,DeathMechanics.ReturnProtected);
    // 死寂仪式等：至少一名敌人的实际磨损达到门槛。
    internal static bool WearTargetAvailable(CardModel card,int threshold)
        =>CombatOwner(card) is {} p&&AnyEnemy(p,e=>DeathMechanics.Wear(e)>=threshold);
    // 死亡宣告：磨损足够且目标仍可被暂死（未暂死、无归来保护）。
    internal static bool SleepByWearAvailable(CardModel card,int threshold)
        =>CombatOwner(card) is {} p&&AnyEnemy(p,e=>DeathMechanics.Wear(e)>=threshold&&DeathMechanics.CanApplySleep(e,card));
}
