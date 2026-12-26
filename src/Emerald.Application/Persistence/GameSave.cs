using Emerald.Core;
using Emerald.Content;
using System.Text.Json.Serialization;

namespace Emerald.Application;

public sealed record GameSave(string Format, int SchemaVersion, string Compatibility, GameSaveState State,
    string IntegritySha256)
{
    public const int CurrentSchema = 18;
    public const string CurrentCompatibility = "emerald-canonical-v18";
}

public sealed record GameSaveState(SavedDomain Domain, PlayerTrainerIdentity? PlayerIdentity,
    InventoryStack[]? BagStacks, CampaignSaveData? Campaign, SavedAbilitySlot[]? AbilitySlots,
    SavedAbilityKnowledge[]? AbilityKnowledge, uint? FollowerPersonality)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeBikeKind? MountedBike { get; init; }
}

public sealed record CampaignSaveData(CampaignTimeline? Timeline, CampaignServicesState? Services,
    CampaignAcquisitionCheckpoint? Acquisition, PokedexSettings? PokedexPreferences, EasyChatProfile? EasyChatProfile,
    SavedCampaignMail? WrittenMail, ItemId? RegisteredKeyItem, long? LastBerryUpdateSeconds,
    QuestionnaireAnswer? Questionnaire, SavedDailyState? DailyState, SavedTelevision? Television)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavedDayCarePokemon[]? DayCare { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavedBreeding? Breeding { get; init; }

    // Antes del reloj absoluto solo se conocían los minutos del día. World aplica esa
    // conversión al restaurar la escena con el reloj local de la sesión candidata.
    [JsonIgnore]
    internal OpeningCampaign? Opening { get; init; }
}
