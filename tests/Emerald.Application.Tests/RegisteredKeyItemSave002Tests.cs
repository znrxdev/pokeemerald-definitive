using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RegisteredKeyItemSave002Tests
{
    private static TraversalSession New()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);return LegacyDailyFixture002.PreDailyNewGame(session);
    }
    private static void Press(CampaignMenuSession001 menu,CampaignMenuCommand001 command)=>
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));

    [Fact]
    public void NativeKeyPocketRegistersDeselectsAndReplacesOneIdentityWithoutConsumption()
    {
        var session=New();var state=session.GameState;var random=state.RandomState;
        state.Inventory.TryAdd(ItemId.WailmerPail,1);state.Inventory.TryAdd(ItemId.EscapeRope,1);
        var menu=session.Events!.Menus001!;menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Press(menu,CampaignMenuCommand001.Down);
        Press(menu,CampaignMenuCommand001.Confirm);
        while(menu.Snapshot.Pocket!=4)Press(menu,CampaignMenuCommand001.Right);
        Assert.Equal(ItemId.WailmerPail,menu.Snapshot.Items[0].Id);
        Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal(new[]{"USE","REGISTER","","CANCEL"},menu.Snapshot.Entries);
        Press(menu,CampaignMenuCommand001.Right);Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal("Bag",menu.Page);Assert.Equal(ItemId.WailmerPail,menu.Snapshot.RegisteredKeyItem002);
        Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal(new[]{"USE","DESELECT","","CANCEL"},menu.Snapshot.Entries);
        Press(menu,CampaignMenuCommand001.Right);Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal((ItemId)0,state.RegisteredKeyItem002);
        state.ToggleRegisteredKeyItem002(ItemId.WailmerPail);state.ToggleRegisteredKeyItem002(ItemId.EscapeRope);
        Assert.Equal(ItemId.EscapeRope,state.RegisteredKeyItem002);
        Assert.Equal(1,state.Inventory.Count(ItemId.WailmerPail));Assert.Equal(1,state.Inventory.Count(ItemId.EscapeRope));
        Assert.Equal(random,state.RandomState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegistrationAndKnownNoneRoundTripThroughTheExistingStore(bool deselect)
    {
        var session=New();session.GameState.Inventory.TryAdd(ItemId.WailmerPail,1);
        session.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        if(deselect)session.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        string before=JsonSerializer.Serialize(session.CaptureGameSave());
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"RegisteredItemV10",Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("registered.json",session).Success);
        var loaded=store.Load("registered.json",New());Assert.True(loaded.Success,loaded.Reason);
        Assert.Equal(deselect?(ItemId)0:ItemId.WailmerPail,loaded.Candidate!.GameState.RegisteredKeyItem002);
        Assert.Equal(before,JsonSerializer.Serialize(loaded.Candidate.CaptureGameSave()));
        Assert.Equal(session.GameState.PlayerIdentity,loaded.Candidate.GameState.PlayerIdentity);
    }

    [Fact]
    public void LegacyV6AndV7RemainReadableAndDoNotInventRegistration()
    {
        var session=New();
        foreach(var bytes in new[]{CampaignBerrySaveCodec002.Encode(session),CampaignPokedexSaveCodec002.Encode(session)})
        {
            var decoded=GameSaveIdentityCodec001.Decode(bytes);Assert.Null(decoded.RegisteredKeyItem002);
            var candidate=session.CreateGameSaveCandidate(decoded,advanceBerryTime002:false);
            Assert.Null(candidate.GameState.RegisteredKeyItem002);
            Assert.Equal(decoded.SchemaVersion,GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(candidate)).SchemaVersion);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void V10PreservesV6AndWrittenMailV9PayloadsInTheirExistingOwners(bool mail)
    {
        var session=mail?WrittenMail002Tests.WithCarrier(legacyRegistration:false):New();
        if(mail)WrittenMail002Tests.WriteLetter(session);
        else session=session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(CampaignBerrySaveCodec002.Encode(session)),advanceBerryTime002:false);
        session.GameState.Inventory.TryAdd(ItemId.WailmerPail,1);session.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        var encoded=GameSaveIdentityCodec001.Encode(session);
        using var document=JsonDocument.Parse(encoded);
        Assert.Equal(mail?9:6,document.RootElement.GetProperty("state").GetProperty("baseSave").GetProperty("schemaVersion").GetInt32());
        var decoded=GameSaveIdentityCodec001.Decode(encoded);
        var copy=New().CreateGameSaveCandidate(decoded,advanceBerryTime002:false);
        Assert.Equal(ItemId.WailmerPail,copy.GameState.RegisteredKeyItem002);
        Assert.Equal(JsonSerializer.Serialize(session.CaptureGameSave()),JsonSerializer.Serialize(copy.CaptureGameSave()));
        Assert.Equal(session.GameState.PokedexPreferences002,copy.GameState.PokedexPreferences002);
        if(mail)Assert.Equal(session.Party.Active!.HeldMail002!.Words,copy.Party.Active!.HeldMail002!.Words);
    }

    [Theory]
    [InlineData(ItemId.Potion)]
    [InlineData(ItemId.OranBerry)]
    [InlineData(ItemId.WailmerPail)]
    public void InvalidOrAbsentSelectionCannotChangeTheRegisteredOwner(ItemId item)
    {
        var state=New().GameState;var before=state.RegisteredKeyItem002;
        Assert.ThrowsAny<Exception>(()=>state.ToggleRegisteredKeyItem002(item));
        Assert.Equal(before,state.RegisteredKeyItem002);
    }

    [Theory]
    [InlineData("medicine")]
    [InlineData("missing-item")]
    [InlineData("string-item")]
    [InlineData("extra-field")]
    [InlineData("nested-v10")]
    [InlineData("base-v1")]
    [InlineData("missing-plot")]
    [InlineData("unknown-rng")]
    [InlineData("inner-hash")]
    [InlineData("outer-hash")]
    [InlineData("duplicate")]
    public void CorruptV10AndNestedCampaignFailAtomicallyEvenWhenResigned(string mutation)
    {
        var session=New();var before=GameSaveIdentityCodec001.Encode(session);
        var root=JsonNode.Parse(before)!;var payload=root["state"]!;var inner=payload["baseSave"]!;
        switch(mutation)
        {
            case "medicine":payload["registeredItem"]=(ushort)ItemId.Potion;break;
            case "missing-item":payload.AsObject().Remove("registeredItem");break;
            case "string-item":payload["registeredItem"]="WailmerPail";break;
            case "extra-field":payload["anotherRegisteredItem"]=720;break;
            case "nested-v10":inner["schemaVersion"]=10;break;
            case "base-v1":inner["schemaVersion"]=1;break;
            case "missing-plot":inner["state"]!["campaign"]!["campaign"]!["scene"]!.AsObject().Remove("berryPlots");break;
            case "unknown-rng":inner["state"]!["campaign"]!["campaign"]!["rngContract"]="made-up";break;
        }
        inner["integritySha256"]=mutation=="inner-hash"?new string('0',64):Digest(inner["state"]!);
        root["integritySha256"]=mutation=="outer-hash"?new string('0',64):Digest(payload);
        string json=root.ToJsonString(GameSaveJson.Options);
        if(mutation=="duplicate")json=json.Replace("\"registeredItem\":0","\"registeredItem\":0,\"registeredItem\":0",StringComparison.Ordinal);
        string directory=Path.Combine(Path.GetTempPath(),"BadRegisteredV10",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"bad.json"),json);
        var result=new GameSaveStore(directory).Load("bad.json",session);
        Assert.False(result.Success,result.Reason);Assert.Null(result.Candidate);
        Assert.Equal(before,GameSaveIdentityCodec001.Encode(session));
    }

    private static string Digest(JsonNode state)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
}
