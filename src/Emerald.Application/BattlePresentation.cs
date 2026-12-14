using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public enum CampaignBattleCommand { Up,Down,Left,Right,Confirm,Cancel,ToggleMega }
public enum CampaignBattleTerrain002 { Grass, Pond, Water }

public static class CampaignBattleTerrainRules002
{
    /// <summary>Normal outdoor water used by the current Surf/encounter contract.
    /// Source BattleSetup_GetEnvironmentId checks the destination metatile.</summary>
    public static CampaignBattleTerrain002 ForSurfTile(int behavior)
    {
        if (!SourceSurfRules002.IsOrdinaryWater(behavior))
            throw new NotSupportedException("Battle terrain requires a reviewed ordinary Surf destination.");
        // MetatileBehavior_IsDeepOrOceanWater: interior deep, deep, ocean.
        return behavior is 17 or 18 or 21 ? CampaignBattleTerrain002.Water : CampaignBattleTerrain002.Pond;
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
    public CampaignBattleTerrain002 Terrain002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PlayerAirborne002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OpponentAirborne002 {get;init;}
    public uint PlayerIdentity003 {get;init;}
    public uint OpponentIdentity003 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? PlayerShiny002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? OpponentShiny002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ItemId? PlayerBall002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ItemId? OpponentBall002 {get;init;}
    public string? PlayerTrainerSymbol002 {get;init;}
    public bool CatchTutorial002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TrainerPartySummary002? TrainerSummary002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PlayerTrainerStanding002 {get;init;}
    public ushort? PlayerEntryHp003 {get;init;}
    public ushort? OpponentEntryHp003 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public PrimaryStatusCondition? PlayerEntryStatus002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public PrimaryStatusCondition? OpponentEntryStatus002 { get; init; }
    public string? PlayerName {get;init;}
    public string? OpponentName {get;init;}
    public PrimaryStatusCondition PlayerStatus {get;init;}
    public PrimaryStatusCondition OpponentStatus {get;init;}
    public BattleExperienceView001? PlayerExperience {get;init;}
    public BattleDisplayGender001? PlayerGender {get;init;}
    public BattleDisplayGender001? OpponentGender {get;init;}
    public CampaignMenuView001? Bag005 {get;init;}
    public int? ItemTargetSlot005 {get;init;}
    public CampaignMenuView001? Party005 {get;init;}
    public SpeciesId? CaptureDex006 {get;init;}
    public SpeciesId? CaptureDisplay008 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventPokemonSelectionView? PokemonSelection { get; init; }
    public bool CaptureYesNo006 {get;init;}
    public int CaptureChoice006 {get;init;}
    public PokemonNicknameView005? CaptureNickname006 {get;init;}
}
public sealed record CampaignTurn066(int Number,MoveId PlayerMove,MoveId? OpponentMove,TurnResult? Result,string Outcome,Sfc32State Before,Sfc32State After);
