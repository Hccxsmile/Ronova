using Ronova.Core;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
foreach(int n in new[]{10,20,50})
{Check(100*CombatRules.Outgoing(n)==100-n,$"Wear {n}% outgoing");Check(100*CombatRules.Incoming(n)==100+n,$"Wear {n}% incoming");}
Check(CombatRules.StoredWear(77)==77&&CombatRules.StoredWear(-2)==0,"Stored Wear is independent of damage caps");
Check(CombatRules.StoredWear(int.MaxValue)==999999999,"Native technical maximum is respected");
Check(CombatRules.EffectiveWear(80)==50&&CombatRules.EffectiveWear(80,true)==75,"Curse changes the effective percentage only");
Check(CombatRules.EffectiveWear(30,true)==30,"Curse never grants Wear by itself");
foreach(int n in new[]{51,60,70,75,80,150,10000,999999999}){
 Check(CombatRules.StoredWear(n)==n,$"Actual stored layers {n}");
 Check(CombatRules.Outgoing(n)==.5m&&CombatRules.Incoming(n)==1.5m,$"Ordinary damage effect stays capped at50 for {n} layers");
 Check(100*CombatRules.Outgoing(n,true)==100-Math.Min(n,75)&&100*CombatRules.Incoming(n,true)==100+Math.Min(n,75),$"Ancient damage effect stays capped at75 for {n} layers");
 Check(CombatRules.Consume(n,int.MaxValue)==n,$"Final repayment consumes all {n} layers");
 Check(CombatRules.WearAtLeast(n,CombatRules.NormalWearThreshold),$"SoulReturns remains active at {n}");
 Check(CombatRules.WearTens(n)==n/10,$"Pierce reads actual {n}");
}
Check(CombatRules.WearIncrease(50,10)==10&&CombatRules.StoredWear(50+CombatRules.WearIncrease(50,10))==60,"Uncursed 50 plus10 stores60");
Check(CombatRules.WearIncrease(999999994,int.MaxValue)==5,"Large native application is reduced to remaining safe capacity");
Check(CombatRules.WearIncrease(999999999,10)==0&&CombatRules.WearIncrease(10,-3)==0,"Full technical capacity and negative requests add nothing");
Check(CombatRules.WearIncrease(-1,int.MaxValue)==999999999,"Negative storage and huge requests normalize safely");
Check(CombatRules.RewardedWearOverflow(50,60)==10,"50 to60 gives ten new threshold layers");
Check(CombatRules.RewardedWearOverflow(50,51)==1,"DeathSetup triggers already at51");
Check(CombatRules.RewardedWearOverflow(45,57)==7,"Threshold crossing rewards only seven newly stored layers above50");
Check(CombatRules.RewardedWearOverflow(100,110)==10,"Existing above50 storage is not rewarded again");
Check(CombatRules.RewardedWearOverflow(999999994,999999999)==5,"Native capacity rewards only five actual new layers");
Check(CombatRules.RewardedWearOverflow(75,75)==0,"Rejected/full application grants no reward");
Check(CombatRules.RewardedWearOverflow(150,80)==0,"Wear loss cannot create new overflow");
Check(CombatRules.RewardedWearOverflow(49,51)==1,"Only part beyond50 rewarded");
Check(CombatRules.MinimumWearIncrease(70,25)==0,"Terminal floor never lowers extended wear");
var extendedLoss=new WearLossCounter(75);
Check(extendedLoss.Observe(65)==2&&extendedLoss.Observe(50)==3,"Wear loss listener sees removal above50");
Check(100*CombatRules.Outgoing(20)*.75m==60,"Wear + Weak multiply");
Check(100*CombatRules.Incoming(20)*1.5m==180,"Wear + Vulnerable multiply");
Check(CombatRules.Consume(6,10)==6&&CombatRules.Consume(25,10)==10,"Consume actual available layers");
Check(CombatRules.Consume(80,15)==15&&CombatRules.EffectiveWear(80-CombatRules.Consume(80,15))==50,"Paying15 from80 keeps capped50 effect");
Check(CombatRules.Consume(50,15)==15&&CombatRules.EffectiveWear(50-CombatRules.Consume(50,15))==35,"Paying15 from50 lowers effect to35");
Check(CombatRules.Incoming(20-CombatRules.Consume(20,10))==1.1m,"Consumption changes multiplier immediately");
Check(CombatRules.FinalPayment(20,false)==50&&CombatRules.FinalPayment(50,false)==125&&CombatRules.FinalPayment(21,false)==50,"Final repayment ratios and floor");
Check(CombatRules.FinalPayment(50,true)==150,"Final repayment upgrade");
Check(CombatRules.FinalPayment(150,false)==375m&&CombatRules.FinalPayment(150,true)==450m,"Actual150-layer all-payment grows to375/450");
Check(CombatRules.FinalPayment(999999999,false)==2499999995m&&CombatRules.FinalPayment(999999999,true)==2999999994m,"Technical maximum payment is safe decimal arithmetic with pair-floor");
Check(CombatRules.FinalPayment(-10,false)==0m,"Negative repayment is normalized before damage");
Check(7m+CombatRules.WearTens(150)*2m==37m&&9m+CombatRules.WearTens(150)*3m==54m,"Pierce preserves stored150 and scales linearly to37/54");
Check(9m+CombatRules.WearTens(999999999)*3m==300000006m,"Pierce actual storage arithmetic remains safe at native maximum");
foreach(bool upgraded in new[]{false,true})Check(CombatRules.DeclarationCost(upgraded?1:2,true)==(upgraded?2:3),"Repeated declaration cost");
var debt=new DeferredLoss();debt.Record(30,1);Check(debt.Take(1)==0&&debt.Amount==30,"Not due on casting turn");Check(debt.Take(2)==30&&debt.Take(2)==0,"Next turn settlement exactly once");
debt=new();int block=10;foreach(int hit in Enumerable.Repeat(6,5)){int used=Math.Min(block,hit);block-=used;debt.Record(hit-used,1);}Check(debt.Amount==20&&block==0,"6x5 vs 10 block captures every unblocked hit");
Check(Math.Max(0,debt.Take(2)-12)==8,"Next-turn block absorbs fixed debt");
foreach(var (recordedLoss,intangibleAtSettlement,expected) in new[]{(9,false,9),(1,false,1),(9,true,1),(1,true,1)})
{
    debt.Record(recordedLoss,2);
    Check(CombatRules.CapFixedLoss(debt.Take(3),intangibleAtSettlement)==expected,
        $"Deferred loss {recordedLoss} with Intangible at settlement={intangibleAtSettlement}");
    Check(CombatRules.CapFixedLoss(debt.Take(3),intangibleAtSettlement)==0,"Settled debt is not charged again");
}
Check(CombatRules.CapFixedLoss(3,true)==1&&CombatRules.CapFixedLoss(3,false)==3,"Intangible caps direct fixed HP loss");
debt.Record(30,1);debt.Clear();Check(debt.Take(2)==0,"Combat victory cancels pending debt");
Console.WriteLine($"{checks} checks passed.");
foreach(var (wear,expected) in new[]{(9,0),(10,1),(29,2),(50,5)})
    Check(CombatRules.WearTens(wear)==expected,$"Complete tens at {wear}%");
