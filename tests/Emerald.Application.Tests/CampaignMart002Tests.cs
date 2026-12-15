using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignMart002Tests
{
    // Independent transcription of data/maps/*_Mart/scripts.inc and the
    // effective constants in include/constants/items.h.
    private static ItemId[] Stock(bool petalburg,bool expanded) =>
        (petalburg
            ? expanded
                ? new ushort[]{1,2,28,29,43,44,47,120,114,125,121,122,199}
                : new ushort[]{1,28,43,44,47,120,114,125,121,122,199}
            : expanded ? new ushort[]{1,28,43,44,47} : new ushort[]{28,43,44,47})
        .Select(id=>(ItemId)id).ToArray();
    private static ApplicationGameState State(uint money=3000) =>
        new(new(),new Sfc32Random(17).Capture(),new(money),InventoryState.CreateSourcePockets());
    private static void Press(CampaignMenuSession menu,CampaignMenuCommand command) =>
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));
    private static void SelectItem(CampaignMenuSession menu,ItemId item)
    {
        while(menu.Snapshot.Commerce!.Stock[menu.Snapshot.Selection].Item!=item)
            Press(menu,CampaignMenuCommand.Down);
        Press(menu,CampaignMenuCommand.Confirm);
    }
    private static string Corpus(string file) => Path.Combine(AppContext.BaseDirectory,"Petalburg002",file);

    [Theory]
    [InlineData(false,false)][InlineData(false,true)]
    [InlineData(true,false)][InlineData(true,true)]
    public void SourceClerksOpenTheOrderedStoreStockAndReturnControls(bool petalburg,bool expanded)
    {
        string name=petalburg?"PetalburgCity":"OldaleTown";
        string mapId=petalburg?"MAP_PETALBURG_CITY_MART":"MAP_OLDALE_TOWN_MART";
        var original=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            petalburg?Corpus("MartEvents.json"):Path.Combine(LegalNewGameTests.Root,"Events/campaign-services-001.json")),
            EventContentCatalog.JsonOptions)!;
        var map=petalburg?ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Corpus("Mart.json")))!):LegalNewGameTests.Content().Maps.Find(mapId)!;
        var world=new WorldState(mapId,1,5,Facing.Up,new WorldMapCatalogue([map]));
        if(expanded)world.SetFlag(petalburg?"FLAG_PETALBURG_MART_EXPANDED_ITEMS":"FLAG_ADVENTURE_STARTED");
        var owner=State();
        var content=new EventContentCatalog(original,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var objects=new NativeObjectRegistry();
        objects.EnterMap(mapId,world,map.Objects.Select(definition=>
        {
            using var json=JsonDocument.Parse(definition.RawJson);
            return new SourceObjectEvent(mapId,definition.LocalId,definition.GraphicsId,definition.X,definition.Y,
                Facing.Down,definition.MovementType,json.RootElement.GetProperty("script").GetString()!,"",name,definition.Flag);
        }));
        var events=new WorldEventSession(world,objects,content,owner,options:new(TextSpeed.Instant));
        var start=events.Interact(false);
        Assert.True(start.Accepted,start.Reason);
        for(int tick=1;tick<120 && events.Menus?.IsOpen!=true;tick++)
        {
            if(events.Snapshot.Dialogue is {} dialogue)
                Assert.True(events.Confirm(dialogue.ExecutionId,dialogue.Revision).Accepted);
            events.Tick(tick,null);
        }
        Assert.Equal(name+"_Mart_EventScript_Clerk",events.Snapshot.EventId);
        var menu=events.Menus!;
        Assert.Equal("Mart",menu.Page);
        Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(Stock(petalburg,expanded),menu.Snapshot.Commerce!.Stock.Select(row=>row.Item));
        var rng=owner.RandomState;
        Press(menu,CampaignMenuCommand.Cancel);
        Press(menu,CampaignMenuCommand.Confirm);
        Press(menu,CampaignMenuCommand.Cancel);
        for(int tick=120;tick<240 && events.IsActive;tick++)
        {
            events.Tick(tick,null);
            if(events.Snapshot.Dialogue is {} dialogue)
                Assert.True(events.Confirm(dialogue.ExecutionId,dialogue.Revision).Accepted);
        }
        Assert.False(events.IsActive);
        Assert.False(menu.EventOwned);
        Assert.Equal(rng,owner.RandomState);
        Assert.Empty(owner.Inventory.Snapshot());
    }

    [Theory]
    [InlineData("PetalburgCity_Mart_Pokemart_Basic", false)]
    [InlineData("OldaleTown_Mart_Pokemart_Expanded", false)]
    [InlineData("OldaleTown_Mart_Pokemart_Basic", true)]
    public void AShopScriptWithTheWrongMapOrStoryStageCannotOpenTheMenu(string label, bool expanded)
    {
        const string map = "MAP_OLDALE_TOWN_MART";
        var world = new WorldState(map, 1, 5, Facing.Up, LegalNewGameTests.Content().Maps);
        if (expanded) world.SetFlag("FLAG_ADVENTURE_STARTED");
        var owner = State();
        var clock = new WorldClock(() => 10_000);
        var services = new SourceSceneSpecials(world, new(clock), clock, new(world, owner), owner,
            new(), new(), new());
        var validElsewhere = SourceShopCatalog.GetInventory(label);
        var rng = owner.RandomState;

        Assert.Throws<NotSupportedException>(() => services.Execute("clerk", "Pokemart:" + label,
            JsonSerializer.Serialize(validElsewhere.Items)));

        Assert.False(services.Menus.IsOpen);
        Assert.Equal(rng, owner.RandomState);
        Assert.Equal(3000u, owner.Wallet.Money);
        Assert.Empty(owner.Inventory.Snapshot());
    }

    [Fact]
    public void RegisteredLabelCannotPublishAReorderedOrSubstitutedStockList()
    {
        var stock = SourceShopCatalog.Select("MAP_PETALBURG_CITY_MART", _ => true);
        var operation = new EventOperation(EventOpCode.Special, "Pokemart:" + stock.Label,
            Argument2: JsonSerializer.Serialize(stock.Items));

        Assert.Equal(Stock(true, true), SourceCampaignServiceLowering001.ReadPublishedPokemart(operation)
            .Select(ItemCatalog.ResolveRuntimeId));
        Assert.Throws<InvalidDataException>(() => SourceCampaignServiceLowering001.ValidatePublishedPokemart(
            operation with { Argument2 = JsonSerializer.Serialize(stock.Items.Reverse()) }));
        Assert.Throws<InvalidDataException>(() => SourceCampaignServiceLowering001.ValidatePublishedPokemart(
            operation with { Argument2 = JsonSerializer.Serialize(stock.Items.Skip(1)) }));
    }

    [Theory]
    [InlineData("MAP_OLDALE_TOWN_MART", 1)]
    [InlineData("MAP_PETALBURG_CITY_MART", 7)]
    public void ShopAndShoppingRecordUseTheSameRegisteredLocation(string map, byte section)
    {
        Assert.Equal(section, SourceShopCatalog.RegionSection(map));
        Assert.Equal(section, TelevisionRules.ShopSection(map));
    }

    [Fact]
    public void StockStaysBoundToItsOwnerUntilTheOriginalClerkResumes()
    {
        var state=State();
        bool expanded=false;
        var menu=new CampaignMenuSession(state,()=>expanded);
        Assert.False(menu.Execute("oldale","Mart"));
        expanded=true;
        Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(Stock(false,false),menu.Snapshot.Commerce!.Stock.Select(row=>row.Item));
        Assert.Throws<InvalidOperationException>(()=>menu.Execute("petalburg","Mart",Stock(true,false)));
        Assert.Throws<InvalidOperationException>(()=>menu.Execute("oldale","Mart",Stock(false,true)));
        menu.Abort("someone-else");
        Assert.Equal("Buy",menu.Page);
        menu.Abort("oldale");
        Assert.False(menu.IsOpen);
        Assert.False(menu.Execute("petalburg","Mart",Stock(true,false)));
        Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(11,menu.Snapshot.Commerce!.Stock.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellingPurchaseDiscardsQuantityAndInvalidatesTheOldPrompt(bool atConfirmation)
    {
        var state = State();
        var menu = new CampaignMenuSession(state, () => false);
        Assert.False(menu.Execute("oldale", "Mart"));
        Press(menu, CampaignMenuCommand.Confirm);
        SelectItem(menu, ItemId.Potion);
        Press(menu, CampaignMenuCommand.Up);
        if (atConfirmation)
            Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal(2, menu.Snapshot.Quantity);
        long cancelled = menu.Snapshot.Revision;

        Press(menu, CampaignMenuCommand.Cancel);
        Assert.Equal("Buy", menu.Page);
        Assert.Equal(1, menu.Snapshot.Quantity);
        Assert.Equal(3000u, state.Wallet.Money);
        Assert.Empty(state.Inventory.Snapshot());

        SelectItem(menu, ItemId.Potion);
        Assert.False(menu.Handle(cancelled, CampaignMenuCommand.Confirm));
        Assert.Equal("Quantity", menu.Page);
        Assert.Equal(1, menu.Snapshot.Quantity);
        Press(menu, CampaignMenuCommand.Confirm);
        Press(menu, CampaignMenuCommand.Confirm);
        Assert.Equal(1, state.Inventory.Count(ItemId.Potion));
        Assert.Equal(3000u - CampaignItemServices.Describe(ItemId.Potion).Price, state.Wallet.Money);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void LargeSourceStockScrollsWithinTheOriginalEightRows(bool expanded)
    {
        var menu=new CampaignMenuSession(State(),()=>true);
        Assert.False(menu.Execute("petalburg","Mart",Stock(true,expanded)));
        Press(menu,CampaignMenuCommand.Confirm);
        int count=expanded?13:11;
        for(int i=0;i<count;i++)Press(menu,CampaignMenuCommand.Down);
        Assert.Equal(count,menu.Snapshot.Selection);
        Assert.Equal(count+1-8,menu.Snapshot.Commerce!.Scroll);
        Assert.Null(menu.Snapshot.Commerce.Item);
        for(int i=0;i<count;i++)Press(menu,CampaignMenuCommand.Up);
        Assert.Equal(0,menu.Snapshot.Selection);
        Assert.Equal(0,menu.Snapshot.Commerce!.Scroll);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void FreeImportantRopeIsOneTimeAndUsesTheOriginalYesNoFlow(bool alreadyInPc)
    {
        var state=State(0);
        if(alreadyInPc)Assert.True(state.PcItems.TryAdd(ItemId.EscapeRope,1));
        var menu=new CampaignMenuSession(state,()=>true);
        Assert.False(menu.Execute("petalburg","Mart",Stock(true,false)));
        Press(menu,CampaignMenuCommand.Confirm);
        SelectItem(menu,ItemId.EscapeRope);
        if(alreadyInPc)
        {
            Assert.Equal("Notice",menu.Page);
            Assert.Equal("I'm sorry, but that item is sold out.",menu.Snapshot.Commerce!.Message);
            Assert.Equal(0,state.Inventory.Count(ItemId.EscapeRope));
        }
        else
        {
            Assert.Equal("Confirm",menu.Page);
            Assert.Equal(1,menu.Snapshot.Quantity);
            Assert.Contains("¥0",menu.Snapshot.Commerce!.Message);
            long revision=menu.Snapshot.Revision;
            Press(menu,CampaignMenuCommand.Confirm);
            Assert.False(menu.Handle(revision,CampaignMenuCommand.Confirm));
            Assert.Equal(1,state.Inventory.Count(ItemId.EscapeRope));
            Press(menu,CampaignMenuCommand.Confirm);
            Assert.True(menu.Snapshot.Commerce!.Stock.Single(row=>row.Item==ItemId.EscapeRope).SoldOut);
            Press(menu,CampaignMenuCommand.Confirm);
            Assert.Equal("Notice",menu.Page);
            Assert.Equal(1,state.Inventory.Count(ItemId.EscapeRope));
        }
        Assert.Equal(0u,state.Wallet.Money);
    }

    [Fact]
    public void SharedTransactionPreservesCapacityMoneyAndPremierContracts()
    {
        var state=State(3000);
        var services=new CampaignItemServices(state);
        var stock=Stock(true,false);
        var rng=state.RandomState;
        Assert.False(services.Buy(stock,ItemId.GreatBall,1).Accepted);
        Assert.False(services.Buy(stock,ItemId.XDefense,2).Accepted);
        Assert.False(services.Buy(stock,ItemId.EscapeRope,2).Accepted);
        Assert.Empty(state.Inventory.Snapshot());
        Assert.Equal(3000u,state.Wallet.Money);
        Assert.True(services.Buy(stock,ItemId.Repel,2).Accepted);
        Assert.Equal(2200u,state.Wallet.Money);
        Assert.Equal(2,state.Inventory.Count(ItemId.Repel));
        Assert.Equal(rng,state.RandomState);
        state.Wallet.AddCapped(10000);
        var result=services.Buy(Stock(true,true),ItemId.GreatBall,10);
        Assert.True(result.Accepted);
        Assert.Equal(6000u,result.MoneyChanged);
        Assert.Equal(1,result.PendingPremierBonus);
        Assert.Equal(0,state.Inventory.Count(ItemId.PremierBall));
        Assert.Equal(rng,state.RandomState);
    }

    [Fact]
    public void PurchasedItemsSurviveGameSaveWithoutReissuingTheUniqueRope()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var state=session.GameState;
        var stock=Stock(true,false);
        var service=new CampaignItemServices(state);
        var random=state.RandomState;
        Assert.True(service.Buy(stock,ItemId.EscapeRope,1).Accepted);
        Assert.True(service.Buy(stock,ItemId.Repel,2).Accepted);
        var path=Path.Combine(Path.GetTempPath(),"Campaign002Mart",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(path);
        var save=store.Save("purchased.json",session);
        Assert.True(save.Success,save.Reason);
        var load=store.Load("purchased.json",session);
        Assert.True(load.Success,load.Reason);
        var restored=load.Candidate!.GameState;
        Assert.Equal(state.Inventory.StackSnapshot(),restored.Inventory.StackSnapshot());
        Assert.Equal(state.Wallet.Money,restored.Wallet.Money);
        Assert.Equal(random,restored.RandomState);
        Assert.Equal(state.PlayerIdentity,restored.PlayerIdentity);
        Assert.False(new CampaignItemServices(restored).Buy(stock,ItemId.EscapeRope,1).Accepted);
        Assert.Equal(1,restored.Inventory.Count(ItemId.EscapeRope));
    }

    [Theory]
    [InlineData(ItemId.GreatBall,600,"POCKET_POKE_BALLS")]
    [InlineData(ItemId.SuperPotion,700,"POCKET_ITEMS")]
    [InlineData(ItemId.EscapeRope,0,"POCKET_KEY_ITEMS")]
    [InlineData(ItemId.Repel,400,"POCKET_ITEMS")]
    [InlineData(ItemId.XSpeed,1000,"POCKET_ITEMS")]
    [InlineData(ItemId.XAttack,1000,"POCKET_ITEMS")]
    [InlineData(ItemId.XDefense,2000,"POCKET_ITEMS")]
    [InlineData(ItemId.OrangeMail,50,"POCKET_ITEMS")]
    public void SourceGenerationNinePricesAndPocketsArePreserved(ItemId item,uint price,string pocket)
    {
        var definition=CampaignItemServices.Describe(item);
        Assert.Equal(price,definition.Price);
        Assert.Equal(pocket,definition.Pocket);
        Assert.NotEmpty(definition.Description);
        Assert.Equal(item==ItemId.EscapeRope,definition.Important);
        var inventory=InventoryState.CreateSourcePockets();
        Assert.True(inventory.TryAdd(item,1));
        Assert.Equal(item,Assert.Single(inventory.PocketStacks(pocket)).Item);
    }
}
