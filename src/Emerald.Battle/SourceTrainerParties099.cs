using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>One source local-personality/party projection for all verified normal profiles.
/// Caller supplies the local state; native struct CRC/OTID/global RNG remain separate boundaries.</summary>
public static class SourceTrainerParties099
{
    internal sealed record Mon(ushort Species,byte Level,int[] Ivs,byte Nature,byte AbilitySlot,MoveId[]? Moves=null);
    internal sealed record Trainer(string Symbol,ushort TrainerId,Mon[] Members,ulong? AiFlags=null);
    private sealed record Document(int Schema,uint LocalRngStream,int[] NatureAdjustLut,Trainer[] Trainers,Dictionary<string,string> SourceHashes);
    private static readonly Document Data=Load();
    private static readonly IReadOnlyDictionary<string,Trainer> Trainers=Data.Trainers.ToDictionary(t=>t.Symbol,StringComparer.Ordinal);
    public static IReadOnlyCollection<string> Symbols=>Array.AsReadOnly(Trainers.Keys.Order(StringComparer.Ordinal).ToArray());
    public static TrainerAiFlags CampaignAiFlags(string symbol)=>(TrainerAiFlags)(SemanticProfile(symbol).AiFlags??1UL);
    internal static Trainer SemanticProfile(string symbol) => Trainers.TryGetValue(symbol, out var profile) ? profile
        : ProjectTrainerCatalog.Find(symbol) is { } authored
            ? new Trainer(authored.Symbol, authored.Id, authored.Members.Select(member =>
                new Mon(member.Species, member.Level, member.Ivs, member.Nature, member.AbilitySlot, member.Moves)).ToArray(),
                (ulong)TrainerAiFlags.BasicTrainer)
            : throw new NotSupportedException("Trainer party profile unavailable: " + symbol);
    internal static IReadOnlyDictionary<string,string> SemanticSourceHashes=>Data.SourceHashes;
    private static Document Load()
    {
        using var stream=typeof(SourceTrainerParties099).Assembly.GetManifestResourceStream("Emerald.Battle.Data.trainer-parties-099.json")??throw new InvalidDataException("Missing trainer party source profiles.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source trainer profiles.");
        if(data.Schema!=1||data.LocalRngStream!=1||data.NatureAdjustLut.Length!=25||data.SourceHashes.Count!=5||data.SourceHashes.Values.Any(h=>h.Length!=64)||data.Trainers.Any(t=>t.Members.Length is <1 or >6||t.Members.Any(m=>m.Level is <1 or >100||m.Nature!=0||m.AbilitySlot!=0||m.Ivs.Length!=6||m.Ivs.Any(iv=>iv is <0 or >31))))throw new InvalidDataException("Unreviewed normal trainer party profile.");
        return data;
    }
    public static TrainerPartyProjection GenerateFromVerifiedLocalState(string symbol,Sfc32State initial)
    {
        if(initial.Stream!=Data.LocalRngStream)throw new ArgumentException("Source trainer local RNG uses stream1.",nameof(initial));
        var trainer = SemanticProfile(symbol);
        var random=new Sfc32Random(0);random.Restore(initial);var members=new List<PartyPokemon>();
        foreach(var mon in trainer.Members)
        {
            // Same trainer_util.c transcription used by M12, shared rather than copied per trainer.
            uint personality=unchecked((random.Next32()&0xffffdf00u)+0x1000u);personality|=random.Next32()&0xffu;
            int nature=(int)(personality%25),difference=Math.Abs(mon.Nature-nature),sign=mon.Nature>nature?1:-1;
            if(difference>12){difference=25-difference;sign=-sign;}
            personality=unchecked(personality+(uint)(Data.NatureAdjustLut[difference]*256*sign));
            var species=(SpeciesId)mon.Species;var facts=SpeciesCatalog.Get(species);var iv=mon.Ivs;
            // Native TRAINER_PARTY_IVS order is HP/Atk/Def/SpA/SpD/Speed.
            var values=new IndividualValues((byte)iv[0],(byte)iv[1],(byte)iv[2],(byte)iv[5],(byte)iv[3],(byte)iv[4]);
            var pokemon=new PersistentPokemon(species,mon.Level,ExperienceTables.For(facts.GrowthRate,mon.Level),(NatureId)mon.Nature,values,new(),checked((ushort)facts.Abilities[mon.AbilitySlot]));
            var moves=(mon.Moves??SourceProgressionRules067.InitialMoves(species,mon.Level)).Select(move=>new MoveState((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp));
            members.Add(PartyPokemon.Create(personality,pokemon,moves));
        }
        var party=new PartyState(members);party.SelectActive(0);
        return new(party,initial,random.Capture(),"Source local party projection; caller-provided seed. Native CRC/OTID/global creation RNG/shininess and complete AI not certified."){SourceTrainerSymbol=symbol};
    }
}
