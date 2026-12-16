using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal static partial class GameSaveMigration
{
    private static GameSaveState ReadExtension(JsonElement root, JsonElement state, int schema)
    {
        var (name, minimum) = schema switch
        {
            10 => ("registeredItem", 6),
            11 => ("lastBerryUpdateSeconds", 6),
            12 => ("questionnaire", 6),
            13 => ("daily", 6),
            14 => ("television", 13),
            15 => ("abilitySlots105", 1),
            16 => ("abilityKnowledge107", 1),
            17 => ("followerPersonality", 1),
            _ => throw new InvalidDataException("Unknown save extension.")
        };
        GameSaveJson.Shape(state, "baseSave " + name);
        var baseSave = state.GetProperty("baseSave");
        ValidateBase(baseSave, minimum, schema);

        // Cada descenso reduce la versión. Se recorre el documento original sin volver a abrir sus bytes.
        var saved = Read(baseSave);
        var node = state.GetProperty(name);
        if (schema >= 15)
            return ApplyPokemonExtension(root, saved, baseSave, node, schema);

        if (saved.Campaign is not { Timeline: { } timeline } campaign)
            throw new InvalidDataException("This extension requires the campaign clock.");
        switch (schema)
        {
            case 10:
                ushort registeredItem = node.GetUInt16();
                Verify(root, new { baseSave, registeredItem });
                ApplicationGameState.ValidateRegisteredKeyItem((ItemId)registeredItem);
                campaign = campaign with { RegisteredKeyItem = (ItemId)registeredItem };
                break;
            case 11:
                long lastBerryUpdateSeconds = node.GetInt64();
                Verify(root, new { baseSave, lastBerryUpdateSeconds });
                WorldClock.ValidateBerryCursor(timeline.Clock, lastBerryUpdateSeconds);
                campaign = campaign with { LastBerryUpdateSeconds = lastBerryUpdateSeconds };
                break;
            case 12:
                GameSaveJson.Shape(node, "first second third fourth");
                var questionnaire = Required<QuestionnaireAnswer>(node);
                Verify(root, new { baseSave, questionnaire });
                questionnaire.Validate();
                if (campaign.Services is null)
                    throw new InvalidDataException("A questionnaire requires campaign services.");
                campaign = campaign with { Questionnaire = questionnaire };
                break;
            case 13:
                GameSaveJson.Shape(node, "contract dailySeed weatherCycle trends");
                foreach (var trend in node.GetProperty("trends").EnumerateArray())
                    GameSaveJson.Shape(trend, "trendiness maximum gaining randomValue firstWord secondWord");
                var daily = Required<SavedDailyState>(node);
                Verify(root, new { baseSave, daily });
                _ = daily.Restore();
                campaign = campaign with { DailyState = daily };
                break;
            case 14:
                ValidateTelevisionShape(node);
                var television = Required<SavedTelevision>(node);
                Verify(root, new { baseSave, television });
                ValidateTelevision(saved, television);
                campaign = campaign with { Television = television };
                break;
        }
        return saved with { Campaign = campaign };
    }

    internal static void ValidateBase(JsonElement node, int minimum, int outer)
    {
        GameSaveJson.Shape(node, "format schemaVersion compatibility state integritySha256");
        int schema = node.GetProperty("schemaVersion").GetInt32();
        if (schema < minimum || schema >= outer)
            throw new InvalidDataException($"Invalid base schema {schema} for extension {outer}.");
    }

    private static GameSaveState ApplyPokemonExtension(JsonElement root, GameSaveState saved,
        JsonElement baseSave, JsonElement node, int schema)
    {
        if (schema == 17)
        {
            uint followerPersonality = node.GetUInt32();
            Verify(root, new { baseSave, followerPersonality });
            if (!saved.Domain.Party.Any(member => member?.Personality == followerPersonality))
                throw new InvalidDataException("The saved follower is absent from the party.");
            return saved with { FollowerPersonality = followerPersonality };
        }

        if (node.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Missing ability records.");
        foreach (var row in node.EnumerateArray())
            GameSaveJson.Shape(row, schema == 15 ? "personality slot" : "personality mask");
        if (schema == 15)
        {
            var slots = Required<SavedAbilitySlot[]>(node);
            Verify(root, new { baseSave, abilitySlots105 = slots });
            ValidateRows(saved, slots);
            return saved with { AbilitySlots = slots };
        }
        var knowledge = Required<SavedAbilityKnowledge[]>(node);
        Verify(root, new { baseSave, abilityKnowledge107 = knowledge });
        SavedAbilityMasks.ValidateRows(knowledge, SavedOwnedMembers(saved));
        return saved with { AbilityKnowledge = knowledge };
    }

    private static void ValidateTelevision(GameSaveState saved, SavedTelevision television)
    {
        var world = saved.Domain.World;
        if (television.Contract != TelevisionState.Contract || saved.Campaign?.DailyState is null ||
            world.Flags.Contains("FLAG_SYS_GAME_CLEAR") ||
            !world.Variables.TryGetValue(TraversalSession.TelevisionSteps, out int steps) || steps is < 0 or > 0xFFFFFF)
            throw new InvalidDataException("TV records require opening campaign context and steps.");
        var owner = TelevisionState.Restore(television.Shows);
        if (owner.Shows.Take(24).OfType<TvShow>().Any(show =>
            show.TrainerId != unchecked((ushort)saved.PlayerIdentity!.OriginalTrainerId) || show.PlayerName != world.PlayerName))
            throw new InvalidDataException("A local TV record must retain the player's name and trainer ID.");
    }

    internal static Dictionary<uint, PersistentPokemon> ValidateRows(GameSaveState decoded,
        IReadOnlyList<SavedAbilitySlot> rows)
    {
        var members = SavedOwnedMembers(decoded);
        var pokemon = members.ToDictionary(pair => pair.Key, pair => pair.Value.Pokemon);
        SavedAbilitySlots.ValidateRows(rows, pokemon);
        return pokemon;
    }

    internal static Dictionary<uint, PartyPokemon> SavedOwnedMembers(GameSaveState decoded)
    {
        if (decoded.Domain.Party is not { Length: PartyState.MaxPartySize })
            throw new InvalidDataException("Ability slots require a valid saved party.");
        var party = decoded.Domain.Party.OfType<SavedPokemon>();
        var boxed = decoded.Campaign?.Services?.BoxPokemon;
        if (decoded.Campaign?.Services is not null && (boxed is null ||
            boxed.Length > PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize ||
            boxed.Any(entry => entry?.Pokemon is null) ||
            boxed.Select(entry => (entry.Box, entry.Position)).Distinct().Count() != boxed.Length ||
            boxed.Any(entry => entry.Box < 0 || entry.Box >= PokemonStorageRules.BoxCount ||
                entry.Position < 0 || entry.Position >= PokemonStorageRules.BoxSize)))
            throw new InvalidDataException("Ability slots require valid saved PC slots.");
        var members = party.Concat(boxed?.Select(entry => entry.Pokemon) ?? Enumerable.Empty<SavedPokemon>()).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("Duplicate Pokémon identity across the saved Party and PC.");
        foreach (var member in members) GameSaveValidation.ValidatePokemon(member);
        var pokemon = members.ToDictionary(member => member.Personality, member => TraversalSession.FromSaved(member)!);
        if (decoded.AbilitySlots is { } explicitSlots)
        {
            var ids = new HashSet<uint>();
            foreach (var row in explicitSlots)
            {
                if (!ids.Add(row.Personality) || !pokemon.TryGetValue(row.Personality, out var member))
                    throw new InvalidDataException("Invalid exact ability identity in the base save.");
                pokemon[row.Personality] = (member with { AbilitySlot105 = row.Slot }).Validate();
            }
        }
        return pokemon;
    }
}
