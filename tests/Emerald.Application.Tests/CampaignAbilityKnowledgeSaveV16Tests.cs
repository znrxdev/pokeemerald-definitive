using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignAbilityKnowledgeSaveV16Tests
{
    private const string Compatibility = "canonical-domain-v16-ability-knowledge-v1";

    private static TraversalSession New()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        return session;
    }

    // Explicit component identities, not assertions of autonomous acquisition.
    private static PartyPokemon Member(uint personality, ushort species = 266, ushort ability = 61,
        byte? mask = null, byte? exact = null, byte level = 7)
    {
        var data = SpeciesCatalog.Get((SpeciesId)species);
        var pokemon = new PersistentPokemon((SpeciesId)species, level,
            ExperienceTables.For(data.GrowthRate, level), NatureId.Hardy, new(), new(), ability);
        return (PartyPokemon.Create(personality, pokemon, [new MoveState(106, 21, 30)],
            new(PrimaryStatusCondition.ToxicPoison, 4), 11) with
        {
            AbilitySlot105 = exact, AbilitySlotMask107 = mask, Nickname = "SILK", Pokerus = 0x21
        }).Validate();
    }

    private static TraversalSession Sample()
    {
        var session = New();
        session.Party.Add(Member(10, mask: 3));
        session.Party.Add(Member(12, species: 265, ability: 19));
        session.GameState.CampaignServices005!.Storage.PlaceFromPc005(new(2, 11), Member(11, species: 268, mask: 4));
        session.GameState.CampaignServices005.Storage.SelectBox(2);
        return session;
    }

    private static byte[] Envelope(TraversalSession session) =>
        CampaignAbilityKnowledgeCodec107.Encode(CampaignBerrySaveCodec002.Encode(session), session);

    private static JsonObject Node(byte[] bytes) => JsonNode.Parse(bytes)!.AsObject();

    private static byte[] Serialize(JsonObject value) =>
        JsonSerializer.SerializeToUtf8Bytes(value, GameSaveJson.Options);

    private static void Rehash(JsonObject envelope) => envelope["integritySha256"] =
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(envelope["state"], GameSaveJson.Options)));

    private static byte[] Alter(byte[] bytes, Action<JsonObject> change, bool rehash = true)
    {
        var envelope = Node(bytes);
        change(envelope);
        if (rehash) Rehash(envelope);
        return Serialize(envelope);
    }

    private static void Rejected(byte[] bytes)
    {
        var error = Record.Exception(() => GameSaveIdentityCodec001.Decode(bytes));
        Assert.NotNull(error);
        Assert.True(error is InvalidDataException or JsonException or FormatException or OverflowException,
            "Expected a controlled save validation rejection, got " + error);
    }

    private static byte[] IndependentEnvelope<T>(int version, string compatibility, T payload)
    {
        var state = JsonSerializer.SerializeToNode(payload, GameSaveJson.Options)!;
        var envelope = new JsonObject
        {
            ["format"] = "EmeraldDefinitive.GameSave", ["schemaVersion"] = version,
            ["compatibility"] = compatibility, ["state"] = state
        };
        Rehash(envelope);
        return Serialize(envelope);
    }

    private static byte[] BaseForVersion(int version, TraversalSession session)
    {
        // An explicit clock fixture is necessary for the V11 exact-seconds
        // capability. A fresh truck's still-unconfigured clock cannot own it.
        if (version >= 11) session.Events!.ClockState.Configure(0, 0);
        switch (version)
        {
            case 1: return GameSaveJson.Encode(session.CaptureGameSave());
            case 2: return IndependentEnvelope(2, GameSaveIdentityCodec001.V2Compatibility,
                new GameSaveStateV2Identity(session.CaptureGameSave(), session.GameState.PlayerIdentity!));
            case 3: return CampaignServicesSaveCodec.Encode(session, session.CaptureGameSave());
            case 4: return CampaignAcquisitionSaveCodec006.Encode(session);
            case 5: return CampaignBagSaveCodec008.Encode(session);
            case 6: return CampaignBerrySaveCodec002.Encode(session);
            case 7: return CampaignPokedexSaveCodec002.Encode(session);
            case 8:
                var campaign = CampaignBerrySaveCodec002.Capture(session);
                campaign = campaign with
                {
                    Domain = campaign.Domain with
                    {
                        World = campaign.Domain.World with
                        { Flags = campaign.Domain.World.Flags.Append(CampaignEasyChatSaveCodec002.ProfileFlag).Distinct().ToArray() }
                    }
                };
                return IndependentEnvelope(8, CampaignEasyChatSaveCodec002.Compatibility,
                    new GameSaveStateV8EasyChat(campaign, session.GameState.PokedexPreferences002,
                        new(533, 65535, 65535, 65535)));
            case 9:
                AddMailboxLetter(session);
                return CampaignWrittenMailCodec002.Encode(session);
            case 10: return CampaignRegisteredItemCodec002.Encode(session);
            case 11: return CampaignBerryTimeCodec002.Encode(BaseForVersion(10, session), 0);
            case 12: return CampaignQuestionnaireCodec002.Encode(BaseForVersion(11, session), new(533, 65535, 65535, 65535));
            case 13: return CampaignDailyCodec002.Encode(BaseForVersion(12, session), session.GameState.DailyState002!);
            case 14: return CampaignTelevisionCodec002.Encode(BaseForVersion(13, session), session.GameState.Television002!);
            case 15:
                session.Party.Add(Member(99, exact: 2));
                return CampaignEvolutionCodec105.Encode(BaseForVersion(14, session), session);
            default: throw new ArgumentOutOfRangeException(nameof(version));
        }
    }

    private static void AddMailboxLetter(TraversalSession session) =>
        session.GameState.CampaignServices005!.Mailbox002[0] = new(ItemId.OrangeMail, 265, "HOENN", 0x12345678,
            new ushort[] { 533, 4128, 65535, 65535, 526, 2611, 65535, 65535, 2601 });

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    [InlineData(11)] [InlineData(12)] [InlineData(13)] [InlineData(14)] [InlineData(15)]
    public void WrapsEachSupportedBaseWithoutLosingAnyDecodedCapabilities(int version)
    {
        var session = Sample();
        if (version <= 2)
        {
            // V1 / identity-only V2 have no PC payload. The same two masks
            // therefore belong to Party for these historical base contracts.
            var storage = session.GameState.CampaignServices005!.Storage;
            var boxed = storage.Get(new(2, 11))!;
            storage.Remove(new(2, 11));
            session.Party.Add(boxed);
        }
        byte[] baseSave = BaseForVersion(version, session);
        var previous = GameSaveIdentityCodec001.Decode(baseSave);
        Assert.Equal(version, previous.SchemaVersion);
        var expected = new[] { new SavedAbilityKnowledge107(10, 3), new SavedAbilityKnowledge107(11, 4) };
        byte[] bytes = CampaignAbilityKnowledgeCodec107.Encode(baseSave, session);
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(16, decoded.SchemaVersion);
        Assert.Equal(expected, decoded.AbilityKnowledge107);
        Assert.Equal(JsonSerializer.Serialize(previous with { SchemaVersion = 16, AbilityKnowledge107 = expected }),
            JsonSerializer.Serialize(decoded));
        using var json = JsonDocument.Parse(bytes, new() { MaxDepth = 40 });
        Assert.Equal(Compatibility, json.RootElement.GetProperty("compatibility").GetString());
        Assert.Equal(version, json.RootElement.GetProperty("state").GetProperty("baseSave").GetProperty("schemaVersion").GetInt32());
        var direct = CampaignAbilityKnowledgeCodec107.Decode(bytes, json.RootElement);
        Assert.Equal(JsonSerializer.Serialize(decoded), JsonSerializer.Serialize(direct));
    }

    [Fact]
    public void NoMasksPreserveTheExistingV15BytesAndLegacyUncertainty()
    {
        var session = New();
        session.Party.Add(Member(10, exact: 0));
        session.Party.Add(Member(12, level: 10)); // Unproven cocoon remains unknown.
        var baseSave = CampaignRegisteredItemCodec002.Encode(session);
        baseSave = CampaignDailyCodec002.Encode(baseSave, session.GameState.DailyState002!);
        baseSave = CampaignTelevisionCodec002.Encode(baseSave, session.GameState.Television002!);
        byte[] expected = CampaignEvolutionCodec105.Encode(baseSave, session);
        Assert.Empty(CampaignAbilityKnowledgeCodec107.Capture(session));
        Assert.Equal(expected, GameSaveIdentityCodec001.Encode(session));
        var decoded = GameSaveIdentityCodec001.Decode(expected);
        Assert.Equal(15, decoded.SchemaVersion);
        Assert.Null(decoded.AbilityKnowledge107);
        var restored = session.CreateGameSaveCandidate(decoded, advanceBerryTime002: false);
        Assert.Equal((byte)0, restored.Party.Slots[0]!.AbilitySlot105);
        Assert.Null(restored.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Null(restored.Party.Slots[1]!.AbilitySlot105);
        Assert.Null(restored.Party.Slots[1]!.AbilitySlotMask107);
        Assert.Null(SourceEvolutionRules105.PrepareByLevel(restored.Party.Slots[1]!, 9));
        Assert.Equal(expected, GameSaveIdentityCodec001.Encode(restored));
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Encode(expected, restored));
    }

    [Fact]
    public void AlsoWrapsTheCampaignVariantOfHistoricalSchemaTwo()
    {
        var session = New();
        session.Party.Add(Member(10, mask: 3));
        byte[] baseSave = CampaignSaveCodec.Encode(session, session.CaptureGameSave());
        byte[] bytes = CampaignAbilityKnowledgeCodec107.Encode(baseSave, session);
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(16, decoded.SchemaVersion);
        Assert.NotNull(decoded.Campaign);
        Assert.Equal(new[] { new SavedAbilityKnowledge107(10, 3) }, decoded.AbilityKnowledge107);
    }

    [Fact]
    public void UnrecordedDiagnosticZeroRemainsReadableAlongsideOtherRecordedMasks()
    {
        var session = Sample();
        session.Party.Add(Member(13, species: 265, ability: 0));
        var decoded = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session));
        var restored = session.CreateGameSaveCandidate(decoded, advanceBerryTime002: false);
        Assert.Equal((ushort)0, restored.Party.Slots[2]!.Pokemon.AbilityId);
        Assert.Null(restored.Party.Slots[2]!.AbilitySlot105);
        Assert.Null(restored.Party.Slots[2]!.AbilitySlotMask107);
    }

    [Theory]
    [InlineData(266, 267, 19, 3, 68)] [InlineData(268, 269, 19, 3, 19)]
    [InlineData(266, 267, 50, 4, 79)] [InlineData(268, 269, 50, 4, 14)]
    public void NewLegacyTransitionSurvivesPartyPcSaveAndTheSecondEvolutionWithoutAnExactSlot(
        ushort cocoonId, ushort adultId, ushort initialAbility, byte mask, ushort adultAbility)
    {
        var session = New();
        uint personality = cocoonId == 266 ? 0x00050001u : 0x00040001u;
        var wurmple = Member(personality, 265, initialAbility);
        var cocoon = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(wurmple, 6));
        Assert.Equal((SpeciesId)cocoonId, cocoon.Pokemon.Species);
        Assert.Null(wurmple.AbilitySlotMask107);
        var storage = session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(2, 11), cocoon);
        storage.SelectBox(2);
        var random = session.GameState.RandomState;
        byte[] bytes = GameSaveIdentityCodec001.Encode(session);
        Assert.Equal(16, GameSaveIdentityCodec001.Decode(bytes).SchemaVersion);
        var restored = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(bytes), advanceBerryTime002: false);
        var restoredStorage = restored.GameState.CampaignServices005!.Storage;
        var boxed = restoredStorage.Get(new(2, 11))!;
        Assert.Equal(2, restoredStorage.CurrentBox);
        Assert.Null(boxed.AbilitySlot105);
        Assert.Equal(mask, boxed.AbilitySlotMask107);
        Assert.Equal(JsonSerializer.Serialize(cocoon), JsonSerializer.Serialize(boxed));
        Assert.Equal(random, restored.GameState.RandomState);
        restoredStorage.Remove(new(2, 11));
        restored.Party.Add(boxed);
        var ready = boxed with { Pokemon = boxed.Pokemon with { Level = 10, Experience = 1000 } };
        var adult = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(ready, 9));
        Assert.Equal((SpeciesId)adultId, adult.Pokemon.Species);
        Assert.Equal(adultAbility, adult.Pokemon.AbilityId);
        Assert.Equal(mask, adult.AbilitySlotMask107);
        Assert.Null(adult.AbilitySlot105);
        Assert.Equal(ready.Personality, adult.Personality);
        Assert.Equal(ready.Moves, adult.Moves);
        Assert.Equal(ready.Status, adult.Status);
    }

    [Fact]
    public void RestoreKeepsBothOwnersExactSlotsUnrecordedMembersAndRandomState()
    {
        var session = Sample();
        session.Party.Add(Member(13, exact: 2));
        byte[] baseSave = CampaignEvolutionCodec105.Encode(CampaignBerrySaveCodec002.Encode(session), session);
        var previous = GameSaveIdentityCodec001.Decode(baseSave);
        var candidate = session.CreateGameSaveCandidate(previous, advanceBerryTime002: false);
        var rows = new[] { new SavedAbilityKnowledge107(10, 3), new SavedAbilityKnowledge107(11, 4) };
        var party = candidate.Party;
        var storage = candidate.GameState.CampaignServices005!.Storage;
        var random = candidate.GameState.RandomState;
        var exact = candidate.Party.Slots[2];
        CampaignAbilityKnowledgeCodec107.Restore(candidate, rows);
        Assert.Same(party, candidate.Party);
        Assert.Same(storage, candidate.GameState.CampaignServices005.Storage);
        Assert.Equal((byte)3, candidate.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Null(candidate.Party.Slots[0]!.AbilitySlot105);
        Assert.Equal((byte)4, storage.Get(new(2, 11))!.AbilitySlotMask107);
        Assert.Null(candidate.Party.Slots[1]!.AbilitySlotMask107);
        Assert.Same(exact, candidate.Party.Slots[2]);
        Assert.Equal((byte)2, candidate.Party.Slots[2]!.AbilitySlot105);
        Assert.Equal(random, candidate.GameState.RandomState);
        string before = JsonSerializer.Serialize(candidate.Party.Slots) + JsonSerializer.Serialize(storage.Snapshot());
        CampaignAbilityKnowledgeCodec107.Restore(candidate, rows);
        Assert.Equal(before, JsonSerializer.Serialize(candidate.Party.Slots) + JsonSerializer.Serialize(storage.Snapshot()));
        Assert.Equal(random, candidate.GameState.RandomState);
    }

    [Fact]
    public void PreparedKnowledgeIsPublishedOnlyAtCommitAndCancellationLeavesItAbsent()
    {
        var before = Member(0x00050001, 265, 19);
        var state = new ApplicationGameState(new([before]), new Sfc32Random(23).Capture());
        var entry = new EvolutionEntry105(0, before.Personality, SpeciesId.Wurmple, 6);
        var canceled = new BattleEvolutionBatch105(state, [entry]);
        Assert.Equal((byte)3, canceled.Current!.After.AbilitySlotMask107);
        Assert.Same(before, state.Party.Slots[0]);
        Assert.Null(state.Party.Slots[0]!.AbilitySlotMask107);
        var random = state.RandomState;
        canceled.Finish(canceled: true);
        Assert.True(canceled.Complete);
        Assert.Same(before, state.Party.Slots[0]);
        Assert.Null(state.Party.Slots[0]!.AbilitySlotMask107);
        var retry = new BattleEvolutionBatch105(state, [entry]);
        retry.Commit();
        Assert.Equal((byte)3, state.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Null(state.Party.Slots[0]!.AbilitySlot105);
        Assert.Equal(random, state.RandomState);
    }

    [Theory]
    [InlineData("maskZero")] [InlineData("maskOutsideBits")] [InlineData("maskByteOverflow")]
    [InlineData("maskNegative")] [InlineData("maskFractional")] [InlineData("maskString")]
    [InlineData("maskNull")] [InlineData("missingIdentity")] [InlineData("duplicateIdentity")]
    [InlineData("identityOverflow")] [InlineData("identityNegative")] [InlineData("identityFractional")]
    [InlineData("empty")] [InlineData("null")] [InlineData("nullRow")] [InlineData("missingMask")]
    [InlineData("extraRowField")] [InlineData("extraStateField")] [InlineData("extraRootField")]
    [InlineData("wrongFormat")] [InlineData("wrongCompatibility")] [InlineData("futureSchema")]
    [InlineData("baseZero")] [InlineData("baseFuture")] [InlineData("recursive")]
    [InlineData("incompatibleAbility")]
    public void EvenRehashedMalformedKnowledgeIsRejectedBeforePublishing(string kind)
    {
        var session = Sample();
        var before = session.Party.Slots[0];
        var boxed = session.GameState.CampaignServices005!.Storage.Get(new(2, 11));
        byte[] altered = Alter(Envelope(session), root =>
        {
            var state = root["state"]!.AsObject();
            var rows = state["abilityKnowledge107"]!.AsArray();
            var row = rows[0]!.AsObject();
            switch (kind)
            {
                case "maskZero": row["mask"] = 0; break;
                case "maskOutsideBits": row["mask"] = 8; break;
                case "maskByteOverflow": row["mask"] = 256; break;
                case "maskNegative": row["mask"] = -1; break;
                case "maskFractional": row["mask"] = 1.5; break;
                case "maskString": row["mask"] = "3"; break;
                case "maskNull": row["mask"] = null; break;
                case "missingIdentity": row["personality"] = 999; break;
                case "duplicateIdentity": rows.Add(row.DeepClone()); break;
                case "identityOverflow": row["personality"] = 4294967296L; break;
                case "identityNegative": row["personality"] = -1; break;
                case "identityFractional": row["personality"] = 10.5; break;
                case "empty": rows.Clear(); break;
                case "null": state["abilityKnowledge107"] = null; break;
                case "nullRow": rows[0] = null; break;
                case "missingMask": row.Remove("mask"); break;
                case "extraRowField": row["slot"] = 0; break;
                case "extraStateField": state["assumedHistory"] = true; break;
                case "extraRootField": root["ignored"] = true; break;
                case "wrongFormat": root["format"] = "Other"; break;
                case "wrongCompatibility": root["compatibility"] = "other"; break;
                case "futureSchema": root["schemaVersion"] = 17; break;
                case "baseZero": state["baseSave"]!["schemaVersion"] = 0; break;
                case "baseFuture": state["baseSave"]!["schemaVersion"] = 17; break;
                case "recursive": state["baseSave"] = root.DeepClone(); break;
                case "incompatibleAbility":
                    var baseSave = state["baseSave"]!.AsObject();
                    var pokemon = baseSave["state"]!["domain"]!["party"]![0]!;
                    pokemon["species"] = 265; pokemon["abilityId"] = 19;
                    row["mask"] = 4;
                    Rehash(baseSave);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        });
        Rejected(altered);
        Assert.Same(before, session.Party.Slots[0]);
        Assert.Same(boxed, session.GameState.CampaignServices005.Storage.Get(new(2, 11)));
    }

    [Fact]
    public void OuterAndInnerIntegrityAndDuplicatePropertiesAreIndependentlyEnforced()
    {
        var session = Sample();
        byte[] bytes = Envelope(session);
        Rejected(Alter(bytes, root => root["state"]!["abilityKnowledge107"]![0]!["mask"] = 4, rehash: false));
        Rejected(Alter(bytes, root => root["state"]!["baseSave"]!["integritySha256"] = new string('0', 64)));
        Rejected(Alter(bytes, root => root["integritySha256"] =
            root["integritySha256"]!.GetValue<string>().ToLowerInvariant(), rehash: false));
        string json = Encoding.UTF8.GetString(bytes);
        Rejected(Encoding.UTF8.GetBytes(json.Replace("\"mask\":3", "\"mask\":3,\"mask\":3")));
        Rejected(Encoding.UTF8.GetBytes(json.Replace("\"schemaVersion\":6", "\"schemaVersion\":6,\"schemaVersion\":6")));
    }

    [Theory]
    [InlineData("partyCount")] [InlineData("crossPartyPcIdentity")] [InlineData("pcDuplicatePosition")]
    [InlineData("pcOutOfBounds")] [InlineData("pcNullPokemon")] [InlineData("extraKnowledgeRow")]
    public void PartyAndPcShapeAndCapacityAreValidatedEvenWithBothHashesRecomputed(string kind)
    {
        var session = Sample();
        byte[] altered = Alter(Envelope(session), root =>
        {
            var outerState = root["state"]!.AsObject();
            var baseSave = outerState["baseSave"]!.AsObject();
            var domain = baseSave["state"]!["domain"]!;
            var pc = baseSave["state"]!["services"]!["boxPokemon"]!.AsArray();
            switch (kind)
            {
                case "partyCount": domain["party"]!.AsArray().RemoveAt(5); break;
                case "crossPartyPcIdentity": pc[0]!["pokemon"]!["personality"] = 10; break;
                case "pcDuplicatePosition": pc.Add(pc[0]!.DeepClone()); break;
                case "pcOutOfBounds": pc[0]!["box"] = 14; break;
                case "pcNullPokemon": pc[0]!["pokemon"] = null; break;
                case "extraKnowledgeRow": outerState["abilityKnowledge107"]!.AsArray().Add(
                    new JsonObject { ["personality"] = 1000, ["mask"] = 3 }); break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            Rehash(baseSave);
        });
        Rejected(altered);
    }

    [Fact]
    public void ExistingExactSlotInV15CannotBeContradictedByV16()
    {
        var session = New();
        session.Party.Add(Member(10, mask: 1, exact: 0));
        byte[] baseSave = CampaignEvolutionCodec105.Encode(CampaignBerrySaveCodec002.Encode(session), session);
        byte[] bytes = CampaignAbilityKnowledgeCodec107.Encode(baseSave, session);
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(new[] { new SavedAbilitySlot105(10, 0) }, decoded.AbilitySlots105);
        Rejected(Alter(bytes, root => root["state"]!["abilityKnowledge107"]![0]!["mask"] = 4));
        var restored = session.CreateGameSaveCandidate(decoded, advanceBerryTime002: false);
        Assert.Equal((byte)0, restored.Party.Slots[0]!.AbilitySlot105);
        Assert.Equal((byte)1, restored.Party.Slots[0]!.AbilitySlotMask107);
    }

    [Fact]
    public void StaleBaseAndDuplicateOwnedIdentitiesCannotAcquireKnowledge()
    {
        var session = Sample();
        byte[] oldBase = CampaignBerrySaveCodec002.Encode(session);
        session.Party.SetSlot(0, Member(10, species: 269, ability: 19, mask: 3));
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Encode(oldBase, session));
        session.Party.SetSlot(0, Member(10, mask: 3));
        session.GameState.CampaignServices005!.Storage.PlaceFromPc005(new(3, 3), Member(10));
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Capture(session));
    }

    [Fact]
    public void SameSpeciesAndIdCannotHideAStaleExactSlotInTheInnerV15()
    {
        var session = New();
        session.Party.Add(Member(10, exact: 0, mask: 1));
        byte[] oldBase = CampaignEvolutionCodec105.Encode(CampaignBerrySaveCodec002.Encode(session), session);
        session.Party.SetSlot(0, Member(10, exact: 2, mask: 4));
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Encode(oldBase, session));
    }

    [Fact]
    public void InvalidLastPcRowLeavesEarlierPartyAndPcMembersAndOwnersUntouched()
    {
        var source = Sample();
        var candidate = source.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(
            CampaignBerrySaveCodec002.Encode(source)), advanceBerryTime002: false);
        var party = candidate.Party;
        var storage = candidate.GameState.CampaignServices005!.Storage;
        var beforeParty = party.Slots[0];
        var beforeBox = storage.Get(new(2, 11));
        var random = candidate.GameState.RandomState;
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Restore(candidate,
            [new(10, 3), new(11, 8)]));
        Assert.Same(party, candidate.Party);
        Assert.Same(storage, candidate.GameState.CampaignServices005.Storage);
        Assert.Same(beforeParty, party.Slots[0]);
        Assert.Same(beforeBox, storage.Get(new(2, 11)));
        Assert.Equal(2, storage.CurrentBox);
        Assert.Equal(random, candidate.GameState.RandomState);
        Assert.Empty(CampaignAbilityKnowledgeCodec107.Capture(candidate));
        CampaignAbilityKnowledgeCodec107.Restore(candidate, [new(10, 3), new(11, 4)]);
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Restore(candidate,
            [new(10, 7), new(11, 4)]));
        Assert.Equal((byte)3, candidate.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Equal((byte)4, storage.Get(new(2, 11))!.AbilitySlotMask107);
    }

    [Fact]
    public void FullPartyAndAllFourteenBoxesRoundTripAllFourHundredTwentySixMasks()
    {
        var session = New();
        uint personality = 1;
        for (int slot = 0; slot < PartyState.MaxPartySize; slot++) session.Party.Add(Member(personality++, mask: 3));
        session.Party.SelectActive(0);
        var storage = session.GameState.CampaignServices005!.Storage;
        for (int box = 0; box < SourceStorageRules067.BoxCount; box++)
            for (int position = 0; position < SourceStorageRules067.BoxSize; position++)
                storage.PlaceFromPc005(new(box, position), Member(personality++, mask: 4));
        Assert.Equal(426, CampaignAbilityKnowledgeCodec107.Capture(session).Count);
        var random = session.GameState.RandomState;
        byte[] bytes = Envelope(session);
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        var rows = Assert.IsType<SavedAbilityKnowledge107[]>(decoded.AbilityKnowledge107);
        Assert.Equal(426, rows.Length);
        Assert.Equal(Enumerable.Range(1, 426).Select(value => (uint)value), rows.Select(row => row.Personality));
        var restored = session.CreateGameSaveCandidate(decoded, advanceBerryTime002: false);
        Assert.Equal(426, CampaignAbilityKnowledgeCodec107.Capture(restored).Count);
        Assert.Equal(random, restored.GameState.RandomState);
        Rejected(Alter(bytes, root => root["state"]!["abilityKnowledge107"]!.AsArray().Add(
            new JsonObject { ["personality"] = 9999, ["mask"] = 3 })));
    }

    [Fact]
    public void LongestExistingEnvelopeChainFitsCurrentDepthAndLimitsRemainFortyAndTwoMiB()
    {
        var session = Sample();
        AddMailboxLetter(session);
        byte[] bytes = CampaignAbilityKnowledgeCodec107.Encode(BaseForVersion(15, session), session);
        Assert.Equal(40, GameSaveJson.Options.MaxDepth);
        Assert.Equal(2 * 1024 * 1024, GameSaveJson.MaximumBytes);
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 40 });
        var layer = document.RootElement;
        foreach (int version in new[] { 16, 15, 14, 13, 12, 11, 10, 9 })
        {
            Assert.Equal(version, layer.GetProperty("schemaVersion").GetInt32());
            if (version != 9) layer = layer.GetProperty("state").GetProperty("baseSave");
        }
        var decoded = GameSaveIdentityCodec001.Decode(bytes);
        Assert.NotNull(decoded.AbilitySlots105);
        Assert.NotNull(decoded.WrittenMail002);
        Assert.NotNull(decoded.Questionnaire002);
        Assert.NotNull(decoded.LastBerryUpdateSeconds002);
        Assert.NotNull(decoded.DailyState002);
        Assert.NotNull(decoded.Television002);
        Assert.NotNull(decoded.AbilityKnowledge107);
        byte[] oversized = new byte[GameSaveJson.MaximumBytes + 1];
        Array.Fill(oversized, (byte)' ');
        bytes.CopyTo(oversized, 0);
        Rejected(oversized);
        Assert.Throws<InvalidDataException>(() => CampaignAbilityKnowledgeCodec107.Encode(oversized, session));
        var root = Node(bytes);
        JsonNode deep = JsonValue.Create(3)!;
        for (int i = 0; i < 41; i++) deep = new JsonArray(deep);
        root["state"]!["abilityKnowledge107"] = deep;
        Rejected(Encoding.UTF8.GetBytes(root.ToJsonString(new() { MaxDepth = 128 })));
    }
}
