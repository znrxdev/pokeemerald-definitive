using Emerald.Core;
using Emerald.World;
using System.Text.Json.Serialization;

namespace Emerald.Application;

public sealed record SavedPokemon(uint Personality, ushort Species, byte Level, uint Experience, NatureId Nature,
    byte[] IVs, ushort[] EVs, ushort AbilityId, ushort Hp, SavedMove[] Moves, PrimaryStatusCondition Status,
    byte ToxicCounter, byte SleepTurns, string? Nickname, ushort? HeldItem, byte? Pokerus);
public sealed record SavedMove(int Id, byte Pp, byte MaxPp);
public sealed record SavedItem(ushort Id, ushort Count);
public sealed record SavedInventory(int DistinctItemCapacity, string? SourcePocketProfile, SavedItem[] Items);
public sealed record SavedRandom(uint A, uint B, uint C, uint Counter, uint Stream);
public sealed record SavedDomain(SavedPokemon?[] Party, int ActiveSlot, SavedInventory Inventory, uint Money,
    SavedRandom WorldRandom, WorldPersistentState World, NativeObjectPersistentState Actors);

public sealed record GameSaveResult(bool Success, string Reason, string? PreparedFile = null, string? PreviousFile = null);
public sealed record GameLoadResult(bool Success, string Reason, TraversalSession? Candidate = null);

public sealed record SavedAbilityKnowledge(uint Personality, byte Mask);

public sealed record CampaignTimeline(string RngContract, WorldScenePersistentState Scene, CampaignClockSnapshot Clock,
    SavedItem[] PcItems, uint?[] PartyOriginalTrainerIds);

public sealed record SavedDailyState(string Contract, uint DailySeed, byte WeatherCycle, DewfordTrendState[] Trends)
{
    internal CampaignDailyState Restore()
    {
        if (Contract != CampaignDailyState.Contract)
            throw new InvalidDataException("Unknown daily-state provenance.");
        return CampaignDailyState.Restore(DailySeed, WeatherCycle, Trends);
    }
    internal static SavedDailyState Capture(CampaignDailyState state) =>
        new(CampaignDailyState.Contract, state.DailySeed, state.WeatherCycle, state.Trends.ToArray());
}

public sealed record SavedAbilitySlot(uint Personality, byte Slot);

public sealed record SavedBoxPokemon(int Box, int Position, SavedPokemon Pokemon,
    uint? OriginalTrainerId, PokemonOrigin? Origin);

public sealed record SavedDayCarePokemon(int Slot, SavedPokemon Pokemon, uint TrainingExperience,
    uint? OriginalTrainerId, PokemonOrigin? Origin, byte? AbilitySlot, byte? AbilityMask);

public sealed record CampaignServicesState(PokemonOrigin?[] PartyOrigins, ushort[] BagOrder,
    int CurrentBox, string[] BoxNames, byte[] Wallpapers, SavedBoxPokemon[] BoxPokemon)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WaldaWallpaper? Walda
    {
        get; init;
    }
}

public sealed record SavedTelevision(string Contract, TvShow?[] Shows);

public sealed record SavedMailLetter(ushort Item, ushort Species, string Author, uint AuthorTrainerId, ushort[] Words)
{
    internal WrittenMail ToLetter() => new((ItemId)Item, Species, Author, AuthorTrainerId, Words);
    internal static SavedMailLetter? FromLetter(WrittenMail? letter) => letter is null
        ? null : new((ushort)letter.Item, letter.Species, letter.Author, letter.AuthorTrainerId, letter.Words.ToArray());
}

public sealed record SavedCampaignMail(SavedMailLetter?[] Party, SavedMailLetter?[] Mailbox);

public sealed record LocalClockReading(bool Configured, int MinutesOfDay);
public sealed record OpeningCampaign(string RngContract, OpeningScene Scene, LocalClockReading Clock,
    SavedItem[] PcItems, uint?[] PartyOriginalTrainerIds);

// Older campaigns recorded only named trees at initialization, without an absolute timestamp.
public sealed record OpeningScene(bool FreshCampaign, MapPosition? DynamicWarp, string? Respawn,
    Dictionary<string, string> SourceGraphics, InitialBerryTree[] BerryTrees, int? BerryTimeOriginMinutes,
    string? SavedMusic, SourceMetatileChange[] SourceMetatiles)
{
    internal WorldScenePersistentState ToScene() => new(FreshCampaign, DynamicWarp, Respawn,
        SourceGraphics, WorldState.IndexInitialBerryTrees(BerryTrees), BerryTimeOriginMinutes, SavedMusic, SourceMetatiles);
}