Check(CombatRules.RewardedWearOverflow(48,56)==6,"48 +8 rewards exactly6 new layers above50");
Check(CombatRules.RewardedWearOverflow(50,58)==8,"All new layers above effect cap are rewarded and retained");
Check(CombatRules.RewardedWearOverflow(42,50)==0,"Reaching effect cap exactly has no overflow");
Check(CombatRules.RewardedWearOverflow(0,60)==10,"Large application rewards only the part above50");
Check(CombatRules.Consume(0,15)==0&&CombatRules.Consume(4,15)==4,"Insufficient wear payment stays valid");
Check(CombatRules.StoredWear(48+10)==58,"Delayed recovery retains actual layers above50");
Check(!CombatRules.WearAtLeast(9,10),"Transfer below 10% pays with a death contract");
Check(CombatRules.WearAtLeast(10,10),"Transfer at exactly 10% pays with wear");
Check(CombatRules.WearAtLeast(80,10),"Transfer above the wear cap still pays with wear");
Check(CombatRules.Consume(3,5)==3,"Flaking consumes only the wear the target has");
// Different due turns must not postpone an earlier debt.
var staggered=new DeferredLoss();staggered.Record(12,1);staggered.Record(7,2);
Check(staggered.Amount==19&&staggered.DueTurn==2,"Debt batches preserve earliest due turn");
Check(staggered.Take(2)==12&&staggered.Amount==7,"New debt cannot postpone old debt");
Check(staggered.TakeAll()==7&&staggered.Amount==0&&staggered.Take(3)==0,"Early settlement drains all batches once");
staggered.Record(4,1);staggered.Record(9,1);Check(staggered.Take(2)==13,"Same-turn multiple hits combine");
staggered.Record(-4,2);Check(staggered.Amount==0,"No negative debt");
Check(CombatRules.CappedContracts(7)==3&&CombatRules.CappedContracts(0)==0,"Hand contract bonuses capped at three");
Check(CombatRules.SavedEnergy(5,1)==1&&CombatRules.SavedEnergy(5,2)==2&&CombatRules.SavedEnergy(0,2)==0,"Unused energy capped by upgrade");
Check(CombatRules.SurviveDamage(10,15)==9&&CombatRules.SurviveDamage(1,7)==0,"Lethal damage leaves exactly one HP");
Check(CombatRules.SurviveDamage(10,4)==4,"Nonlethal damage unchanged");
var events=new TurnEventLedger<string>();
Check(events.RecordAttack("A"),"First attack on A qualifies");
Check(!events.RecordAttack("A"),"Second attack or repeat on A does not qualify");
Check(events.RecordAttack("B"),"Different enemy gets its own first attack");
events.Reset();
Check(events.RecordAttack("A"),"New turn resets per-enemy first-attack tracking");
Console.WriteLine($"Total: {checks} checks passed.");
var seal=new CombatOnceReward();
Check(!seal.TryClaim(0)&&!seal.Claimed,"Zero energy does not spend the battle reward");
Check(seal.TryClaim(1)&&!seal.TryClaim(2)&&seal.Claimed,"Saving energy awards exactly once per combat");
Check(new CombatOnceReward().TryClaim(2),"New combat can award again");
var loss=new WearLossCounter(20);
Check(loss.Observe(18)==0&&loss.Observe(15)==1,"Wear loss accumulates across two consumes");
Check(loss.Observe(15)==0,"Removal callback cannot double-count the same change");
Check(loss.Observe(25)==0&&loss.Observe(20)==1,"Wear gain pays nothing; future consumption counts");
Check(loss.Observe(8)==2&&loss.Observe(5)==1,"Complete fives retain remainder across events");
Check(loss.Observe(0)==1&&loss.Observe(0)==0,"Full power removal counts once");
Check(new WearLossCounter(5).Observe(5)==0,"New turn listener has no old remainder");
var smallLoss=new WearLossCounter(3);
Check(smallLoss.Observe(0)==0,"Less than five total removed grants no block");
// Final specifications: test the production core helpers and play-lifetime ledger.
foreach(var (wear,draw) in new[]{(20,0),(25,0),(35,1),(40,1),(50,2)})
    Check(CombatRules.DecayAdjustmentDraw(Math.Max(0,wear-25))==draw,$"25% adjustment draw at {wear}%");
