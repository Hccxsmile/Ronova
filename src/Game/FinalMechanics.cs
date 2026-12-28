using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using Ronova.Cards;
namespace Ronova.Game;

// All state is scoped to PlayerDeathState and reset with the existing combat lifecycle.
public sealed class FinalRuleState
{
    public bool HadEnemyReturnThisTurn;
    public int ReturnGrowthTurn=-1; public int ContractsExhaustedThisTurn, NextAttackBonus=50;
    public int Repaid, SavedEnergy, NextEnergy, NextDraw, NextContracts, NextEdicts, NextBlock;
    public HashSet<SealedLifePower> SealRewards {get;}=[];
    public bool ContractGiftUsed, DelayNextHit, ProtectionPending;
    public int ContractsGeneratedThisTurn;
    public HashSet<CardModel> HandledContractGenerations {get;}=[];
    public int ConsumedThisTurn, ConsumedTotal, ConsumedSinceContract;
    public int RequiemUpgradedStacks, BoundaryUpgradedStacks, DeathSetupUpgradedStacks;
    public bool WearConsumedThisTurn, HadTemporaryDeath;
    public int WearConsumedThisTurnAmount;
    public List<(CardModel Source,int Maximum)> WearRefunds {get;}=[];
    public List<CardPlay> ActiveCardPlays {get;}=[];
    public HashSet<CardPlay> SetupPlays {get;}=[];
    public HashSet<CardPlay> BoundaryPlays {get;}=[];
    public HashSet<CardPlay> GiftPlays {get;}=[];
    public List<(int Threshold,int Progress)> RecurrenceStacks {get;}=[];
    public bool RepayInProgress, TermsConsumedUsed;
    public HashSet<CardModel> RepaidCards { get; }=[];
    public HashSet<CardModel> BreachedCards { get; }=[];
    public HashSet<CardModel> TomorrowsUsed {get;}=[];
    public NextAttackLedger<CardPlay> NextAttack {get;}=new();
    public Dictionary<CardModel,int> ExhaustCounts {get;}=[];
    public TurnEventLedger<Creature> TurnEvents { get; }=new();
    public Dictionary<CardPlay,HashSet<Creature>> FirstAttackTargets { get; }=[];
    public List<CardModel> PendingFreeCards {get;}=[];
    public CardModel? ProtectionSource;
    public bool Protected;
    public Dictionary<Type,CardModel> PowerSources { get; }=[];
    public List<WearBlockListener> WearBlockListeners {get;}=[];
}
public sealed class WearBlockListener(Creature enemy,CardModel source,int block,int initialWear)
{public Creature Enemy {get;}=enemy;public CardModel Source {get;}=source;public int Block {get;}=block;public WearLossCounter Loss {get;}=new(initialWear);}
public static class FinalMechanics
{
    public static FinalRuleState State(Player p)=>DeathMechanics.Player(p).Rules;
    public static bool HasEnemyReturnedThisTurn(Player p)=>State(p).HadEnemyReturnThisTurn||p.Creature.CombatState?.Enemies.Any(e=>DeathMechanics.Returned(e,p))==true;
    public static bool ClaimCardReward(Player player,CardModel source,HashSet<CardPlay> claimed)
    {
        var play=State(player).ActiveCardPlays.LastOrDefault(p=>ReferenceEquals(p.Card,source));
        return play!=null&&claimed.Add(play);
    }
    public static bool Live=>CombatManager.Instance.IsInProgress&&!CombatManager.Instance.IsEnding;
    public static async Task ActivateTerminalForm(PlayerChoiceContext ctx,Player player,CardModel source,bool upgraded)
    {
        // Each native instance contributes one extra turn; Amount records only
        // whether that individual copy also grants the upgraded conversion.
        await PowerCmd.Apply<DeathNeverHappenedPower>(ctx,player.Creature,upgraded?2:1,player.Creature,source);
        State(player).PowerSources[typeof(DeathNeverHappenedPower)]=source;
        foreach(var card in Hand(player).OfType<V0Card>().Where(card=>card.ShowsSleepDuration))
            MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(card)?.UpdateVisuals(PileType.Hand,CardPreviewMode.Normal);
    }
    public static int TerminalFormStacks(Player player)=>player.Creature.Powers.OfType<DeathNeverHappenedPower>().Count(power=>power.Amount>0);
    private static bool ConvertFirstContract(Player player)
    {
        var state=State(player);
        int index=state.ContractsGeneratedThisTurn++;
        int conversions=player.Creature.Powers.OfType<DeathNeverHappenedPower>().Count(power=>power.Amount>=2);
        return index<conversions;
    }
    public static async Task ContractGenerated(Player player,CardModel card,Player? creator)
    {
        if(card is not DeathContract||card.Owner!=player||creator!=player||!Live||!player.Creature.IsAlive)return;
        if(!State(player).HandledContractGenerations.Add(card))return;
        // Fallback for other generators/clones. Our shared generator substitutes
        // before native generation so its preview already shows the final card.
        bool convert=ConvertFirstContract(player);
        if(convert&&card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard&&card.IsTransformable)
            await CardCmd.TransformTo<LifeContract>(card);
    }
    public static async Task AddRequiemStack(PlayerChoiceContext ctx,Player p,bool upgraded,CardModel source)
    {
        await PowerCmd.Apply<RequiemPower>(ctx,p.Creature,1,p.Creature,source);
        var state=State(p);if(upgraded)state.RequiemUpgradedStacks++;
        state.PowerSources[typeof(RequiemPower)]=source;
    }
    public static async Task AddBoundaryStack(PlayerChoiceContext ctx,Player p,bool upgraded,CardModel source)
    {
        await PowerCmd.Apply<LifeDeathBoundaryPower>(ctx,p.Creature,1,p.Creature,source);
        var state=State(p);if(upgraded)state.BoundaryUpgradedStacks++;
        state.PowerSources[typeof(LifeDeathBoundaryPower)]=source;
    }
    public static async Task AddRecurrenceStack(PlayerChoiceContext ctx,Player p,int threshold,CardModel source)
    {
        await PowerCmd.Apply<RecurrenceLawPower>(ctx,p.Creature,1,p.Creature,source);
        State(p).RecurrenceStacks.Add((Math.Max(1,threshold),0));
        State(p).PowerSources[typeof(RecurrenceLawPower)]=source;
    }
    public static IEnumerable<CardModel> Hand(Player p)=>PileType.Hand.GetPile(p).Cards;
    public static void RefreshSettlementPreviews(Player p)
    {
        foreach(var card in Hand(p).Where(c=>c is FinalSettlement or BreachBlade))
            MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(card)?.UpdateVisuals(PileType.Hand,CardPreviewMode.Normal);
    }
    public static void RefreshFlurryPreviews(Player p)
    {
        foreach(var card in Hand(p).Where(c=>c is FinalFlurry or AdvanceEdge))
            MegaCrit.Sts2.Core.Nodes.Cards.NCard.FindOnTable(card)?.UpdateVisuals(PileType.Hand,CardPreviewMode.Normal);
    }
    public static int SettlementExhaustCount(Player p)=>PileType.Exhaust.GetPile(p).Cards.OfType<DeathContract>().Count(c=>c.Owner==p);
    public static int ContractsInHand(Player p)=>Hand(p).Count(c=>c is DeathContract);
    public static IEnumerable<DeathContract> ContractsInCombat(Player p)=>new[]{PileType.Hand,PileType.Draw,PileType.Discard}
        .SelectMany(pile=>pile.GetPile(p).Cards).OfType<DeathContract>().Where(c=>c.Owner==p).Distinct();
    /// <summary>从手牌中选择并消耗若干张牌（会触发统一的"消耗一张牌"事件）。</summary>
    public static async Task<CardModel?> ConsumeOneFromHand(PlayerChoiceContext ctx,Player p,CardModel source,Func<CardModel,bool>? filter=null,int min=1,int max=1)
    {
        var picked=(await SelectHandForExhaust(ctx,p,source,min,max,filter)).FirstOrDefault();
        if(picked==null||picked.Pile?.Type!=PileType.Hand)return null;
        return await ExhaustFromHand(ctx,picked)?picked:null;
    }
    /// <summary>消耗手牌、抽牌堆和弃牌堆中的死契；只统计实际消耗，不算主动打出。</summary>
    public static async Task<int> ConsumeAllContracts(PlayerChoiceContext ctx,Player p)
    {
        if(!Live||!p.Creature.IsAlive)return 0;
        int n=0;
        // Freeze the existing contracts: exhaust hooks may draw them into a different
        // eligible pile, or generate new cards which must not extend this settlement.
        foreach(var c in ContractsInCombat(p).ToArray())
        {
            if(!Live||!p.Creature.IsAlive)break;
            if(c.Owner!=p||c.Pile?.Type is not (PileType.Hand or PileType.Draw or PileType.Discard))continue;
            var state=State(p);int before=state.ExhaustCounts.GetValueOrDefault(c);
            await CardCmd.Exhaust(ctx,c);
            if(state.ExhaustCounts.GetValueOrDefault(c)>before){n++;RefreshSettlementPreviews(p);}
        }
        return n;
    }
    public static async Task<int> ConsumeSelectedContracts(PlayerChoiceContext ctx,Player p,CardModel source,int maximum)
    {
        if(!Live||!p.Creature.IsAlive)return 0;
        var contracts=ContractsInCombat(p).Where(c=>c.Pile?.Type is PileType.Hand or PileType.Discard).Cast<CardModel>().ToArray();
        if(contracts.Length==0)return 0;
        var prefs=new CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("cards","RONOVA-CONTRACT_CANCEL.selectionScreenPrompt"),0,Math.Min(maximum,contracts.Length));
        var picked=await CardSelectCmd.FromSimpleGrid(ctx,contracts,p,prefs);
        if(picked.Any())await AwaitContractSelectionClose();
        int cancelled=0;
        foreach(var card in picked.Distinct().Take(maximum))
        {
            if(!Live||!p.Creature.IsAlive)break;
            if(!contracts.Contains(card)||card.Owner!=p||card.Pile?.Type is not (PileType.Hand or PileType.Discard))continue;
            var state=State(p);int before=state.ExhaustCounts.GetValueOrDefault(card);
            await CardCmd.Exhaust(ctx,card);
            if(state.ExhaustCounts.GetValueOrDefault(card)>before)cancelled++;
        }
        return cancelled;
    }
    private static async Task AwaitContractSelectionClose()
    {
        // Native CompleteSelection resolves its task BEFORE removing the overlay.
        // Resume on the next UI frame so native exhaust VFX run after it closes.
        var overlay=MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance;
        if(overlay?.Peek() is MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NSimpleCardSelectScreen&&overlay.IsInsideTree())
            await overlay.ToSignal(overlay.GetTree(),Godot.SceneTree.SignalName.ProcessFrame);
    }
    /// <summary>与官方燃烧契约同样的手牌消耗界面；保留可选、数量和牌种限制。</summary>
    public static async Task<IReadOnlyList<CardModel>> SelectHandForExhaust(PlayerChoiceContext ctx,Player p,CardModel source,int min,int max,Func<CardModel,bool>? filter=null)
    {
        bool Candidate(CardModel card)=>card!=source&&(filter?.Invoke(card)??true);
        var eligible=Hand(p).Where(Candidate).ToArray();
        if(eligible.Length==0||max<=0||!Live)return Array.Empty<CardModel>();
        int maximum=Math.Min(max,eligible.Length);
        // The native TO_EXHAUST prompt describes an exact amount (BurningPact).
        // Optional multi-card selections need "up to", as official Purity does.
        var prompt=min==0
            ?new MegaCrit.Sts2.Core.Localization.LocString("cards","RONOVA-EXHAUST_OPTIONAL.selectionScreenPrompt")
            :CardSelectorPrefs.ExhaustSelectionPrompt;
        var prefs=new CardSelectorPrefs(prompt,Math.Min(min,maximum),maximum);
        return (await CardSelectCmd.FromHand(ctx,p,prefs,Candidate,source))
            .Where(card=>eligible.Contains(card)&&card.Pile?.Type==PileType.Hand).Distinct().Take(maximum).ToArray();
    }
    public static MegaCrit.Sts2.Core.Localization.LocString Prompt=>ModelDb.Card<LifeDeathBoundary>().ChoicePrompt;
    /// <summary>Select existing hand cards in the native combat hand UI, not a generated-card grid.</summary>
    public static async Task<IReadOnlyList<CardModel>> SelectHand(PlayerChoiceContext ctx,Player p,CardModel source,int min,int max,Func<CardModel,bool>? filter=null,MegaCrit.Sts2.Core.Localization.LocString? prompt=null)
    {
        bool Candidate(CardModel card)=>card!=source&&card.Owner==p&&(filter?.Invoke(card)??true);
        var eligible=Hand(p).Where(Candidate).ToArray();
        if(eligible.Length==0||max<=0||!Live)return Array.Empty<CardModel>();
        int maximum=Math.Min(max,eligible.Length);
        var prefs=new CardSelectorPrefs(prompt??Prompt,Math.Clamp(min,0,maximum),maximum);
        return (await CardSelectCmd.FromHand(ctx,p,prefs,Candidate,source))
            .Where(card=>eligible.Contains(card)&&Candidate(card)&&card.Pile?.Type==PileType.Hand)
            .Distinct().Take(maximum).ToArray();
    }
    public static async Task<IReadOnlyList<CardModel>> Choose(PlayerChoiceContext ctx,Player p,IEnumerable<CardModel> candidates,int min,int max)
    {
        var list=candidates.ToArray();if(list.Length==0||!Live)return Array.Empty<CardModel>();
        return (await CardSelectCmd.FromSimpleGrid(ctx,list,p,new CardSelectorPrefs(Prompt,Math.Min(min,list.Length),Math.Min(max,list.Length)))).ToArray();
    }
    public static async Task<Creature?> ChooseWearPayment(PlayerChoiceContext ctx,Player p,IEnumerable<Creature> candidates,int required)
    {
        var choices=candidates.Where(e=>e.IsAlive&&DeathMechanics.Wear(e)>=required).Select(e=>
        {var choice=(WearPaymentChoice)ModelDb.Card<WearPaymentChoice>().ToMutable();choice.Owner=p;choice.Enemy=e;choice.EnemyIndex=p.Creature.CombatState!.Enemies.ToList().IndexOf(e)+1;choice.Payment=required;return (CardModel)choice;}).ToArray();
        if(choices.Length==0||!Live)return null;
        var selected=(await CardSelectCmd.FromSimpleGrid(ctx,choices,p,new CardSelectorPrefs(ModelDb.Card<WearPaymentChoice>().ChoicePrompt,0,1))).FirstOrDefault();
        return (selected as WearPaymentChoice)?.Enemy;
    }
    public static async Task<bool> ExhaustFromHand(PlayerChoiceContext ctx,CardModel card)
    {
        if(!Live||card.Pile?.Type!=PileType.Hand)return false;
        var state=State(card.Owner);int before=state.ExhaustCounts.GetValueOrDefault(card);
        await CardCmd.Exhaust(ctx,card);
        return state.ExhaustCounts.GetValueOrDefault(card)>before;
    }
    public static void FreeThisTurn(CardModel card)=>card.EnergyCost.SetThisTurn(0);
    public static CardModel[] DiscountCandidates(Player p)=>Hand(p).Where(c=>!c.EnergyCost.CostsX&&c.EnergyCost.GetAmountToSpend()>0).ToArray();
    public static async Task DiscardFromHand(PlayerChoiceContext ctx,Player p,CardModel source,Func<CardModel,bool>? filter,int min,int max)
    {
        bool Candidate(CardModel c)=>c!=source&&(filter?.Invoke(c)??true);
        int count=Hand(p).Count(Candidate);
        if(count==0||max<=0||!Live)return;
        var prefs=new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt,Math.Min(min,count),Math.Min(max,count));
        foreach(var card in await CardSelectCmd.FromHandForDiscard(ctx,p,prefs,Candidate,source))
            if(card.Pile?.Type==PileType.Hand)await CardCmd.Discard(ctx,card);
    }
    public static async Task CreateEdicts(PlayerChoiceContext ctx,Player p,int count)
    {
        for(int i=0;i<count&&Live&&p.Creature.IsAlive;i++)
            await CardPileCmd.AddGeneratedCardToCombat(p.Creature.CombatState!.CreateCard<DelayEdict>(p),PileType.Hand,p);
    }
    public static async Task WearChanged(PlayerChoiceContext ctx,Player p,Creature enemy)
    {
        if(!Live||!enemy.IsAlive||!p.Creature.IsAlive)return;
        foreach(var listener in State(p).WearBlockListeners.Where(x=>x.Enemy==enemy).ToArray())
        {
            int triggers=listener.Loss.Observe(DeathMechanics.Wear(enemy));
            if(triggers>0)await CreatureCmd.GainBlock(p.Creature,(decimal)triggers*listener.Block,ValueProp.Unpowered,null);
        }
    }
    public static async Task CreateContracts(PlayerChoiceContext ctx,Player p,int count,PileType pile=PileType.Discard,bool free=false)
    {
        if(!Live||!p.Creature.IsAlive||count<=0)return;
        if(count>0)RonovaPresentation.Emit("contract",p.Creature);
        var generated=new List<CardPileAddResult>();
        for(int i=0;i<count;i++)
        {
            if(!Live||!p.Creature.IsAlive)break;
            CardModel contract=ConvertFirstContract(p)
                ?p.Creature.CombatState!.CreateCard<LifeContract>(p)
                :p.Creature.CombatState!.CreateCard<DeathContract>(p);
            // The native generation hook sees this card too. It must not count
            // one generation twice or skip a later upgraded copy's allowance.
            if(free)FreeThisTurn(contract);
            State(p).HandledContractGenerations.Add(contract);
            generated.Add(await CardPileCmd.AddGeneratedCardToCombat(contract,pile,p));
            ModEntry.Log.Info($"ContractCreated {contract.Id}");
        }
        // Same native reveal-and-fly path used by Turbo / Overclock. Passing the
        // add result preserves the actual destination, including a full hand.
        CardCmd.PreviewCardPileAdd(generated);
        if(generated.Any(result=>result.success))await Cmd.Wait(0.5f);
    }
    public static async Task ActivelyRepaid(PlayerChoiceContext ctx,DeathContract contract)
    {
        var p=contract.Owner;var s=State(p);
        s.RepaidCards.Add(contract);
        RefreshSettlementPreviews(p);
        s.Repaid++;
        RonovaPresentation.Emit("repay",p.Creature);
        ModEntry.Log.Info($"DeathContractActivelyRepaid count={s.Repaid}");
        if(!Live)return;
        // 偿付之律：每回合第一次履约→1能量+格挡
        var laws=p.Creature.Powers.OfType<RepaymentLawPower>().Where(power=>power.Amount>0).ToArray();
        if(laws.Length>0&&s.Repaid==1)
        {await PlayerCmd.GainEnergy(laws.Sum(power=>(decimal)power.Amount),p);await CreatureCmd.GainBlock(p.Creature,laws.Length*4,ValueProp.Unpowered,null);RonovaPresentation.Emit("trigger_repayment",p.Creature);}
        // 履约回响：每次主动履约→全体敌人磨损
        if(p.Creature.GetPower<FulfillmentEchoPower>() is {} echo)
            foreach(var e in p.Creature.CombatState!.Enemies.Where(x=>x.IsAlive).ToArray())
                await DeathMechanics.ApplyWear(ctx,e,echo.Amount,contract);
        foreach(var c in Hand(p))c.InvokeEnergyCostChanged();
    }
    public static async Task Breach(PlayerChoiceContext ctx,DeathContract contract,bool nativeTurnEnd=false)
    {
        // Native hand-end effects move their card to Play before calling the
        // effect. Late contracts are still settled from Hand by BeforeFlush.
        if(contract.Pile?.Type!=(nativeTurnEnd?PileType.Play:PileType.Hand)||!Live)return;
        var p=contract.Owner;var s=State(p);
        if(!s.BreachedCards.Add(contract))return;
        RonovaPresentation.Emit("breach",p.Creature);
        int hp=p.Creature.CurrentHp;
        await DeathMechanics.FixedLoss(ctx,p,3,false);
        ModEntry.Log.Info("DeathContractBreachedAtEndTurn");
        if(!nativeTurnEnd&&contract.Pile?.Type==PileType.Hand&&Live)
        {
            s.RepayInProgress=true;
            try{await CardCmd.Exhaust(ctx,contract);}finally{s.RepayInProgress=false;}
        }
    }
    public static async Task BeginTurn(PlayerChoiceContext ctx,Player p)
    {
        var s=State(p);s.HadEnemyReturnThisTurn=false;s.ContractsExhaustedThisTurn=0;s.Repaid=0;s.ContractGiftUsed=false;s.ContractsGeneratedThisTurn=0;s.HandledContractGenerations.Clear();
        DeathMechanics.Player(p).StagnationUsed=false;
        DeathMechanics.Player(p).UndyingBlockUsed=false;
        s.ConsumedThisTurn=0;s.TermsConsumedUsed=false;s.WearConsumedThisTurn=false;s.WearConsumedThisTurnAmount=0;s.WearRefunds.Clear();s.ActiveCardPlays.Clear();s.SetupPlays.Clear();s.BoundaryPlays.Clear();s.GiftPlays.Clear();s.RepaidCards.Clear();s.BreachedCards.Clear();s.TomorrowsUsed.Clear();
        RefreshFlurryPreviews(p);
        if(p.Creature.CombatState is {} combat)
            foreach(var enemy in combat.Enemies)DeathMechanics.Enemy(enemy).RefundedWearForSoul=0;
        s.TurnEvents.Reset();s.FirstAttackTargets.Clear();
        s.NextAttack.Reset();
        await PowerCmd.Remove<NextAttackDoublePower>(p.Creature);
        s.WearBlockListeners.Clear();s.Protected=false;s.ProtectionSource=null;s.DelayNextHit=false;
        await PowerCmd.Remove<RefuseDeathPower>(p.Creature);
    }
    public static async Task StartTurnBenefits(PlayerChoiceContext ctx,Player p)
    {
        var s=State(p);int energy=s.SavedEnergy+s.NextEnergy,draw=s.NextDraw,contracts=s.NextContracts,edicts=s.NextEdicts;
        s.SavedEnergy=0;s.NextEnergy=0;s.NextDraw=0;s.NextContracts=0;s.NextEdicts=0;
        int block=s.NextBlock;s.NextBlock=0;
        if(Live&&p.Creature.IsAlive&&p.Creature.GetPower<RebornPower>() is {} reborn)
        {await CreatureCmd.GainBlock(p.Creature,reborn.Amount,ValueProp.Unpowered,null);RonovaPresentation.Emit("trigger_rebirth",p.Creature);}
        var free=s.PendingFreeCards.ToArray();s.PendingFreeCards.Clear();
        foreach(var card in free)if(card.Pile?.Type==PileType.Hand&&!card.EnergyCost.CostsX&&card.EnergyCost.GetAmountToSpend()>0)card.EnergyCost.AddThisTurn(-1);
        if(block>0)await CreatureCmd.GainBlock(p.Creature,block,ValueProp.Move,null);
        if(energy>0){await PlayerCmd.GainEnergy(energy,p);RonovaPresentation.Emit("trigger_energy",p.Creature);}
        if(draw>0)await CardPileCmd.Draw(ctx,draw,p);
        await CreateContracts(ctx,p,contracts);
        await CreateEdicts(ctx,p,edicts);
        if(Live&&p.Creature.GetPower<RequiemPower>() is {} requiem)
            await RecoverRequiem(ctx,p,requiem.Amount,s.RequiemUpgradedStacks);
    }
    public static async Task RecoverRequiem(PlayerChoiceContext ctx,Player p,int stacks,int discountedStacks)
    {
        for(int i=0;i<stacks&&Live;i++)
        {
            var candidates=PileType.Discard.GetPile(p).Cards.ToArray();
            if(candidates.Length==0)break;
            var prompt=new MegaCrit.Sts2.Core.Localization.LocString("cards",i<discountedStacks
                ?"RONOVA-ALL_THINGS_DECAY.selectionScreenPromptDiscounted"
                :"RONOVA-ALL_THINGS_DECAY.selectionScreenPrompt");
            var actual=(await CardSelectCmd.FromSimpleGrid(ctx,candidates,p,new CardSelectorPrefs(prompt,1,1))).FirstOrDefault();
            if(!Live)break;
            if(actual==null||!candidates.Contains(actual)||actual.Owner!=p||actual.Pile?.Type!=PileType.Discard)continue;
            await CardPileCmd.Add(actual,PileType.Hand);
            if(i<discountedStacks&&actual.Pile?.Type==PileType.Hand&&!actual.EnergyCost.CostsX)
                actual.EnergyCost.AddThisTurn(-1);
            if(actual.Pile?.Type==PileType.Hand)RonovaPresentation.Emit("trigger_requiem",p.Creature);
        }
    }
    public static async Task EndTurn(PlayerChoiceContext ctx,Player p)
    {
        var s=State(p);
        var seals=p.Creature.Powers.OfType<SealedLifePower>().Where(power=>power.Amount>0).ToArray();
        if(seals.Length>0)
        {
            s.SavedEnergy=CombatRules.SavedEnergy(p.PlayerCombatState!.Energy,seals.Sum(power=>power.Amount));
            if(s.SavedEnergy>0)
            {
                await PlayerCmd.LoseEnergy(s.SavedEnergy,p);
                foreach(var seal in seals)if(s.SealRewards.Add(seal))s.NextEdicts++;
                RonovaPresentation.Emit("trigger_archive",p.Creature);
            }
        }
        s.NextAttack.Reset();await PowerCmd.Remove<NextAttackDoublePower>(p.Creature);
        s.WearBlockListeners.Clear();s.WearRefunds.Clear();
    }
    /// <summary>
    /// 统一的"消耗一张牌"事件入口。死契三态在这里区分：
    /// 主动打出（履约）→ 已由 ActivelyRepaid 标记，不计销契；被其它牌消耗 → 销契；回合末留手 → 违约（走 Breach）。
    /// </summary>
    public static async Task CardConsumed(PlayerChoiceContext ctx,Player p,CardModel card)
    {
        if(card.Owner!=p)return;
        var s=State(p);
        bool isContract=card is DeathContract;
        bool breached=isContract&&s.BreachedCards.Remove(card);
        bool repaid=isContract&&s.RepaidCards.Remove(card);
        var activeSource=s.ActiveCardPlays.LastOrDefault()?.Card;
        bool cancelled=isContract&&!breached&&!s.RepayInProgress&&!repaid;
        bool consumedByOther=isContract&&!breached&&!s.RepayInProgress&&!repaid&&activeSource is not null&&activeSource!=card;
        RefreshSettlementPreviews(p);
        s.ExhaustCounts[card]=s.ExhaustCounts.GetValueOrDefault(card)+1;
        if(isContract)s.ContractsExhaustedThisTurn++;
        s.ConsumedThisTurn++;s.ConsumedTotal++;
        RefreshFlurryPreviews(p);
        if(!Live)return;
        if(cancelled)ModEntry.Log.Info("DeathContractConsumedNotRepaid");
        var gifts=p.Creature.Powers.OfType<BreachGiftPower>().Where(power=>power.Amount>0).ToArray();
        if(consumedByOther&&p.Creature.CombatState!.CurrentSide==CombatSide.Player&&gifts.Length>0&&ClaimCardReward(p,activeSource!,s.GiftPlays))
        {
            await PlayerCmd.GainEnergy(gifts.Length,p);
            int draws=gifts.Count(power=>power.Amount>1);
            if(draws>0)await CardPileCmd.Draw(ctx,draws,p);
            RonovaPresentation.Emit("trigger_contract_gift",p.Creature);
            ModEntry.Log.Info($"ContractGift consumed={card.Id} copies={gifts.Length} upgraded={draws}");
        }
        // 生契仍触发通用消耗效果，但不推进轮回法则，避免多层能力自循环。
        if(card is not LifeContract&&p.Creature.HasPower<RecurrenceLawPower>())
        {
            for(int i=0;i<s.RecurrenceStacks.Count;i++)
            {
                var layer=s.RecurrenceStacks[i];
                layer.Progress++;
                if(layer.Progress>=layer.Threshold)
                {
                    layer.Progress-=layer.Threshold;
                    var life=p.Creature.CombatState!.CreateCard<LifeContract>(p);
                    await CardPileCmd.AddGeneratedCardToCombat(life,PileType.Hand,p);
                    if(life.Pile?.Type==PileType.Hand)RonovaPresentation.Emit("trigger_cycle",p.Creature);
                }
                s.RecurrenceStacks[i]=layer;
            }
        }
        // Snapshot all copies together. One shared turn gate prevents reentrant
        // draws or a late second copy from granting another reward this turn.
        var terms=p.Creature.Powers.OfType<DeathTermsPower>().Where(power=>power.Amount>0).ToArray();
        if(p.Creature.CombatState!.CurrentSide==CombatSide.Player&&terms.Length>0&&!s.TermsConsumedUsed)
        {
            s.TermsConsumedUsed=true;
            await CreatureCmd.GainBlock(p.Creature,terms.Sum(power=>(decimal)power.Amount),ValueProp.Unpowered,null);
            await CardPileCmd.Draw(ctx,terms.Length,p);
            RonovaPresentation.Emit("trigger_terms",p.Creature);
        }
    }
    public static bool CanProtectDamage(Player p,decimal loss)
    {
        var s=State(p);
        return s.Protected&&loss>=p.Creature.CurrentHp&&p.Creature.CurrentHp>0;
    }
    public static void CommitProtection(Player p)
    {
        var s=State(p);
        if(!s.Protected)return;
        s.Protected=false;s.ProtectionPending=true;
    }
    public static decimal ProtectDamage(Player p,decimal loss)
    {
        if(!CanProtectDamage(p,loss))return loss;
        CommitProtection(p);
        return CombatRules.SurviveDamage(p.Creature.CurrentHp,loss);
    }
    public static async Task FinishProtection(PlayerChoiceContext ctx,Player p)
    {
        var s=State(p);if(!s.ProtectionPending)return;s.ProtectionPending=false;
        await PowerCmd.Remove<RefuseDeathPower>(p.Creature);await CreateContracts(ctx,p,2);
    }
    public static void Delay(Player p,decimal amount)
    {var s=DeathMechanics.Player(p);s.Debt.Record(amount,s.Turn);DebtDisplay.Sync(p);if(amount>0)RonovaPresentation.Emit("contract",p.Creature);ModEntry.Log.Info($"DelayedDamageCreated {amount}");}
    public static async Task ResolveDebt(PlayerChoiceContext ctx,Player p,bool all=false)
    {
        var s=DeathMechanics.Player(p);int amount=all?s.Debt.TakeAll():s.Debt.Take(s.Turn);
        DebtDisplay.Sync(p);
        if(amount>0)
        {
            RonovaPresentation.Emit("verdict",p.Creature,tier:1);
        }
        // The amount is already finalized by the attack that created the debt.
        // Keep fixed settlement (avoid applying damage modifiers twice), while
        // adding the native floating number and hit spark for this delayed hit.
        await DeathMechanics.FixedLossWithVfx(ctx,p,amount,true);
        if(amount>0)ModEntry.Log.Info($"DelayedDamageResolved {amount}");
    }
}


