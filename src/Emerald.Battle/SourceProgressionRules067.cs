using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Original Gen9 learnsets/EV yields for the current executable species set.
/// EXP context is an ordinary untraded participant without Lucky Egg, affection or EXP Charm.</summary>
public static class SourceProgressionRules067
{
    private sealed record MoveRow(byte Level,ushort Id,string Symbol);
    private sealed record SpeciesRow(ushort Id,string Name,MoveRow[] Moves,ushort[] Effort,int UnevolvedBonusLevel,string SourcePath,string SourceSha256,string LearnsetSymbol);
    private sealed record Document(int Schema,int Generation,SpeciesRow[] Species,uint[] ScalingFactors,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
    private static readonly Document Data=Load();
    private static readonly IReadOnlyDictionary<SpeciesId,SpeciesRow> Species=Data.Species.ToDictionary(row=>(SpeciesId)row.Id);
    private static Document Load()
    {
        using var stream=typeof(SourceProgressionRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.progression-067.json")??throw new InvalidDataException("Missing source progression data.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source progression data.");
        if(data.Schema!=1||data.Generation!=9||data.ScalingFactors.Length<=210||data.SourcePlanSha256.Length!=64
           ||!data.Species.Select(row=>(SpeciesId)row.Id).Order().SequenceEqual(Enum.GetValues<SpeciesId>().Order())
           ||data.Species.Any(row=>row.Effort.Length!=6||row.Effort.Any(v=>v>3)||row.Moves.Length==0||row.Moves.Any(m=>m.Level>100)||!data.SourceHashes.TryGetValue(row.SourcePath,out var hash)||hash!=row.SourceSha256))
            throw new InvalidDataException("Unreviewed source progression profile.");
        return data;
    }
    public static IReadOnlyList<LevelUpMove> Learnset(SpeciesId species)=>Species[species].Moves.Select(m=>new LevelUpMove(m.Level,(MoveId)m.Id)).ToArray();
    public static IReadOnlyList<MoveId> InitialMoves(SpeciesId species,byte level)
    {
        if(level is <1 or >100)throw new ArgumentOutOfRangeException(nameof(level));
        var moves=Learnset(species).Where(move=>move.Level<=level).Select(move=>move.Move).Distinct().TakeLast(4).ToArray();
        if(moves.Length==0)throw new NotSupportedException("No source moves available for "+species);
        foreach(var move in moves){_=MoveCatalog.Get(move);_=BattleSourceRules.Priority(move);_=SourceCriticalRules.Move(move);}
        return moves;
    }
    public static PartyPokemon CreateOrdinaryWild(SpeciesId species,byte level,ref Sfc32Random random)
    {
        var data=SpeciesCatalog.Get(species);var moves=InitialMoves(species,level);
        if(data.PerfectIVCount!=0)throw new NotSupportedException("Guaranteed perfect wild IVs are not supported.");
        uint personality=random.Next32(),ivs=random.Next32();
        var values=new IndividualValues((byte)(ivs&31),(byte)(ivs>>5&31),(byte)(ivs>>10&31),(byte)(ivs>>16&31),(byte)(ivs>>21&31),(byte)(ivs>>26&31));
        int abilityIndex=data.Abilities[1]!=0?(int)(personality&1):0;
        var pokemon=new PersistentPokemon(species,level,ExperienceTables.For(data.GrowthRate,level),(NatureId)(personality%25),values,new(),checked((ushort)data.Abilities[abilityIndex]));
        return PartyPokemon.Create(personality,pokemon,moves.Select(move=>new MoveState((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)));
    }
    public static EffortValues Yield(SpeciesId species)
    {
        var v=Species[species].Effort;return new(v[0],v[1],v[2],v[3],v[4],v[5]);
    }
    public static uint Experience(PersistentPokemon defeated,PersistentPokemon recipient)
    {
        if(recipient.Level>=100)return 0;
        ulong value=(uint)(SpeciesCatalog.Get(defeated.Species).ExperienceYield*defeated.Level/5);
        int evolution=Species[recipient.Species].UnevolvedBonusLevel;
        if(evolution>0&&recipient.Level>=evolution)value=value*4915/4096;
        value=value*Data.ScalingFactors[defeated.Level*2+10]/Data.ScalingFactors[defeated.Level+recipient.Level+10]+1;
        uint maximum=ExperienceTables.For(SpeciesCatalog.Get(recipient.Species).GrowthRate,100);
        return (uint)Math.Min(value,maximum>recipient.Experience?maximum-recipient.Experience:0u);
    }
    public static EffortValues YieldFor(SpeciesId defeated,PartyPokemon recipient)
    {
        var value=Yield(defeated);int multiplier=PokerusRules121.ExplicitEffortMultiplier(recipient.Pokerus);
        return new((ushort)(value.Hp*multiplier),(ushort)(value.Attack*multiplier),(ushort)(value.Defense*multiplier),
            (ushort)(value.Speed*multiplier),(ushort)(value.SpecialAttack*multiplier),(ushort)(value.SpecialDefense*multiplier));
    }
    public static EffortValues AddEffort(EffortValues current,EffortValues yield,int perStatCap=252)
    {
        ushort[] values=[current.Hp,current.Attack,current.Defense,current.Speed,current.SpecialAttack,current.SpecialDefense];
        ushort[] add=[yield.Hp,yield.Attack,yield.Defense,yield.Speed,yield.SpecialAttack,yield.SpecialDefense];
        int total=values.Sum(v=>(int)v);
        for(int i=0;i<6;i++){int gain=Math.Max(0,Math.Min(add[i],Math.Min(perStatCap-values[i],510-total)));values[i]+=(ushort)gain;total+=gain;}
        return new(values[0],values[1],values[2],values[3],values[4],values[5]);
    }
    public static PartyExperienceProgressionResult Preview(PartyPokemon member,PersistentPokemon defeated,IEnumerable<LevelUpMove>? levelUpLearnset=null)
    {
        if(member.IsFainted)throw new InvalidOperationException("Fainted recipients cannot receive ordinary battle EXP.");
        uint reward=Experience(defeated,member.Pokemon);
        var withEffort=member with{Pokemon=member.Pokemon with{EVs=AddEffort(member.Pokemon.EVs,YieldFor(defeated.Species,member))}};
        var learnset=(levelUpLearnset??Learnset(member.Pokemon.Species)).ToArray();
        var preview=ExperienceProgression.ApplyToPartyMember(withEffort,reward,learnset);
        // Full movesets defer replacement. Validate every newly eligible move now,
        // before either active or inactive owners commit EXP/EV or a pending choice.
        foreach(var move in learnset.Where(m=>m.Level>preview.OldLevel&&m.Level<=preview.NewLevel))_=MoveCatalog.Get(move.Move);
        return preview;
    }
}
