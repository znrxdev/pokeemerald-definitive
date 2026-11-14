using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignEvolutionSaveV15Tests
{
    private static TraversalSession New()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        return session;
    }

    // Independent identity fixtures exercise the save contract. They make no
    // assertion that these specimens were acquired during a legal campaign.
    private static PartyPokemon Member(uint personality, SpeciesId species, ushort ability, byte? slot)
    {
        var data = SpeciesCatalog.Get(species);
        var pokemon = new PersistentPokemon(species, 7, ExperienceTables.For(data.GrowthRate, 7),
            NatureId.Hardy, new(), new(), ability);
        return (PartyPokemon.Create(personality, pokemon, [new MoveState(106, 21, 30)],
            new(PrimaryStatusCondition.ToxicPoison, 4), 11) with
            { AbilitySlot105 = slot, Nickname = "SILK", Pokerus = 0x21 }).Validate();
    }

    private static byte[] Envelope(TraversalSession session) =>
        CampaignEvolutionCodec105.Encode(CampaignBerrySaveCodec002.Encode(session), session);

    private static DecodedGameSave001 Decode(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 40 });
        return CampaignEvolutionCodec105.Decode(bytes, document.RootElement);
    }

    private static byte[] Alter(byte[] bytes, Action<JsonObject> change, bool rehash = true)
    {
        var envelope = JsonNode.Parse(bytes)!.AsObject();
        change(envelope);
        if (rehash)
        {
            var payload = envelope["state"]!.Deserialize<GameSaveStateV15Evolution>(GameSaveJson.Options)!;
            envelope["integritySha256"] = Convert.ToHexString(SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
        }
        return JsonSerializer.SerializeToUtf8Bytes(envelope, GameSaveJson.Options);
    }

    [Fact]
    public void LegacySaveKeepsUnknownSlotsAndExistingBytes()
    {
        var session = New();
        session.Party.Add(Member(100, SpeciesId.Wurmple, 19, null));
        session.GameState.CampaignServices005!.Storage.Deposit(new(0, 3), Member(101, (SpeciesId)266, 61, null));
        byte[] legacy = CampaignBerrySaveCodec002.Encode(session);
        var decoded = GameSaveIdentityCodec001.Decode(legacy);
        Assert.Null(decoded.AbilitySlots105);
        var restored = session.CreateGameSaveCandidate(decoded, advanceBerryTime002: false);
        Assert.Null(restored.Party.Slots[0]!.AbilitySlot105);
        Assert.Null(restored.GameState.CampaignServices005!.Storage.Get(new(0, 3))!.AbilitySlot105);
        Assert.Empty(CampaignEvolutionCodec105.Capture(restored));
        Assert.Equal(legacy, CampaignBerrySaveCodec002.Encode(restored));
        Assert.Throws<InvalidDataException>(() => CampaignEvolutionCodec105.Encode(legacy, session));
    }

    [Theory]
    [InlineData(false, 0, 267, 68)]
    [InlineData(false, 2, 267, 79)]
    [InlineData(true, 0, 269, 19)]
    [InlineData(true, 2, 269, 14)]
    public void ExplicitSlotSurvivesBothEvolutionsStorageAndDiskSave(bool cascoon, byte slot,
        ushort adultId, ushort adultAbility)
    {
        var session = New();
        uint personality = cascoon ? 0x00040001u : 0x00050001u;
        var wurmple = Member(personality, SpeciesId.Wurmple, slot == 0 ? (ushort)19 : (ushort)50, slot);
        var cocoon = SourceEvolutionRules105.PrepareByLevel(wurmple, 6)!;
        Assert.Equal((SpeciesId)(cascoon ? 268 : 266), cocoon.Pokemon.Species);
        Assert.Equal(61, cocoon.Pokemon.AbilityId);
        session.Party.Add(cocoon);
        var beforeRandom = session.GameState.RandomState;
        var storage = session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(2, 11), session.Party.Slots[0]!);
        session.Party.SetSlot(0, null);
        storage.SelectBox(2);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "EvolutionSaveV15", Guid.NewGuid().ToString("N")));
        var save = store.Save("cocoon.json", session);
        Assert.True(save.Success, save.Reason);
        var loaded = store.Load("cocoon.json", New());
        Assert.True(loaded.Success, loaded.Reason);
        var restored = loaded.Candidate!;
        var restoredStorage = restored.GameState.CampaignServices005!.Storage;
        var boxed = restoredStorage.Get(new(2, 11))!;
        Assert.Equal(slot, boxed.AbilitySlot105);
        Assert.Equal(2, restoredStorage.CurrentBox);
        Assert.Equal(JsonSerializer.Serialize(cocoon), JsonSerializer.Serialize(boxed));
        Assert.Equal(beforeRandom, restored.GameState.RandomState);
        restoredStorage.Remove(new(2, 11));
        restored.Party.Add(boxed);
        var ready = boxed with
        {
            Pokemon = boxed.Pokemon with
            { Level = 10, Experience = ExperienceTables.For(SpeciesCatalog.Get(boxed.Pokemon.Species).GrowthRate, 10) }
        };
        var adult = SourceEvolutionRules105.PrepareByLevel(ready, 9)!;
        Assert.Equal((SpeciesId)adultId, adult.Pokemon.Species);
        Assert.Equal(adultAbility, adult.Pokemon.AbilityId);
        Assert.Equal(slot, adult.AbilitySlot105);
        Assert.Equal(ready.Status, adult.Status);
        Assert.Equal(ready.Moves, adult.Moves);
        Assert.Equal(ready.Personality, adult.Personality);
    }

    [Fact]
    public void RestoreKeepsSharedOwnersAndLeavesUnrecordedKnowledgeAbsent()
    {
        var session = New();
        session.Party.Add(Member(11, (SpeciesId)266, 61, 2));
        session.Party.Add(Member(12, SpeciesId.Wurmple, 19, null));
        session.GameState.CampaignServices005!.Storage.PlaceFromPc005(new(3, 9), Member(13, (SpeciesId)268, 61, 0));
        var bytes = Envelope(session);
        var decoded = Decode(bytes);
        Assert.Equal(15, decoded.SchemaVersion);
        Assert.Equal(new[] { new SavedAbilitySlot105(11, 2), new SavedAbilitySlot105(13, 0) }, decoded.AbilitySlots105);
        var candidate = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(
            CampaignBerrySaveCodec002.Encode(session)), advanceBerryTime002: false);
        var party = candidate.Party;
        var storage = candidate.GameState.CampaignServices005!.Storage;
        var random = candidate.GameState.RandomState;
        CampaignEvolutionCodec105.Restore(candidate, decoded.AbilitySlots105!);
        Assert.Same(party, candidate.Party);
        Assert.Same(storage, candidate.GameState.CampaignServices005.Storage);
        Assert.Equal((byte)2, candidate.Party.Slots[0]!.AbilitySlot105);
        Assert.Null(candidate.Party.Slots[1]!.AbilitySlot105);
        Assert.Equal((byte)0, storage.Get(new(3, 9))!.AbilitySlot105);
        Assert.Equal(random, candidate.GameState.RandomState);
        CampaignEvolutionCodec105.Restore(candidate, decoded.AbilitySlots105!);
        Assert.Equal(random, candidate.GameState.RandomState);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("outOfRange")]
    [InlineData("wrongAbility")]
    [InlineData("empty")]
    [InlineData("null")]
    [InlineData("recursive")]
    public void ValidlyHashedInvalidSlotPayloadsFailBeforeRestore(string kind)
    {
        var session = New();
        session.Party.Add(Member(10, SpeciesId.Wurmple, 19, 0));
        var encoded = Envelope(session);
        var altered = Alter(encoded, root =>
        {
            var state = root["state"]!.AsObject();
            var rows = state["abilitySlots105"]!.AsArray();
            switch (kind)
            {
                case "missing": rows[0]!["personality"] = 999; break;
                case "duplicate": rows.Add(rows[0]!.DeepClone()); break;
                case "outOfRange": rows[0]!["slot"] = 3; break;
                case "wrongAbility": rows[0]!["slot"] = 2; break;
                case "empty": rows.Clear(); break;
                case "null": state["abilitySlots105"] = null; break;
                case "recursive": state["baseSave"] = root.DeepClone(); break;
            }
        });
        Assert.Throws<InvalidDataException>(() => Decode(altered));
        Assert.Equal((byte)0, session.Party.Slots[0]!.AbilitySlot105);
    }

    [Fact]
    public void IntegrityWrongCompatibilityAndDuplicateJsonPropertiesAreRejected()
    {
        var session = New();
        session.Party.Add(Member(10, SpeciesId.Wurmple, 19, 0));
        var encoded = Envelope(session);
        Assert.Throws<InvalidDataException>(() => Decode(Alter(encoded,
            root => root["state"]!["abilitySlots105"]![0]!["slot"] = 1, rehash: false)));
        Assert.Throws<InvalidDataException>(() => Decode(Alter(encoded, root => root["compatibility"] = "other")));
        var json = System.Text.Encoding.UTF8.GetString(encoded).Replace("\"slot\":0", "\"slot\":0,\"slot\":0");
        Assert.Throws<InvalidDataException>(() => Decode(System.Text.Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void CrossPartyPcDuplicatesAndStaleBaseSaveCannotAcquireExplicitKnowledge()
    {
        var session = New();
        session.Party.Add(Member(10, SpeciesId.Wurmple, 19, 0));
        var legacy = CampaignBerrySaveCodec002.Encode(session);
        session.Party.SetSlot(0, Member(10, (SpeciesId)269, 19, 0));
        Assert.Throws<InvalidDataException>(() => CampaignEvolutionCodec105.Encode(legacy, session));
        session.Party.SetSlot(0, Member(10, SpeciesId.Wurmple, 19, 0));
        session.GameState.CampaignServices005!.Storage.Deposit(new(0, 0), Member(10, SpeciesId.Wurmple, 19, null));
        Assert.Throws<InvalidDataException>(() => CampaignEvolutionCodec105.Capture(session));
    }

    [Fact]
    public void InvalidRestoreIsAtomicAndCannotEraseExistingExplicitSlot()
    {
        var session = New();
        session.Party.Add(Member(10, (SpeciesId)266, 61, null));
        session.GameState.CampaignServices005!.Storage.PlaceFromPc005(new(0, 0), Member(11, (SpeciesId)268, 61, null));
        var beforeParty = session.Party.Slots[0];
        var beforeBox = session.GameState.CampaignServices005.Storage.Get(new(0, 0));
        Assert.Throws<InvalidDataException>(() => CampaignEvolutionCodec105.Restore(session,
            [new(10, 0), new(11, 3)]));
        Assert.Same(beforeParty, session.Party.Slots[0]);
        Assert.Same(beforeBox, session.GameState.CampaignServices005.Storage.Get(new(0, 0)));
        session.Party.SetSlot(0, beforeParty! with { AbilitySlot105 = 2 });
        Assert.Throws<InvalidDataException>(() => CampaignEvolutionCodec105.Restore(session, [new(11, 0)]));
        Assert.Equal((byte)2, session.Party.Slots[0]!.AbilitySlot105);
    }
}
