using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignAcquisition006Tests
{
    private static string Json(object? value) => JsonSerializer.Serialize(value);

    [Fact]
    public void FreshHistoryIsKnownEmptyAndRoundTripsWithoutChangingDomainOrRng()
    {
        var s = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(s);
        var a = s.GameState.CampaignServices005!.Acquisition006!;
        Assert.False(a.Pokedex!.Obtained); Assert.Empty(a.Pokedex.Seen); Assert.Empty(a.Pokedex.Caught);
        Assert.Equal(0, a.GcnLinkFlags);
        var rng = s.GameState.RandomState;
        var bytes = GameSaveIdentityCodec001.Encode(s);
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(4, decoded.SchemaVersion);
        var copy = s.CreateGameSaveCandidate(decoded.Domain, decoded.PlayerIdentity, decoded.Campaign, decoded.Services, decoded.Acquisition);
        Assert.Equal(Json(a.Capture()), Json(copy.GameState.CampaignServices005!.Acquisition006!.Capture()));
        Assert.Equal(Json(s.CaptureGameSave()), Json(copy.CaptureGameSave()));
        Assert.Equal(rng, copy.GameState.RandomState);
        Assert.Equal(bytes, GameSaveIdentityCodec001.Encode(copy));
    }

    [Theory]
    [InlineData("duplicate")][InlineData("caught-unseen")][InlineData("species")]
    [InlineData("obtained")][InlineData("link-bits")][InlineData("missing-history")]
    [InlineData("shape")][InlineData("compatibility")][InlineData("integrity")]
    public void InvalidV4NeverPublishesACandidateOrChangesTheExistingOwner(string mutation)
    {
        var s = LegalNewGameTests.New(); LegalNewGameTests.SettleTruck(s);
        var before = Json(s.GameState.CampaignServices005!.Acquisition006!.Capture());
        var rng = s.GameState.RandomState;
        var root = JsonNode.Parse(GameSaveIdentityCodec001.Encode(s))!.AsObject();
        var acquisition = root["state"]!["acquisition"]!.AsObject();
        switch (mutation)
        {
            case "duplicate": acquisition["pokedex"]!["seen"] = new JsonArray(252,252); break;
            case "caught-unseen": acquisition["pokedex"]!["caught"] = new JsonArray(252); break;
            case "species": acquisition["pokedex"]!["seen"] = new JsonArray(65535); break;
            case "obtained": acquisition["pokedex"]!["obtained"] = true; break;
            case "link-bits": acquisition["gcnLinkFlags"] = 64; break;
            case "missing-history": acquisition["pokedex"] = null; break;
            case "shape": acquisition["hiddenSeed"] = 0; break;
            case "compatibility": root["compatibility"] = "canonical-domain-v3-campaign-services-v1"; break;
            case "integrity": acquisition["pokedex"]!["seen"] = new JsonArray(252); break;
        }
        if (mutation != "integrity") root["integritySha256"] = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(root["state"]!.ToJsonString(GameSaveJson.Options))));
        Assert.ThrowsAny<Exception>(() => GameSaveIdentityCodec001.Decode(Encoding.UTF8.GetBytes(root.ToJsonString(GameSaveJson.Options))));
        Assert.Equal(before, Json(s.GameState.CampaignServices005.Acquisition006.Capture()));
        Assert.Equal(rng, s.GameState.RandomState);
    }

    [Fact]
    public void LegacyV3RoundTripDoesNotInferHistoryFromPartyAndKeepsTheOldEnvelope()
    {
        var s = LegalNewGameTests.New(); LegalNewGameTests.SettleTruck(s);
        s.GameState.CampaignServices005!.Acquisition006 = null;
        byte[] bytes = GameSaveIdentityCodec001.Encode(s);
        var d = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(3, d.SchemaVersion); Assert.Null(d.Acquisition);
        var copy = s.CreateGameSaveCandidate(d.Domain,d.PlayerIdentity,d.Campaign,d.Services,d.Acquisition);
        Assert.Null(copy.GameState.CampaignServices005!.Acquisition006);
        Assert.Equal(bytes, GameSaveIdentityCodec001.Encode(copy));
    }

    [Fact]
    public void BattleRollbackRestoresStorageDexBagPartyAndRngInPlace()
    {
        var s = LegalNewGameTests.New(); LegalNewGameTests.SettleTruck(s);
        var services = s.GameState.CampaignServices005!;
        var dex = services.Acquisition006!.Pokedex!; var storage = services.Storage;
        var before = s.GameState.CaptureBattleRollback();
        dex.RegisterCaught(SpeciesId.Treecko); storage.SelectBox(7);
        s.GameState.Inventory.TryAdd(ItemId.PokeBall, 2); _ = s.GameState.Random.Next16();
        s.GameState.RestoreBattleRollback(before);
        Assert.Same(dex, services.Acquisition006.Pokedex); Assert.Same(storage, services.Storage);
        Assert.Empty(dex.Seen); Assert.Empty(dex.Caught); Assert.Equal(0, storage.CurrentBox);
        Assert.Empty(s.GameState.Inventory.Snapshot()); Assert.Equal(before.Random, s.GameState.RandomState);
    }

    [Theory][InlineData(PlayerAvatar.Brendan,0)][InlineData(PlayerAvatar.Brendan,1)][InlineData(PlayerAvatar.Brendan,2)]
    [InlineData(PlayerAvatar.May,0)][InlineData(PlayerAvatar.May,1)][InlineData(PlayerAvatar.May,2)]
    public void OriginalLabWalkAfterAnActuallyWonRivalGivesFiveBallsOnceAndPersists(PlayerAvatar avatar,int starter)
    {
        var s = LegalNewGameTests.New(avatar);
        var route = new CampaignRoute103Replay001(avatar,starter);
        var trainer = new TrainerBattleMenu098(s.Events!);
        Drive(s, () => route.Complete(s), () => route.Decide(s, trainer.Snapshot), trainer, 160000);
        var dex = s.GameState.CampaignServices005!.Acquisition006!.Pokedex!;
        Assert.Contains(new[] { SpeciesId.Treecko,SpeciesId.Torchic,SpeciesId.Mudkip }[starter], dex.Caught);
        Assert.False(dex.Obtained); Assert.Equal(0, s.GameState.Inventory.Count(ItemId.PokeBall));
        var lab = new PostRivalLabReplay006();
        Drive(s, () => lab.Complete(s), () => lab.Decide(s), trainer, 30000);
        Assert.True(dex.Obtained); Assert.Equal(0x803F, s.GameState.CampaignServices005.Acquisition006.GcnLinkFlags);
        Assert.Equal(5, s.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.Contains("FLAG_RECEIVED_POKEDEX_FROM_BIRCH",s.WorldSnapshot.Flags);
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_CABLE_CLUB_TUTORIAL_STATE"]);
        Assert.Contains(s.Events!.Snapshot.Trace, x => x.Argument == "AddSourcePokeBalls006");
        var bytes = GameSaveIdentityCodec001.Encode(s); var d = GameSaveIdentityCodec001.Decode(bytes);
        var copy = s.CreateGameSaveCandidate(d.Domain,d.PlayerIdentity,d.Campaign,d.Services,d.Acquisition);
        Assert.Equal(bytes,GameSaveIdentityCodec001.Encode(copy));
        for (int i=0;i<240;i++) copy.Tick(null);
        Assert.Equal(5,copy.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.Equal(Json(s.GameState.CampaignServices005.Acquisition006.Capture()),
            Json(copy.GameState.CampaignServices005!.Acquisition006!.Capture()));
        var capture=new PostRivalCaptureReplay006();
        Drive(copy,()=>capture.Complete(copy),()=>capture.Decide(copy),new(copy.Events!),30000);
        Assert.Equal(2,copy.Party.Count);Assert.InRange(copy.GameState.Inventory.Count(ItemId.PokeBall),0,4);
        var acquired=copy.Party.Slots[1]!;
        Assert.Equal(copy.GameState.PlayerIdentity!.OriginalTrainerId,acquired.OriginalTrainerId);
        Assert.Equal((ushort)16,acquired.Origin005!.MetLocationId);
        Assert.Equal("HOENN",acquired.Origin005.TrainerName);Assert.Equal((byte)avatar,acquired.Origin005.TrainerGender);
        Assert.Contains(acquired.Pokemon.Species,copy.GameState.CampaignServices005.Acquisition006!.Pokedex!.Caught);
        var acquiredBytes=GameSaveIdentityCodec001.Encode(copy);var saved=GameSaveIdentityCodec001.Decode(acquiredBytes);
        var continued=copy.CreateGameSaveCandidate(saved.Domain,saved.PlayerIdentity,saved.Campaign,saved.Services,saved.Acquisition);
        Assert.Equal(acquiredBytes,GameSaveIdentityCodec001.Encode(continued));
    }

    internal static void Drive(TraversalSession s,Func<bool> done,Func<StoryReplayDecision> decide,TrainerBattleMenu098 trainer,int limit)
    {
        for (int tick=0;tick<limit&&!done();tick++)
        {
            var d=decide(); var e=s.Events!;
            if(d.SourceAnswer is {} answer && e.Choice is {} c) e.SelectChoice(c.ExecutionId,c.Revision,answer);
            else if(d.CancelNickname && e.Nickname is {} n) e.SubmitNickname(n.ExecutionId,null);
            else if(d.BattleCommand is {} command)
            {
                if(s.WildMenu?.Snapshot is {} w) Assert.True(s.SubmitWildCommand(w.ExecutionId,w.Revision,command));
                else if(trainer.Snapshot is {} t) Assert.True(trainer.Handle(t.ExecutionId,t.Revision,command));
                else if(e.StarterBattle?.Snapshot is {} b) Assert.True(e.SubmitStarterCommand(b.ExecutionId,b.Revision,command));
            }
            else if(d.Confirm && e.Clock.Snapshot is not null) e.Clock.Confirm();
            else if(d.Confirm||d.Interact) EventProductCommands.Activate(s);
            s.Tick(d.Direction);
            Assert.Null(s.WildFailure); Assert.NotEqual("Blocked",s.Lifecycle?.Phase);
            Assert.False(e.Snapshot.LastResult.StartsWith("EventFailed"),e.Snapshot.LastResult+" "+Json(s.Snapshot));
        }
        Assert.True(done(),Json(s.Snapshot)+" "+s.Lifecycle+" "+s.Events!.Snapshot.LastResult);
    }
}
