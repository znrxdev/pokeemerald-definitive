using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokedexPreferencesSave002Tests
{
    private static TraversalSession New()
    {
        var c=LegalNewGameTests.Content();
        var session=NewGameSessionFactory.Create(c.Maps,c.Events,new("HOENN",PlayerAvatar.Brendan),c.Reset,c.Scripts,c.Doors,
            _=>new(true,"Imported test corpus"),new(TextSpeed.Instant),1,new WorldClock(()=>1000));
        LegalNewGameTests.SettleTruck(session);
        return LegacyDailyFixture002.PreDailyNewGame(session); // Historical V6/V7 byte and adversarial corpus.
    }
    [Fact]
    public void V6WriterRetainsHistoricalBytes()
    {
        var bytes=HistoricalSaveFixtures.EncodeTimeline(New());
        Assert.Equal("0923E873AC79722F8D76AE3C1BBF324D924B369538762A03C4159EE0C30F7494",Convert.ToHexString(SHA256.HashData(bytes)));
    }

    internal static TraversalSession WithDex()
    {
        // Explicit component fixture of a received Dex, not a legal story traversal.
        var s=New();var domain=s.CaptureGameSave();
        domain=domain with{World=domain.World with{Flags=domain.World.Flags.Append("FLAG_SYS_POKEDEX_GET").ToArray()}};
        var history=new CampaignAcquisitionCheckpoint(
            new(true,[SpeciesId.Treecko,SpeciesId.Mudkip,SpeciesId.Ralts],[SpeciesId.Treecko,SpeciesId.Mudkip]),
            CampaignAcquisitionState.EmeraldUnlockedLinkFlags);
        return s.CreateGameSaveCandidate(domain,s.GameState.PlayerIdentity,
            services:s.CaptureCampaignServices(),acquisition:history,
            stacks:s.GameState.Inventory.StackSnapshot().ToArray(),
            campaignBerries:s.CaptureCampaignTimeline(),advanceBerryTime:false);
    }
    private static void Press(CampaignMenuSession menu,CampaignMenuCommand command)
    {
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        for (int i = 0; i < 160 && (menu.Snapshot.Pokedex?.InfoTransition is not null ||
            menu.Snapshot.PokedexFieldTransition is not null); i++)
            menu.TickSourceUi();
        Assert.Null(menu.Snapshot.Pokedex?.InfoTransition);
        Assert.Null(menu.Snapshot.PokedexFieldTransition);
    }
    private static void SetOrderAndClose(TraversalSession s,PokedexOrder order)
    {
        var menu=s.Events!.Menus!;
        menu.OpenField();Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(PokedexPage.List,menu.Snapshot.Pokedex!.Page);
        Press(menu,CampaignMenuCommand.Select);
        Press(menu,CampaignMenuCommand.Right); // SEARCH -> SWITCH
        Press(menu,CampaignMenuCommand.Confirm);
        Press(menu,CampaignMenuCommand.Confirm); // choose ORDER
        for(int i=0;i<(int)order;i++)Press(menu,CampaignMenuCommand.Down);
        Press(menu,CampaignMenuCommand.Confirm);
        Press(menu,CampaignMenuCommand.Down); // OK, no unlocked national field
        Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(order,menu.Snapshot.Pokedex!.Settings.Order);
        Assert.Equal(new PokedexSettings(Order:order),s.GameState.PokedexPreferences);
        Press(menu,CampaignMenuCommand.Cancel);Press(menu,CampaignMenuCommand.Cancel);
        Assert.False(menu.IsOpen);Assert.Null(s.SaveBlockedReason);
    }
    [Fact]
    public void FreshSourceResetHasKnownDefaultsWhileV6RestoresUnknownPreferences()
    {
        var s=New();
        Assert.Equal(new PokedexSettings(),s.GameState.PokedexPreferences);
        var fresh=GameSaveSerializer.Decode(HistoricalSaveFixtures.EncodeHistorical(s), out int freshVersion);
        Assert.Equal(10,freshVersion);Assert.Equal(new PokedexSettings(),fresh.Campaign!.PokedexPreferences);
        Assert.Equal((ItemId)0,fresh.Campaign!.RegisteredKeyItem);
        var legacy=GameSaveSerializer.Decode(HistoricalSaveFixtures.EncodeTimeline(s), out int legacyVersion);
        Assert.Equal(6,legacyVersion);Assert.Null(legacy.Campaign!.PokedexPreferences);
        var copy=s.CreateGameSaveCandidate(legacy,advanceBerryTime:false);
        Assert.Null(copy.GameState.PokedexPreferences);
        Assert.Null(GameSaveSerializer.Decode(GameSaveSerializer.Encode(copy)).Campaign!.PokedexPreferences);
        Assert.Equal(s.GameState.PlayerIdentity,copy.GameState.PlayerIdentity);
        Assert.Equal(s.GameState.RandomState,copy.GameState.RandomState);
    }
    [Theory]
    [InlineData(PokedexOrder.Numerical)][InlineData(PokedexOrder.Alphabetical)]
    [InlineData(PokedexOrder.Heaviest)][InlineData(PokedexOrder.Lightest)]
    [InlineData(PokedexOrder.Tallest)][InlineData(PokedexOrder.Smallest)]
    public void EachSourceOrderCommitsThroughTheSharedMenuAndSurvivesADifferentSaveOwner(PokedexOrder order)
    {
        var s=WithDex();Assert.Null(s.GameState.PokedexPreferences);
        var before=JsonSerializer.Serialize(s.CaptureGameSave());
        var plots=JsonSerializer.Serialize(s.CaptureCampaignTimeline());
        var history=JsonSerializer.Serialize(s.GameState.CampaignServices!.Acquisition!.Capture());
        SetOrderAndClose(s,order);
        Assert.Equal(before,JsonSerializer.Serialize(s.CaptureGameSave()));
        Assert.Equal(plots,JsonSerializer.Serialize(s.CaptureCampaignTimeline()));
        Assert.Equal(history,JsonSerializer.Serialize(s.GameState.CampaignServices.Acquisition.Capture()));
        string dir=Path.Combine(Path.GetTempPath(),"DexPreferencesV7",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(dir);Assert.True(store.Save("dex.json",s).Success);
        var result=store.Load("dex.json",New());Assert.True(result.Success,result.Reason);
        var copy=result.Candidate!;Assert.NotSame(s,copy);
        Assert.Equal(new PokedexSettings(Order:order),copy.GameState.PokedexPreferences);
        Assert.Equal(s.GameState.RandomState,copy.GameState.RandomState);
        Assert.Equal(s.GameState.PlayerIdentity,copy.GameState.PlayerIdentity);
        Assert.Equal(before,JsonSerializer.Serialize(copy.CaptureGameSave()));
        var menu=copy.Events!.Menus!;menu.OpenField();Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(order,menu.Snapshot.Pokedex!.Settings.Order);
        Assert.Equal(3,menu.Snapshot.Pokedex.Seen);Assert.Equal(2,menu.Snapshot.Pokedex.Caught);
        Assert.False(menu.Snapshot.Pokedex.NationalUnlocked);
    }
    [Fact]
    public void ClosingLegacyDexRecordsOnlyCurrentDefaultsWithoutInventingOldPreferences()
    {
        var s=WithDex();var menu=s.Events!.Menus!;
        Assert.Null(s.GameState.PokedexPreferences);
        menu.OpenField();Press(menu,CampaignMenuCommand.Confirm);
        Assert.Null(s.GameState.PokedexPreferences);
        Press(menu,CampaignMenuCommand.Cancel);
        Assert.Equal(new PokedexSettings(),s.GameState.PokedexPreferences);
    }
    [Fact]
    public void CancelledChoiceAndTemporarySearchDoNotReplaceTheSourceMainListBackup()
    {
        var s=WithDex();SetOrderAndClose(s,PokedexOrder.Alphabetical);
        var menu=s.Events!.Menus!;menu.OpenField();Press(menu,CampaignMenuCommand.Confirm);
        Press(menu,CampaignMenuCommand.Select);Press(menu,CampaignMenuCommand.Right);
        Press(menu,CampaignMenuCommand.Confirm);Press(menu,CampaignMenuCommand.Confirm);
        Press(menu,CampaignMenuCommand.Down); // tentative heaviest
        Press(menu,CampaignMenuCommand.Cancel);
        Press(menu,CampaignMenuCommand.Cancel); // SWITCH top bar
        Press(menu,CampaignMenuCommand.Cancel); // main list
        Assert.Equal(PokedexOrder.Alphabetical,menu.Snapshot.Pokedex!.Settings.Order);
        Press(menu,CampaignMenuCommand.Select);Press(menu,CampaignMenuCommand.Down);
        for(int i=0;i<4;i++)Press(menu,CampaignMenuCommand.Down); // source SEARCH OK
        s.Events!.Sounds!.ReadPlayback=()=>new(false,false);
        Press(menu,CampaignMenuCommand.Confirm);
        menu.TickSourceUi();
        menu.TickSourceUi();
        Assert.Equal(PokedexSearchProgress.Complete,menu.Snapshot.Pokedex!.Search!.Progress);
        Press(menu,CampaignMenuCommand.Confirm);
        Assert.Equal(PokedexPage.Results,menu.Snapshot.Pokedex!.Page);
        Press(menu,CampaignMenuCommand.Start);
        for(int i=0;i<4;i++)Press(menu,CampaignMenuCommand.Down);
        Press(menu,CampaignMenuCommand.Confirm); // close from results
        Assert.Equal(new PokedexSettings(Order:PokedexOrder.Alphabetical),s.GameState.PokedexPreferences);
    }
    [Theory]
    [InlineData("missing-preferences")][InlineData("null-preferences")][InlineData("missing-order")]
    [InlineData("unknown-order")][InlineData("negative-order")][InlineData("national")]
    [InlineData("unknown-mode")][InlineData("string-order")][InlineData("extra-field")]
    [InlineData("duplicate-field")][InlineData("bad-digest")][InlineData("wrong-compatibility")]
    [InlineData("missing-campaign")][InlineData("null-flags")][InlineData("missing-plots")]
    [InlineData("127-plots")][InlineData("missing-piles")][InlineData("unknown-history")]
    public void InvalidV7FailsClosedWithoutChangingCurrentOwnersEvenWhenResigned(string mutation)
    {
        var s=New();s.GameState.RestoreRegisteredKeyItem(null); // Explicit V7 fixture, no inferred registration.
        var before=HistoricalSaveFixtures.EncodeHistorical(s);
        var root=JsonNode.Parse(before)!;var payload=root["state"]!;
        var preferences=payload["pokedexPreferences"]!;var campaign=payload["campaign"]!;
        switch(mutation)
        {
            case "missing-preferences":payload.AsObject().Remove("pokedexPreferences");break;
            case "null-preferences":payload["pokedexPreferences"]=null;break;
            case "missing-order":preferences.AsObject().Remove("order");break;
            case "unknown-order":preferences["order"]=6;break;
            case "negative-order":preferences["order"]=-1;break;
            case "national":preferences["mode"]=1;break;
            case "unknown-mode":preferences["mode"]=2;break;
            case "string-order":preferences["order"]="Alphabetical";break;
            case "extra-field":preferences["nationalMagic"]=218;break;
            case "wrong-compatibility":root["compatibility"]=GameSaveMigration.Berries;break;
            case "missing-campaign":payload["campaign"]=null;break;
            case "null-flags":campaign["domain"]!["world"]!["flags"]=null;break;
            case "missing-plots":campaign["campaign"]!["scene"]!.AsObject().Remove("berryPlots");break;
            case "127-plots":campaign["campaign"]!["scene"]!["berryPlots"]!.AsArray().RemoveAt(127);break;
            case "missing-piles":campaign["bagStacks"]=null;break;
            case "unknown-history":campaign["acquisition"]=null;break;
        }
        root["integritySha256"]=mutation=="bad-digest"?new string('0',64):
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload,GameSaveJson.Options)));
        string json=root.ToJsonString(GameSaveJson.Options);
        if(mutation=="duplicate-field")json=json.Replace("\"order\":0","\"order\":0,\"order\":0",StringComparison.Ordinal);
        string dir=Path.Combine(Path.GetTempPath(),"BadDexV7",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"invalid.json"),json);
        var loaded=new GameSaveStore(dir).Load("invalid.json",s);
        Assert.False(loaded.Success,loaded.Reason);Assert.Null(loaded.Candidate);
        Assert.Equal(before,HistoricalSaveFixtures.EncodeHistorical(s));
    }
    [Fact]
    public void InvalidPreferencesCannotPartiallyReplaceTheApplicationOwner()
    {
        var s=New();var before=s.GameState.PokedexPreferences;
        Assert.Throws<InvalidDataException>(()=>s.GameState.RememberPokedexPreferences(new(Order:(PokedexOrder)6)));
        Assert.Throws<InvalidDataException>(()=>s.GameState.RememberPokedexPreferences(new(PokedexMode.National)));
        Assert.Equal(before,s.GameState.PokedexPreferences);
    }

    [Fact]
    public void ExecutableSourceSpeciesAbsentFromOldMetadataCanRestoreSeenAndCaughtHistory()
    {
        // Ralts is a legal Route102 encounter but absent from the old 218-species metadata.
        Assert.False(CompleteSpeciesCatalog.TryGet((ushort)SpeciesId.Ralts,out _));
        Assert.True(SourceSpeciesFacts.Entries.ContainsKey(SpeciesId.Ralts));
        foreach(var species in SourceSpeciesFacts.Entries.Keys)
        {
            var checkpoint=new PokedexCheckpoint(true,[species],[species]);
            var copy=PokedexState.FromCheckpoint(checkpoint);
            Assert.Contains(species,copy.Seen);Assert.Contains(species,copy.Caught);
        }
        Assert.Throws<InvalidDataException>(()=>PokedexState.FromCheckpoint(new(true,[(SpeciesId)65535],[])));
        Assert.Throws<InvalidDataException>(()=>PokedexState.FromCheckpoint(new(true,[],[SpeciesId.Ralts])));
    }
}
