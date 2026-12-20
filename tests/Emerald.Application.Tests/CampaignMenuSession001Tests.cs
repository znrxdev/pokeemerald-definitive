using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignMenuSession001Tests
{
    private static ApplicationGameState State(bool mon=true)
    {
        var r=new Sfc32Random(1);var party=new PartyState();
        if(mon){party.Add(CampaignBattleRules.Create(SpeciesId.Mudkip,5,ref r) with{OriginalTrainerId=123,Nickname="MUDDY"});party.SelectActive(0);}
        return new(party,r.Capture(),new(3000),InventoryState.CreateSourcePockets());
    }
    private static void Press(CampaignMenuSession m,CampaignMenuCommand key)=>Assert.True(m.Handle(m.Snapshot.Revision,key));
    private static void Pick(CampaignMenuSession m,string text)
    {
        for(int i=0;i<20&&m.Snapshot.Entries[m.Snapshot.Selection]!=text;i++)Press(m,CampaignMenuCommand.Down);
        Assert.Equal(text,m.Snapshot.Entries[m.Snapshot.Selection]);Press(m,CampaignMenuCommand.Confirm);
    }
    private static PartyPokemon MedicineTarget() => PartyPokemon.Create(42,
        new(SpeciesId.Mudkip, 30, ExperienceTables.MediumSlow(30), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1),
        [new((int)MoveId.Tackle, 35, 35)]);

    [Fact]
    public void MatchCallRequiresDevonAndRegistersStoneThroughTheEventMenu()
    {
        var flags = new HashSet<string>();
        var state = State();
        var menu = new CampaignMenuSession(state, () => true, hasFlag: flags.Contains)
        {
            SetPokenavFlag = flag => flags.Add(flag)
        };
        var rng = state.RandomState;
        menu.OpenField();
        Assert.DoesNotContain("POKéNAV", menu.Snapshot.Entries);
        Press(menu, CampaignMenuCommand.Cancel);

        flags.Add("FLAG_SYS_POKENAV_GET");
        menu.OpenField();
        Pick(menu, "POKéNAV");
        Pick(menu, "MATCH CALL");
        Assert.Equal("Notice", menu.Page);
        Press(menu, CampaignMenuCommand.Cancel);
        Press(menu, CampaignMenuCommand.Cancel);
        Press(menu, CampaignMenuCommand.Cancel);

        flags.Add("FLAG_HAS_MATCH_CALL");
        Assert.False(menu.Execute("devon", "PokenavStartTutorial"));
        Pick(menu, "POKéNAV");
        Assert.True(menu.Execute("devon", "PokenavStartTutorial"));
        Assert.Equal(3, menu.SourceMenuResult);

        Assert.False(menu.Execute("devon", "PokenavTutorial"));
        Press(menu, CampaignMenuCommand.Cancel);
        Assert.Equal("PokenavTutorial", menu.Page);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal(new[] { "MR. STONE", "CANCEL" }, menu.Snapshot.Entries);
        Pick(menu, "MR. STONE");
        Pick(menu, "CALL");
        Assert.Contains("FLAG_ENABLE_MR_STONE_POKENAV", flags);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.True(menu.Execute("devon", "PokenavTutorial"));

        flags.Add("FLAG_FORGE_legacy-route104:registered-steven-pokenav");
        menu.OpenField();
        Pick(menu, "POKéNAV");
        Pick(menu, "MATCH CALL");
        Assert.Contains("STEVEN", menu.Snapshot.Entries);
        Assert.DoesNotContain("DAD", menu.Snapshot.Entries);
        Assert.Equal(rng, state.RandomState);
    }


    [Theory]
    [InlineData(9, 0, CampaignMenuCommand.Confirm)]
    [InlineData(10, 1, CampaignMenuCommand.Cancel)]
    [InlineData(20, 2, CampaignMenuCommand.Confirm)]
    public void PremierBonusRunsAfterPurchaseAcknowledgementOnce(int quantity, int bonus, CampaignMenuCommand ack)
    {
        var state = State();
        state.Wallet.AddCapped(3000);
        var rng = state.RandomState;
        var menu = new CampaignMenuSession(state, () => true);
        Assert.False(menu.Execute("shop", "Mart"));
        Press(menu, CampaignMenuCommand.Confirm);
        Press(menu, CampaignMenuCommand.Confirm);
        for (int i = 1; i < quantity; i++) Press(menu, CampaignMenuCommand.Up);
        Press(menu, CampaignMenuCommand.Confirm);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal("Here you go!\nThank you very much.", menu.Snapshot.Commerce!.Message);
        Assert.Equal(quantity, state.Inventory.Count(ItemId.PokeBall));
        Assert.Equal(0, state.Inventory.Count(ItemId.PremierBall));
        long acknowledgement = menu.Snapshot.Revision;
        Press(menu, ack);
        Assert.False(menu.Handle(acknowledgement, ack));
        Assert.Equal(bonus, state.Inventory.Count(ItemId.PremierBall));
        if (bonus > 0)
        {
            Assert.Equal(bonus == 1 ? "I'll throw in a PREMIER BALL, too." :
                "I'll throw in 2 PREMIER BALLS, too.", menu.Snapshot.Commerce!.Message);
            Press(menu, CampaignMenuCommand.Confirm);
        }
        Assert.Equal("Buy", menu.Page);
        Assert.Equal(bonus, state.Inventory.Count(ItemId.PremierBall));
        Assert.Equal((uint)(6000 - 200 * quantity), state.Wallet.Money);
        Assert.Equal(rng, state.RandomState);
    }
    [Fact]public void EmptyPartyHasNoFictitiousPokemonMenuAndCancelledBagSpendsNothing()
    {
        var s=State(false);var m=new CampaignMenuSession(s,()=>false);m.OpenField();var r=s.RandomState;
        Assert.DoesNotContain("POKéMON",m.Snapshot.Entries);Pick(m,"BAG");Assert.Equal(new[]{"CANCEL"},m.Snapshot.Entries);
        Press(m,CampaignMenuCommand.Cancel);Press(m,CampaignMenuCommand.Cancel);Assert.False(m.IsOpen);Assert.Equal(r,s.RandomState);Assert.Equal(0,s.Party.Count);
    }
    [Fact]public void SummaryPagesReadActualIdentityStatsNatureAbilityMovesAndReturnWithoutMutation()
    {
        var s=State();var m=new CampaignMenuSession(s,()=>false);string before=JsonSerializer.Serialize(s.Party.Snapshot());var r=s.RandomState;
        m.OpenField();Pick(m,"POKéMON");Press(m,CampaignMenuCommand.Confirm);Pick(m,"SUMMARY");
        Assert.Contains("MUDDY",m.Snapshot.Title);Assert.Contains("OT ID 123",m.Snapshot.Details);Assert.Contains("ABILITY TORRENT",m.Snapshot.Details);
        Press(m,CampaignMenuCommand.Right);Assert.Contains($"HP {s.Party.Active!.CurrentHp}/{s.Party.Active.MaxHp}",m.Snapshot.Details);
        Press(m,CampaignMenuCommand.Right);Assert.Contains(m.Snapshot.Details,line=>line.Contains("Tackle"));
        Press(m,CampaignMenuCommand.Cancel);Assert.Equal("Party",m.Page);Assert.Equal(before,JsonSerializer.Serialize(s.Party.Snapshot()));Assert.Equal(r,s.RandomState);
    }
    [Fact]public void PcWithdrawalUsesOriginalSourceOwnerAndCanBeDepositedAgainThroughMenus()
    {
        var s=State();s.PcItems.TryAdd(ItemId.Potion,1);var m=new CampaignMenuSession(s,()=>false);var r=s.RandomState;
        Assert.False(m.Execute("pc1","BedroomPC"));Pick(m,"ITEM STORAGE");Pick(m,"WITHDRAW ITEM");Press(m,CampaignMenuCommand.Confirm);
        Assert.Equal("Notice",m.Page);Assert.Equal("Withdrew 1\nPotion.",m.Snapshot.Commerce!.Message);
        Assert.Equal(1,s.Inventory.Count(ItemId.Potion));Assert.Empty(s.PcItems.Snapshot());
        Press(m,CampaignMenuCommand.Confirm);Press(m,CampaignMenuCommand.Cancel);Pick(m,"DEPOSIT ITEM");Press(m,CampaignMenuCommand.Confirm);
        Assert.Equal("Notice",m.Page);Assert.Equal("Deposited 1\nPotion.",m.Snapshot.Commerce!.Message);
        Assert.Equal(0,s.Inventory.Count(ItemId.Potion));Assert.Equal(1u,s.PcItems.Count(ItemId.Potion));Assert.Equal(r,s.RandomState);
        Press(m,CampaignMenuCommand.Confirm);Press(m,CampaignMenuCommand.Cancel);Press(m,CampaignMenuCommand.Cancel);Pick(m,"TURN OFF");Assert.False(m.IsOpen);Assert.True(m.Execute("pc1","BedroomPC"));
    }
    [Theory]
    [InlineData("WITHDRAW ITEM")]
    [InlineData("TOSS ITEM")]
    public void EmptyPcShowsTheSourceFieldMessage(string action)
    {
        var menu = new CampaignMenuSession(State(), () => false);
        Assert.False(menu.Execute("empty-pc", "BedroomPC"));
        Pick(menu, "ITEM STORAGE");
        Pick(menu, action);
        Assert.Equal("PcNotice", menu.Page);
        Assert.Equal("There are no items.", menu.Snapshot.SourcePcMessage);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal("ItemStorage", menu.Page);
    }

    [Fact]public void ShopQuantityNoAndYesAreAtomicAndBasicStockDoesNotExposeBalls()
    {
        var s=State();var m=new CampaignMenuSession(s,()=>false);Assert.False(m.Execute("shop1","Mart"));Pick(m,"BUY");Assert.DoesNotContain(m.Snapshot.Entries,e=>e.Contains("Ball"));
        Press(m,CampaignMenuCommand.Confirm);Press(m,CampaignMenuCommand.Up);Press(m,CampaignMenuCommand.Confirm);Pick(m,"NO");Assert.Equal(3000u,s.Wallet.Money);Assert.Empty(s.Inventory.Snapshot());
        Press(m,CampaignMenuCommand.Confirm);Press(m,CampaignMenuCommand.Up);Press(m,CampaignMenuCommand.Confirm);Pick(m,"YES");Assert.Equal(2600u,s.Wallet.Money);Assert.Equal(2,s.Inventory.Count(ItemId.Potion));
    }

    [Theory]
    [InlineData(ItemId.Potion, PrimaryStatusCondition.None)]
    [InlineData(ItemId.Antidote, PrimaryStatusCondition.ToxicPoison)]
    [InlineData(ItemId.ParalyzeHeal, PrimaryStatusCondition.Paralysis)]
    [InlineData(ItemId.Awakening, PrimaryStatusCondition.Sleep)]
    public void OldaleMedicineUsesTheSamePurchasedStackInFieldAndWildBattle(ItemId item, PrimaryStatusCondition status)
    {
        var state = State();
        var random = new Sfc32Random(42);
        var reserve = MedicineTarget();
        state.Party.Add(reserve);
        var shop = new CampaignItemServices(state);
        Assert.True(shop.BuyOldale(item, 2, adventureStarted:false).Accepted);
        Assert.Equal(2600u, state.Wallet.Money);
        var before = state.RandomState;
        var originalStatus = new PersistentStatus(status,
            status == PrimaryStatusCondition.ToxicPoison ? (byte)1 : (byte)0,
            status == PrimaryStatusCondition.Sleep ? (byte)2 : (byte)0);
        var injured = reserve with { CurrentHp = item == ItemId.Potion ? (ushort)(reserve.MaxHp - 25) : reserve.MaxHp,
            Status = originalStatus };
        state.Party.UpdateSlot(1, _ => injured);

        var field = new CampaignMenuSession(state, () => false);
        field.OpenField();
        Pick(field, "BAG");
        Press(field, CampaignMenuCommand.Confirm);
        Pick(field, "USE");
        Press(field, CampaignMenuCommand.Down);
        Press(field, CampaignMenuCommand.Confirm);
        Assert.Equal(1, state.Inventory.Count(item));
        Assert.Equal(PrimaryStatusCondition.None, state.Party.Slots[1]!.Status.Condition);
        Assert.Equal(item == ItemId.Potion ? reserve.MaxHp - 5 : reserve.MaxHp, state.Party.Slots[1]!.CurrentHp);
        Assert.Equal(before, state.RandomState);

        state.Party.UpdateSlot(1, _ => injured);
        var opponent = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Wurmple, 2, ref random);
        var battle = new EncounterBattleSession("oldale-medicine", state, opponent, new(0,0));
        var wild = new EncounterBattleMenu(battle);
        void Command(CampaignBattleCommand command) => Assert.True(wild.Handle(battle.Id, wild.Snapshot.Revision, command));
        Command(CampaignBattleCommand.Right);
        Command(CampaignBattleCommand.Confirm);
        Assert.Equal("Bag", wild.Phase);
        Assert.Equal(item,wild.Snapshot.BattleBag!.Items.Single().Id);
        Command(CampaignBattleCommand.Confirm);
        Assert.Equal(new[]{"USE","CANCEL"},wild.Snapshot.BattleBag!.Entries);
        Command(CampaignBattleCommand.Confirm);
        Assert.Equal("Target", wild.Phase);
        Command(CampaignBattleCommand.Right);
        Command(CampaignBattleCommand.Confirm);
        var result = Assert.Single(wild.Results);
        Assert.True(result.Accepted, result.Reason);
        Assert.True(result.Turn!.Value.Opponent.Executed);
        Assert.Equal(0, state.Inventory.Count(item));
        Assert.Equal(PrimaryStatusCondition.None, state.Party.Slots[1]!.Status.Condition);
        Assert.Equal(item == ItemId.Potion ? reserve.MaxHp - 5 : reserve.MaxHp, state.Party.Slots[1]!.CurrentHp);
        Assert.Equal(reserve.Personality, state.Party.Slots[1]!.Personality);
    }

    [Fact]
    public void PokeballUsesTheSourceFieldPocketActionsAfterTheShopUnlocks()
    {
        var state = State();
        var shop = new CampaignItemServices(state);
        Assert.False(shop.BuyOldale(ItemId.PokeBall, 1, adventureStarted:false).Accepted);
        Assert.True(shop.BuyOldale(ItemId.PokeBall, 1, adventureStarted:true).Accepted);
        var field = new CampaignMenuSession(state, () => true);
        field.OpenField();
        Pick(field, "BAG");
        Press(field, CampaignMenuCommand.Right);
        Press(field, CampaignMenuCommand.Confirm);
        Assert.Equal("BagAction", field.Page);
        Assert.Equal(new[]{"GIVE","","TOSS","CANCEL"}, field.Snapshot.Entries);
        Press(field, CampaignMenuCommand.Right);
        Assert.Equal(0, field.Snapshot.Selection);
        Press(field, CampaignMenuCommand.Cancel);
        Assert.Equal(1, state.Inventory.Count(ItemId.PokeBall));
    }

    [Theory]
    [InlineData(ItemId.Potion, PrimaryStatusCondition.None)]
    [InlineData(ItemId.Antidote, PrimaryStatusCondition.Poison)]
    [InlineData(ItemId.ParalyzeHeal, PrimaryStatusCondition.Paralysis)]
    [InlineData(ItemId.Awakening, PrimaryStatusCondition.Sleep)]
    public void OldaleMedicineIsConsumedOnceDuringTheRealRivalItemTurn(ItemId item, PrimaryStatusCondition status)
    {
        var state = State();
        var random = new Sfc32Random(42);
        var reserve = MedicineTarget();
        state.Party.Add(reserve);
        Assert.True(new CampaignItemServices(state).BuyOldale(item, 1, adventureStarted:false).Accepted);
        var rival = new TrainerBattleSession(state.Party, "TRAINER_MAY_ROUTE_103_MUDKIP");
        var initialRng = random.Capture();
        Assert.False(rival.UsePlayerItem(state.Inventory, item, 1, -1, ref random).Accepted);
        Assert.Equal(initialRng, random.Capture());
        Assert.Equal(1, state.Inventory.Count(item));
        var injured = reserve with { CurrentHp = item == ItemId.Potion ? (ushort)(reserve.MaxHp - 5) : reserve.MaxHp,
            Status = new(status, 0, status == PrimaryStatusCondition.Sleep ? (byte)2 : (byte)0) };
        state.Party.UpdateSlot(1, _ => injured);
        var turn = rival.UsePlayerItem(state.Inventory, item, 1, -1, ref random);
        Assert.True(turn.Accepted, turn.Reason);
        Assert.True(turn.Turn!.Value.Opponent.Executed);
        Assert.Equal(0, state.Inventory.Count(item));
        Assert.Equal(reserve.MaxHp, state.Party.Slots[1]!.CurrentHp);
        Assert.Equal(PrimaryStatusCondition.None, state.Party.Slots[1]!.Status.Condition);
    }

    [Fact]
    public void PcListInsertsPhysicalStacksAndTossNeedsConfirmation()
    {
        var s=State();
        Assert.True(s.PcItems.TryAdd(ItemId.Potion,1001));
        Assert.True(s.PcItems.TryAdd(ItemId.Antidote,1));
        var m=new CampaignMenuSession(s,()=>false);
        Assert.False(m.Execute("pc-commerce","BedroomPC"));
        Pick(m,"ITEM STORAGE");
        Pick(m,"TOSS ITEM");
        Press(m,CampaignMenuCommand.Down);
        Press(m,CampaignMenuCommand.Select);
        Press(m,CampaignMenuCommand.Down);
        Press(m,CampaignMenuCommand.Down);
        Press(m,CampaignMenuCommand.Confirm);
        Assert.Equal(new[]{new InventoryStack(ItemId.Potion,999),new(ItemId.Antidote,1),new(ItemId.Potion,2)},
            s.PcItems.Snapshot());
        Press(m,CampaignMenuCommand.Confirm);
        Assert.Equal("Quantity",m.Page);
        Press(m,CampaignMenuCommand.Confirm);
        Assert.Equal("Confirm",m.Page);
        Assert.Equal(1001u,s.PcItems.Count(ItemId.Potion));
        Pick(m,"NO");
        Assert.Equal(1001u,s.PcItems.Count(ItemId.Potion));
        Assert.Equal(2,m.Snapshot.Selection);
        Press(m,CampaignMenuCommand.Confirm);
        Press(m,CampaignMenuCommand.Confirm);
        Pick(m,"YES");
        Assert.Equal(1000u,s.PcItems.Count(ItemId.Potion));
        Assert.Equal("Threw away 1\nPotion.",m.Snapshot.Commerce!.Message);
    }
    [Theory][InlineData(ItemId.Antidote,PrimaryStatusCondition.Poison)][InlineData(ItemId.Antidote,PrimaryStatusCondition.ToxicPoison)][InlineData(ItemId.Awakening,PrimaryStatusCondition.Sleep)]
    public void SourceMedicineUsesExistingBattleEffectInFieldAndRespectsFaintedAndWrongStatus(ItemId item,PrimaryStatusCondition status)
    {
        var s=State();var mon=s.Party.Active! with{Status=new(status,status==PrimaryStatusCondition.ToxicPoison?(byte)1:(byte)0,status==PrimaryStatusCondition.Sleep?(byte)2:(byte)0)};
        Assert.True(BattleItemEffects.Apply(item,mon).Applied);Assert.Equal(PrimaryStatusCondition.None,BattleItemEffects.Apply(item,mon).Pokemon.Status.Condition);
        Assert.False(BattleItemEffects.Apply(item,mon with{CurrentHp=0}).Applied);Assert.False(BattleItemEffects.Apply(item,mon with{Status=default}).Applied);
    }
    [Fact]public void DynamicPcItemsRoundTripInNewCampaignWithoutInventingIdentity()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);var r=s.GameState.RandomState;var id=s.GameState.PlayerIdentity;
        Assert.True(new CampaignItemServices(s.GameState).Withdraw(0,1).Accepted);
        var folder=Path.Combine(Path.GetTempPath(),"CampaignPc001",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(folder);Assert.True(store.Save("pc.json",s).Success);
        var loaded=store.Load("pc.json",s);Assert.True(loaded.Success,loaded.Reason);Assert.Empty(loaded.Candidate!.GameState.PcItems.Snapshot());Assert.Equal(1,loaded.Candidate.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(r,loaded.Candidate.GameState.RandomState);Assert.Equal(id,loaded.Candidate.GameState.PlayerIdentity);
        using var json=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder,"pc.json")));
        Assert.Equal(GameSave.CurrentCompatibility, json.RootElement.GetProperty("compatibility").GetString());
        Assert.Equal(GameSave.CurrentSchema, json.RootElement.GetProperty("schemaVersion").GetInt32());
        var campaign = json.RootElement.GetProperty("state").GetProperty("campaign");
        Assert.Equal(JsonValueKind.Object, campaign.GetProperty("television").ValueKind);
        Assert.Equal(JsonValueKind.Object, campaign.GetProperty("dailyState").ValueKind);
        Assert.Equal((ushort)0, campaign.GetProperty("registeredKeyItem").GetUInt16());
        Assert.Equal(JsonValueKind.Object, campaign.GetProperty("pokedexPreferences").ValueKind);
    }
    [Fact]
    public void PartyGiveReplaceMoveTakeAndSwitchUseOnePartyAndBag()
    {
        var state = State();
        var rng = new Sfc32Random(2);
        var other = CampaignBattleRules.Create(SpeciesId.Treecko, 5, ref rng);
        state.Party.Add(other);
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 1));
        Assert.True(state.Inventory.TryAdd(ItemId.Antidote, 1));
        var random = state.RandomState;
        var menu = new CampaignMenuSession(state, () => false);

        menu.OpenField();
        Pick(menu, "POKéMON");
        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "ITEM");
        Pick(menu, "GIVE");
        Assert.Equal("GiveBag", menu.Page);
        Pick(menu, "Potion x1");
        Assert.Equal(ItemId.Potion, state.Party.Slots[0]!.HeldItem);
        Assert.Equal(0, state.Inventory.Count(ItemId.Potion));
        Press(menu, CampaignMenuCommand.Confirm);

        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "ITEM");
        Pick(menu, "GIVE");
        Pick(menu, "Antidote x1");
        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "NO");
        Assert.Equal(ItemId.Potion, state.Party.Slots[0]!.HeldItem);
        Assert.Equal(1, state.Inventory.Count(ItemId.Antidote));

        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "ITEM");
        Pick(menu, "GIVE");
        Pick(menu, "Antidote x1");
        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "YES");
        Assert.Equal(1, state.Inventory.Count(ItemId.Potion));
        Assert.Equal(0, state.Inventory.Count(ItemId.Antidote));
        Press(menu, CampaignMenuCommand.Confirm);

        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "ITEM");
        Pick(menu, "MOVE");
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal("MoveHeld", menu.Page);
        Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Null(state.Party.Slots[0]!.HeldItem);
        Assert.Equal(ItemId.Antidote, state.Party.Slots[1]!.HeldItem);
        Press(menu, CampaignMenuCommand.Confirm);

        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "SWITCH");
        Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal(other.Personality, state.Party.Slots[0]!.Personality);
        Assert.Equal(ItemId.Antidote, state.Party.Slots[0]!.HeldItem);
        Assert.Equal(1, menu.Snapshot.PartySelection);

        Press(menu, CampaignMenuCommand.Up);
        Press(menu, CampaignMenuCommand.Confirm);
        Pick(menu, "ITEM");
        Pick(menu, "TAKE");
        Assert.Null(state.Party.Slots[0]!.HeldItem);
        Assert.Equal(1, state.Inventory.Count(ItemId.Antidote));
        Assert.Equal(random, state.RandomState);
    }

    [Fact]
    public void SourceBagInsertionAndSortingPersistWithoutChangingStacks()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var bag = session.GameState.Inventory;
        Assert.True(bag.TryAdd(ItemId.Potion, 2));
        Assert.True(bag.TryAdd(ItemId.Antidote, 1));
        Assert.True(bag.TryAdd(ItemId.Awakening, 3));
        Assert.True(bag.TryRemove(ItemId.Antidote, 1));
        Assert.True(bag.TryAdd(ItemId.Antidote, 1));
        Assert.Equal(new[] { ItemId.Potion, ItemId.Awakening, ItemId.Antidote }, bag.Snapshot().Keys);
        var random = session.GameState.RandomState;
        var menu = session.Events!.Menus!;
        menu.OpenField();
        Pick(menu, "BAG");
        Press(menu, CampaignMenuCommand.Select);
        Assert.Equal("MoveBag", menu.Page);
        Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Right));
        Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal(new[] { ItemId.Awakening, ItemId.Antidote, ItemId.Potion }, bag.Snapshot().Keys);

        Press(menu, CampaignMenuCommand.Select);
        Press(menu, CampaignMenuCommand.Up);
        Press(menu, CampaignMenuCommand.Cancel);
        Assert.Equal(new[] { ItemId.Awakening, ItemId.Antidote, ItemId.Potion }, bag.Snapshot().Keys);

        Press(menu, CampaignMenuCommand.Start);
        Assert.Equal(new[] { "Name", "Type", "Amount", "CANCEL" }, menu.Snapshot.Entries);
        Press(menu, CampaignMenuCommand.Right);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal("BagSortNotice", menu.Page);
        Assert.Equal(new[] { ItemId.Potion, ItemId.Antidote, ItemId.Awakening }, bag.Snapshot().Keys);
        Press(menu, CampaignMenuCommand.Confirm);
        Press(menu, CampaignMenuCommand.Cancel);
        Press(menu, CampaignMenuCommand.Cancel);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "BagArrangement005", Guid.NewGuid().ToString("N")));
        var saved = store.Save("bag.json", session);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("bag.json", session);
        Assert.True(loaded.Success, loaded.Reason);
        Assert.Equal(bag.Snapshot().ToArray(), loaded.Candidate!.GameState.Inventory.Snapshot().ToArray());
        Assert.Equal(random, loaded.Candidate.GameState.RandomState);
    }

    [Fact]public void StaleCommandsAndCancelledTransactionsDoNotMutateActualState()
    {
        var s=State();var m=new CampaignMenuSession(s,()=>false);m.OpenField();long old=m.Snapshot.Revision;
        Press(m,CampaignMenuCommand.Down);Assert.False(m.Handle(old,CampaignMenuCommand.Confirm));Assert.Equal("Pause",m.Page);
        Assert.Empty(s.Inventory.Snapshot());Assert.Equal(3000u,s.Wallet.Money);
    }
}
