namespace Ronova.Core;
public sealed class TurnEventLedger<T> where T:notnull
{
    private readonly HashSet<T> attacked=[];
    public bool RecordAttack(T target)=>attacked.Add(target);
    public void Reset()=>attacked.Clear();
}
public static class CombatRules
{
    public const int NormalWearThreshold = 50;
    public const int ExtendedWearEffectCap = 75;
    // Matches PowerModel.SetAmount's native technical boundary, not a gameplay cap.
    public const int MaximumStoredWear = 999999999;
    public static int EffectCap(bool undyingCurse) => undyingCurse ? ExtendedWearEffectCap : NormalWearThreshold;
    public static int StoredWear(int amount) => Math.Clamp(amount,0,MaximumStoredWear);
    public static int EffectiveWear(int amount,bool undyingCurse=false) => Math.Min(StoredWear(amount),EffectCap(undyingCurse));
    public static int WearIncrease(int current,int requested) => (int)Math.Min(Math.Max(0L,requested),MaximumStoredWear-(long)StoredWear(current));
    public static decimal Outgoing(int wear,bool undyingCurse=false) => 1m - EffectiveWear(wear,undyingCurse) / 100m;
    public static decimal Incoming(int wear,bool undyingCurse=false) => 1m + EffectiveWear(wear,undyingCurse) / 100m;
    public static int Consume(int current, int maximum) => Math.Min(StoredWear(current), Math.Max(0,maximum));
    public static bool WearAtLeast(int current,int threshold) => StoredWear(current)>=threshold;
    public static int MinimumWearIncrease(int current,int minimum)=>Math.Max(0,StoredWear(minimum)-StoredWear(current));
    public static decimal FinalPayment(int consumed, bool upgraded) => StoredWear(consumed) / 2 * (upgraded ? 6m : 5m);
    public static int DeclarationCost(int basicCost, bool hasDied) => basicCost + (hasDied ? 1 : 0);
    public static int RewardedWearOverflow(int before,int after)
        => Math.Max(0,Math.Max(0,StoredWear(after)-NormalWearThreshold)-Math.Max(0,StoredWear(before)-NormalWearThreshold));
    public static int WearTens(int current)=>StoredWear(current)/10;
    public static int DecayAdjustmentDraw(int removed)=>Math.Clamp(removed/10,0,2);
    public static int TransferEnergy(int currentCost)=>Math.Max(0,currentCost);
    public static bool CanApplyTemporaryDeath(bool alreadySleeping,bool returnProtected,bool ignoresProtection)
        =>!alreadySleeping&&(!returnProtected||ignoresProtection);
    public static int ContractReturnDraw(int actuallyExhausted,int upgraded)
        =>Math.Max(0,actuallyExhausted)+Math.Clamp(upgraded,1,2);
    public static decimal NextAttackMultiplier(bool armed)=>armed?1.5m:1m;
    public static bool CanPayExactWear(int current,int required)=>required>0&&StoredWear(current)>=required;
    public static bool TryClaimCorruption(int wear,bool attack,decimal hpLost,ref bool used)
    {if(used||!attack||hpLost<=0||StoredWear(wear)<30)return false;used=true;return true;}
    public static int CappedContracts(int count)=>Math.Clamp(count,0,3);
    public static int SavedEnergy(int energy,int maximum)=>Math.Clamp(energy,0,maximum);
    public static int CapFixedLoss(int amount,bool intangible)=>intangible?Math.Min(amount,1):amount;
    public static decimal SurviveDamage(int hp,decimal damage)=>Math.Min(damage,Math.Max(0,hp-1));
}
public sealed class NextAttackLedger<T> where T:notnull
{
    public bool Pending {get;private set;}
    private readonly HashSet<T> active=[];
    private readonly List<T> playing=[];
    public void Arm()=>Pending=true;
    public bool Begin(T play){playing.Add(play);if(!Pending)return false;Pending=false;active.Add(play);return true;}
    public bool Active(T play)=>active.Contains(play);
    public bool ActiveForSource(Func<T,bool> match)
    {for(int i=playing.Count-1;i>=0;i--)if(match(playing[i]))return active.Contains(playing[i]);return false;}
    public void End(T play){active.Remove(play);playing.Remove(play);}
    public void Reset(){Pending=false;active.Clear();playing.Clear();}
}
public sealed class DeferredLoss
{
    // A postponed batch must not absorb a different batch already due that turn.
    private readonly List<(int Created,int Due,int Amount)> debts=[];
    public int Amount=>debts.Sum(x=>x.Amount);
    public int DueTurn=>debts.Count==0?0:debts.Min(x=>x.Due);
    public void Record(decimal amount,int turn)
    {
        int n=Math.Max(0,(int)amount);if(n==0)return;
        int due=turn+1,index=debts.FindIndex(x=>x.Created==turn&&x.Due==due);
        if(index>=0)debts[index]=(turn,due,debts[index].Amount+n);else debts.Add((turn,due,n));
    }
    public int Take(int turn){int sum=debts.Where(x=>x.Due<=turn).Sum(x=>x.Amount);debts.RemoveAll(x=>x.Due<=turn);return sum;}
    public int TakeAll(){int n=Amount;Clear();return n;}
    public void Clear()=>debts.Clear();
}
public sealed class CombatOnceReward
{
    public bool Claimed {get;private set;}
    public bool TryClaim(int actualSaved)
    {if(Claimed||actualSaved<1)return false;Claimed=true;return true;}
}
public sealed class WearLossCounter(int initialWear)
{
    private int previous=CombatRules.StoredWear(initialWear),remainder;
    public int Observe(int currentWear)
    {
        currentWear=CombatRules.StoredWear(currentWear);
        int lost=Math.Max(0,previous-currentWear);previous=currentWear;
        int total=remainder+lost;remainder=total%5;return total/5;
    }
}

// A payment owns one refund budget, shared by immediate and delayed refunds.
public sealed class WearRefundBudget
{
    public int Remaining {get;private set;}
    public void Record(int paid)=>Remaining=Math.Max(0,paid);
    public int Claim(int requested){int amount=Math.Min(Remaining,Math.Max(0,requested));Remaining-=amount;return amount;}
}
