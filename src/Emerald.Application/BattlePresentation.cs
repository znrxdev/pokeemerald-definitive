using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public enum CampaignBattleCommand { Up,Down,Left,Right,Confirm,Cancel,ToggleMega }
public enum CampaignBattleTerrain { Grass, Pond, Water }

public static class CampaignBattleTerrainRules
{
    /// <summary>Normal outdoor water used by the current Surf/encounter contract.
    /// Source BattleSetup_GetEnvironmentId checks the destination metatile.</summary>
    public static CampaignBattleTerrain ForSurfTile(int behavior)
    {
        if (!SourceSurfRules002.IsOrdinaryWater(behavior))
            throw new NotSupportedException("Battle terrain requires a reviewed ordinary Surf destination.");
        // MetatileBehavior_IsDeepOrOceanWater: interior deep, deep, ocean.
        return behavior is 17 or 18 or 21 ? CampaignBattleTerrain.Water : CampaignBattleTerrain.Pond;
    }
}
public sealed record CampaignMoveView(MoveId Id,string Name,byte Pp,byte MaxPp)
{
    public PokemonType? Type {get;init;}
}
public sealed record CampaignBattleSnapshot(string ExecutionId,long Revision,string Phase,int StarterSelection,bool Yes,int ActionSelection,int MoveSelection,string Message,SpeciesId? Player,SpeciesId? Opponent,byte PlayerLevel,byte OpponentLevel,ushort PlayerHp,ushort PlayerMaxHp,ushort OpponentHp,ushort OpponentMaxHp,IReadOnlyList<CampaignMoveView> Moves,string? Outcome,Sfc32State RandomState,IReadOnlyList<string>? Choices=null,int ChoiceSelection=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MegaAvailable { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MegaSelected { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    [System.Text.Json.Serialization.JsonPropertyName("Terrain002")]
    public CampaignBattleTerrain Terrain {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerAirborne002")]
    public bool PlayerAirborne {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    [System.Text.Json.Serialization.JsonPropertyName("OpponentAirborne002")]
    public bool OpponentAirborne {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("PlayerIdentity003")]
    public uint PlayerIdentity {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("OpponentIdentity003")]
    public uint OpponentIdentity {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerShiny002")]
    public bool? PlayerShiny {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("OpponentShiny002")]
    public bool? OpponentShiny {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerBall002")]
    public ItemId? PlayerBall {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("OpponentBall002")]
    public ItemId? OpponentBall {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("PlayerTrainerSymbol002")]
    public string? PlayerTrainerSymbol {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("CatchTutorial002")]
    public bool CatchTutorial {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("TrainerSummary002")]
    public TrainerPartySummary? TrainerSummary { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerTrainerStanding002")]
    public bool PlayerTrainerStanding {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("PlayerEntryHp003")]
    public ushort? PlayerEntryHp {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("OpponentEntryHp003")]
    public ushort? OpponentEntryHp {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public PrimaryStatusCondition? PlayerEntryStatus { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public PrimaryStatusCondition? OpponentEntryStatus { get; init; }
    public string? PlayerName {get;init;}
    public string? OpponentName {get;init;}
    public PrimaryStatusCondition PlayerStatus {get;init;}
    public PrimaryStatusCondition OpponentStatus {get;init;}
    public BattleExperienceView? PlayerExperience {get;init;}
    public BattleDisplayGender? PlayerGender {get;init;}
    public BattleDisplayGender? OpponentGender {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("Bag005")]
    public CampaignMenuView? BattleBag {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("ItemTargetSlot005")]
    public int? ItemTargetSlot {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("Party005")]
    public CampaignMenuView? Party {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("CaptureDex006")]
    public SpeciesId? CaptureDex {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("CaptureDisplay008")]
    public SpeciesId? CaptureDisplay {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventPokemonSelectionView? PokemonSelection { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("CaptureYesNo006")]
    public bool CaptureYesNo {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("CaptureChoice006")]
    public int CaptureChoice {get;init;}
    [System.Text.Json.Serialization.JsonPropertyName("CaptureNickname006")]
    public PokemonNicknameView? CaptureNickname {get;init;}
}
public sealed record CampaignTurn(int Number,MoveId PlayerMove,MoveId? OpponentMove,TurnResult? Result,string Outcome,Sfc32State Before,Sfc32State After);