foreach(var (wear,draw) in new[]{(20,0),(25,0),(35,1),(40,2),(50,2)})
    Check(CombatRules.DecayAdjustmentDraw(Math.Max(0,wear-20))==draw,$"20% adjustment draw at {wear}%");
foreach(int wear in new[]{0,6,9,10,14,15,50})
{
    Check(CombatRules.CanPayExactWear(wear,10)==(wear>=10),$"Exact ten payment gate at {wear}");
    Check(CombatRules.CanPayExactWear(wear,15)==(wear>=15),$"Exact fifteen payment gate at {wear}");
}
foreach(var (cost,energy) in new[]{(-1,0),(0,0),(1,1),(2,2),(3,3),(10,10)})
    Check(CombatRules.TransferEnergy(cost)==energy,$"Transfer current cost {cost}");
Check(!CombatRules.CanApplyTemporaryDeath(true,false,false),"An already sleeping target cannot be put to sleep again");
Check(!CombatRules.CanApplyTemporaryDeath(false,true,false),"Return protection blocks ordinary temporary death");
Check(CombatRules.CanApplyTemporaryDeath(false,true,true),"GrantDeathAgain bypasses return protection");
Check(CombatRules.CanApplyTemporaryDeath(false,false,false),"Unprotected living enemy can be put to sleep");
Check(CombatRules.ContractReturnDraw(2,1)==3&&CombatRules.ContractReturnDraw(2,2)==4,"Contract return draws 3/4 after exhausting two cards");
Check(CombatRules.NextAttackMultiplier(false)==1m&&CombatRules.NextAttackMultiplier(true)==1.5m,"Reverse Fate grants +50%, not double damage");
var nextAttack=new NextAttackLedger<string>();
Check(!nextAttack.Begin("first"),"No unarmed doubling");
nextAttack.Arm();Check(nextAttack.Pending&&nextAttack.Begin("multi-hit")&&!nextAttack.Pending,"Next attack consumes pending effect immediately");
for(int segment=0;segment<5;segment++)Check(nextAttack.Active("multi-hit"),$"Whole attack segment {segment+1} remains doubled");
Check(!nextAttack.Begin("nested-other")&&!nextAttack.Active("nested-other"),"Unrelated attack cannot steal active whole-card bonus");
nextAttack.End("multi-hit");Check(!nextAttack.Active("multi-hit")&&!nextAttack.Begin("later"),"Completion expires bonus; later card unaffected");
nextAttack.Arm();nextAttack.Begin("reverse-fate");nextAttack.Arm();nextAttack.End("reverse-fate");
Check(nextAttack.Pending&&nextAttack.Begin("successor"),"Another Reverse Fate can re-arm without after-play clearing new reward");
nextAttack.Reset();Check(!nextAttack.Pending&&!nextAttack.Active("successor"),"Turn/combat reset clears pending and active bonuses");
nextAttack.Arm();nextAttack.Begin("outer");nextAttack.Begin("nested-same-source");
Check(!nextAttack.ActiveForSource(_=>true),"Stable API nested same-source play is not incorrectly doubled");
nextAttack.End("nested-same-source");Check(nextAttack.ActiveForSource(_=>true),"Stable API restores whole outer attack after nested replay ends");
nextAttack.End("outer");Check(!nextAttack.ActiveForSource(_=>true),"Stable API source context expires completely");
foreach(int current in new[]{0,10,29,30,34,35,50,75})
{
    Check(current+CombatRules.MinimumWearIncrease(current,30)==Math.Max(current,30),$"Terminal edict base minimum at {current}%");
    Check(current+CombatRules.MinimumWearIncrease(current,35)==Math.Max(current,35),$"Terminal edict upgraded minimum at {current}%");
}
bool corruptionUsed=false;
Check(!CombatRules.TryClaimCorruption(29,true,1,ref corruptionUsed)&&!corruptionUsed,"Corruption below thirty does not use turn trigger");
Check(!CombatRules.TryClaimCorruption(30,false,8,ref corruptionUsed)&&!corruptionUsed,"Corruption nonattack cannot trigger or recurse");
Check(!CombatRules.TryClaimCorruption(50,true,0,ref corruptionUsed)&&!corruptionUsed,"Fully blocked attack does not use corruption");
Check(CombatRules.TryClaimCorruption(30,true,1,ref corruptionUsed)&&corruptionUsed,"First actual attack at thirty claims corruption");
Check(!CombatRules.TryClaimCorruption(50,true,12,ref corruptionUsed),"Later hit or other enemy cannot retrigger this turn");
corruptionUsed=false;
Check(CombatRules.TryClaimCorruption(50,true,12,ref corruptionUsed),"Next turn allows corruption again");
bool legacyUsed=false,growthUsed=false;
Check(CombatRules.TryClaimCorruption(150,true,1,ref legacyUsed)&&!growthUsed,"Legacy chase does not spend new growth's independent turn allowance");
Check(CombatRules.TryClaimCorruption(150,true,1,ref growthUsed)&&legacyUsed&&growthUsed,"Growth and legacy IDs may each claim their own allowance");
legacyUsed=true;growthUsed=false;
Check(CombatRules.TryClaimCorruption(30,true,999,ref growthUsed),"Qualifying lethal damage is eligible from pre-damage captured30 layers");
var reserveLoss=new WearLossCounter(150);
Check(reserveLoss.Observe(135)==3&&reserveLoss.Observe(0)==27,"Full stored150 consumption counts all thirty complete fives");
Check(reserveLoss.Observe(0)==0,"Post-lethal power removal cannot duplicate whole reserve payment reward");
var largeLoss=new WearLossCounter(999999999);
Check(largeLoss.Observe(0)==199999999,"Wear loss listener stays within native integer bounds");
Console.WriteLine($"Final total: {checks} checks passed.");
