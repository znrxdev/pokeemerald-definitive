using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignBagStacks008Tests
{
    private static TraversalSession Session()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        return session;
    }

    [Fact]
    public void V5PreservesExactPhysicalPilesAndExistingIdentityHistoryAcrossDiskLoad()
    {
        var session = Session();
        var bag = session.GameState.Inventory;
        bag.TryAdd(ItemId.PremierBall, 1000);
        bag.TryAdd(ItemId.PokeBall, 22);
        bag.ReorderSourceStacks008("POCKET_POKE_BALLS", [2,1,0]);
        var rng = session.GameState.RandomState;
        var otid = session.GameState.PlayerIdentity;
        var history = JsonSerializer.Serialize(session.GameState.CampaignServices005!.Acquisition006!.Capture());
        var directory = Path.Combine(Path.GetTempPath(),"Consolidation008",Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(directory);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory,"stacks.json"),CampaignBagSaveCodec008.Encode(session));
        var bytes = File.ReadAllBytes(Path.Combine(directory,"stacks.json"));
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(5,decoded.SchemaVersion);
        Assert.Equal(bag.StackSnapshot008(),decoded.BagStacks008);
        var load = store.Load("stacks.json",session);
        Assert.True(load.Success,load.Reason);
        Assert.Equal(rng,load.Candidate!.GameState.RandomState);
        Assert.Equal(otid,load.Candidate.GameState.PlayerIdentity);
        Assert.Equal(history,JsonSerializer.Serialize(load.Candidate.GameState.CampaignServices005!.Acquisition006!.Capture()));
        Assert.Equal(bag.StackSnapshot008(),load.Candidate.GameState.Inventory.StackSnapshot008());
        Assert.Equal(bytes,CampaignBagSaveCodec008.Encode(load.Candidate));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateBagRowsRespectSourceTossSlotAndSellIdentitySemantics(bool sell)
    {
        var session = Session();
        var state = session.GameState;
        state.Inventory.TryAdd(ItemId.Potion,1000);
        var menu = new CampaignMenuSession001(state,()=>true,hasFlag:_=>false,
            playerName:()=>session.PlayerName,currentMap:()=>"MAP_OLDALE_TOWN_MART");
        void Press(CampaignMenuCommand001 c) => Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        if (sell)
        {
            Assert.False(menu.Execute("shop","Mart"));
            Press(CampaignMenuCommand001.Down);
            Press(CampaignMenuCommand001.Confirm);
        }
        else
        {
            menu.OpenField();
            Press(CampaignMenuCommand001.Confirm); // Empty party: BAG first.
        }
        Assert.Equal(new ushort[] {999,1},menu.Snapshot.Items.Select(row=>row.Quantity));
        Press(CampaignMenuCommand001.Down);
        Press(CampaignMenuCommand001.Confirm);
        if (!sell)
        {
            Press(CampaignMenuCommand001.Down); // TOSS, two-by-two grid.
            Press(CampaignMenuCommand001.Confirm);
        }
        Assert.Equal("Confirm",menu.Page);
        Assert.Equal(1,menu.Snapshot.Quantity);
        Press(CampaignMenuCommand001.Confirm);
        Assert.Equal(999,state.Inventory.Count(ItemId.Potion));
        Assert.Equal(sell ? new ushort[] {998,1} : new ushort[] {999},
            state.Inventory.PocketStacks008("POCKET_ITEMS").Select(row=>row.Quantity));
    }

    [Fact]
    public void CorruptV5TotalsCannotReplaceTheRunningSessionEvenWithAValidDigest()
    {
        var session = Session();
        session.GameState.Inventory.TryAdd(ItemId.PremierBall,1000);
        var node = JsonNode.Parse(CampaignBagSaveCodec008.Encode(session))!;
        node["state"]!["bagStacks"]![1]!["quantity"] = 2;
        byte[] state = JsonSerializer.SerializeToUtf8Bytes(node["state"],GameSaveJson.Options);
        node["integritySha256"] = Convert.ToHexString(SHA256.HashData(state));
        var directory = Path.Combine(Path.GetTempPath(),"Consolidation008",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"bad.json"),node.ToJsonString());
        var before = GameSaveIdentityCodec001.Encode(session);
        var load = new GameSaveStore(directory).Load("bad.json",session);
        Assert.False(load.Success);
        Assert.Null(load.Candidate);
        Assert.Equal(before,GameSaveIdentityCodec001.Encode(session));
    }

    [Fact]
    public void BattleRecoveryRestoresPileOrderAndTheExistingOwnerWithoutDrawingRandom()
    {
        var session=Session();
        var state=session.GameState;
        var bag=state.Inventory;
        bag.TryAdd(ItemId.PokeBall,1000);
        bag.TryAdd(ItemId.PremierBall,7);
        bag.ReorderSourceStacks008("POCKET_POKE_BALLS",[1,2,0]);
        var before=bag.StackSnapshot008();
        var rollback=state.CaptureBattleRollback();
        bag.TryRemove(ItemId.PokeBall,1000);
        bag.TryAdd(ItemId.Potion,3);
        state.RestoreBattleRollback(rollback);
        Assert.Same(bag,state.Inventory);
        Assert.Equal(before,bag.StackSnapshot008());
        Assert.Equal(rollback.Random,state.RandomState);
    }

    [Fact]
    public void V3UpgradeToV6RecordsOnlyKnownPilesAndDoesNotInventAcquisitionHistory()
    {
        var session=Session();
        session.GameState.CampaignServices005!.Acquisition006=null;
        var old=CampaignServicesSaveCodec.Encode(session,session.CaptureGameSave());
        var legacy=GameSaveIdentityCodec001.Decode(old);
        Assert.Equal(3,legacy.SchemaVersion);
        session=session.CreateGameSaveCandidate(legacy);
        Assert.Null(session.GameState.PokedexPreferences002);
        session.GameState.Inventory.TryAdd(ItemId.Potion,1000);
        var next=GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session));
        Assert.Equal(6,next.SchemaVersion);
        Assert.Null(next.Acquisition);
        var restored=session.CreateGameSaveCandidate(next);
        Assert.Null(restored.GameState.CampaignServices005!.Acquisition006);
        Assert.Equal(1000,restored.GameState.Inventory.Count(ItemId.Potion));
    }

    [Fact]
    public void PhysicalPayloadCannotBeSilentlyDroppedByALegacyInventory()
    {
        var session=Session();
        var domain=session.CaptureGameSave();
        var legacy=domain with {Inventory=domain.Inventory with {SourcePocketProfile=null}};
        Assert.Throws<InvalidDataException>(()=>session.CreateGameSaveCandidate(legacy,
            session.GameState.PlayerIdentity,session.CaptureCampaignState(),session.CaptureCampaignServices005(),
            null,[]));
    }
}
