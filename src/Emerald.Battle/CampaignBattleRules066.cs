using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Source-reviewed GEN9 campaign creation, initial learnsets and first-battle reward profile.</summary>
public static class CampaignBattleRules066
{
    public sealed record InitialMove(int Level,ushort Id,string Symbol);
    private sealed record Rules(int Schema,int Generation,int StarterLevel,int EnemyLevel,int FirstBattleFleeHpPercent,int ExpDivisor,int[] ExpScalingFactors,Dictionary<string,InitialMove[]> InitialMoves,Dictionary<string,ushort> StarterAbilities,int LeafageId,int EvCap,int ZigzagoonSpeedEv,Dictionary<string,string> SourceHashes);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        using var stream=typeof(CampaignBattleRules066).Assembly.GetManifestResourceStream("Emerald.Battle.Data.campaign-battle-066.json")??throw new InvalidDataException("Campaign battle source facts missing.");
        var data=JsonSerializer.Deserialize<Rules>(stream)??throw new InvalidDataException("Empty campaign battle rules.");
        if(data.Schema!=1||data.Generation!=BattleSourceRules.Generation||data.StarterLevel!=5||data.EnemyLevel!=2||data.FirstBattleFleeHpPercent!=20||data.ExpDivisor!=5||data.ExpScalingFactors.Length<=210||data.InitialMoves.Count!=4||data.LeafageId!=(int)MoveId.Leafage||data.EvCap!=252||data.ZigzagoonSpeedEv!=1||data.SourceHashes.Count!=16||data.SourceHashes.Values.Any(h=>h.Length!=64))throw new InvalidDataException("Unreviewed campaign battle profile.");
        return data;
    }
    public static int StarterLevel=>Data.StarterLevel;
    public static int EnemyLevel=>Data.EnemyLevel;
    public static int FleeThreshold=>Data.FirstBattleFleeHpPercent;
    public static int EvCap=>Data.EvCap;
    public static bool IgnoresBurn(ushort ability)=>ability==Data.StarterAbilities["ABILITY_GUTS"];
    public static EffortValues EnemyEvYield=>new(0,0,0,(ushort)Data.ZigzagoonSpeedEv,0,0);
    public static IReadOnlyList<MoveId> InitialMoves(SpeciesId species,int level)
    {
        if(level>5||!Data.InitialMoves.TryGetValue(species.ToString(),out var rows))throw new NotSupportedException("Unreviewed campaign learnset/level.");
        var moves=rows.Where(m=>m.Level<=level).Select(m=>(MoveId)m.Id).Distinct().TakeLast(4).ToArray();
        foreach(var move in moves){_=MoveCatalog.Get(move);_=BattleSourceRules.Priority(move);_=SourceCriticalRules.Move(move);}
        if(moves.Length==0)throw new NotSupportedException("No executable initial source moves.");return moves;
    }
    public static PartyPokemon Create(SpeciesId species,byte level,ref Sfc32Random random)
    {
        if(level>5||!Data.InitialMoves.ContainsKey(species.ToString()))throw new NotSupportedException("Unreviewed campaign learnset/level.");
        return SourceProgressionRules067.CreateOrdinaryWild(species,level,ref random);
    }
    public static uint FirstWildExperience(PersistentPokemon defeated,PersistentPokemon recipient)
    {
        if(defeated.Species!=SpeciesId.Zigzagoon||defeated.Level!=Data.EnemyLevel||recipient.Level!=Data.StarterLevel)throw new NotSupportedException("Reward modifiers must be verified for this encounter.");
        ulong value=(uint)(SpeciesCatalog.Get(defeated.Species).ExperienceYield*defeated.Level/Data.ExpDivisor);
        return checked((uint)(value*(uint)Data.ExpScalingFactors[defeated.Level*2+10]/(uint)Data.ExpScalingFactors[defeated.Level+recipient.Level+10]+1));
    }
    public static ushort StarterAttack(ushort attack,PersistentPokemon pokemon,PokemonType type,ushort? hp)
    {
        if(hp is null||hp>pokemon.CalculateStats().Hp/3)return attack;
        string? symbol=type switch{PokemonType.Grass=>"ABILITY_OVERGROW",PokemonType.Fire=>"ABILITY_BLAZE",PokemonType.Water=>"ABILITY_TORRENT",_=>null};
        return symbol is not null&&pokemon.AbilityId==Data.StarterAbilities[symbol]?checked((ushort)Math.Max(1,((uint)attack*6144+2047)>>12)):attack;
    }
}
