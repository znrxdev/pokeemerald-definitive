using System.Text;
using System.Security.Cryptography;
using Emerald.Core;
namespace Emerald.Battle;

public sealed record SemanticTrainerTraceV1(string Contract,string TrainerSymbol,uint ProfileCrc32,uint PlayerOtid,uint LocalSeed,
    string ProfileSha256,Sfc32State WorldBefore,Sfc32State WorldAfter,IReadOnlyList<uint> EnemyOtidDraws);

/// <summary>Edition C# compatibility decision. Stable semantic bytes exclude C
/// pointers/padding/ASLR. This deliberately does NOT reproduce an arbitrary C
/// process struct CRC. Legacy directed profiles are left on their old contract.</summary>
public static class TrainerSeedContractV1
{
    public const string Contract="eed-trainer-semantic-v1";
    public static byte[] SerializeProfile(string symbol)
    {
        var profile=SourceTrainerParties099.SemanticProfile(symbol);
        using var bytes=new MemoryStream();using var w=new BinaryWriter(bytes,Encoding.UTF8,true);
        // All integers little-endian. Text is ushort byte-length + UTF8, not
        // BinaryWriter's variable-length string convention. Hashes are raw32.
        static void Text(BinaryWriter writer,string value){var b=Encoding.UTF8.GetBytes(value);writer.Write(checked((ushort)b.Length));writer.Write(b);}
        w.Write(Encoding.ASCII.GetBytes("EED.TrainerSeed\0"));w.Write((ushort)1);w.Write((byte)1); // normal difficulty
        w.Write(profile.TrainerId);Text(w,profile.Symbol);w.Write(checked((byte)profile.Members.Length));
        foreach(var m in profile.Members)
        {w.Write(m.Species);w.Write(m.Level);w.Write(m.Nature);w.Write(m.AbilitySlot);foreach(int iv in m.Ivs)w.Write(checked((byte)iv));}
        var hashes=SourceTrainerParties099.SemanticSourceHashes.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray();w.Write(checked((byte)hashes.Length));
        foreach(var h in hashes){Text(w,h.Key);w.Write(Convert.FromHexString(h.Value));}
        // An authored loadout is part of its deterministic identity. The native-profile bytes stay identical.
        if (profile.Members.Any(member => member.Moves is not null))
        {
            Text(w, "EED.ProjectMoves");
            foreach (var member in profile.Members)
            {
                w.Write((byte)(member.Moves?.Length ?? 0));
                if (member.Moves is not { } moves) continue;
                foreach (var move in moves) w.Write((ushort)move);
            }
        }
        w.Flush();return bytes.ToArray();
    }
    // Reused bitwise CRC32B transcription from the verified identity candidate;
    // only the explicitly versioned semantic input contract differs.
    public static uint Crc32B(ReadOnlySpan<byte> bytes)
    {
        uint crc=uint.MaxValue;
        foreach(byte value in bytes){crc^=value;for(int bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1)==0?0u:0xedb88320u);}
        return ~crc;
    }
    public static (TrainerPartyProjection Party,SemanticTrainerTraceV1 Trace) Generate(string symbol,uint playerOtid,ref Sfc32Random world)
    {
        if(world.Capture().Stream!=1)throw new ArgumentException("Semantic-v1 creation requires Application STREAM1.");
        byte[] profile=SerializeProfile(symbol);uint crc=Crc32B(profile),seed=crc^playerOtid;
        var local=new Sfc32Random(seed);var party=SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,local.Capture());
        var candidate=world;var before=world.Capture();var otids=new List<uint>();
        foreach(var mon in party.Party.Slots.Where(m=>m is not null))otids.Add(candidate.Next32());
        var trace=new SemanticTrainerTraceV1(Contract,symbol,crc,playerOtid,seed,Convert.ToHexString(SHA256.HashData(profile)),before,candidate.Capture(),otids.AsReadOnly());
        world=candidate;
        return (party with{Scope="Edition C# semantic-v1 seed + source party projection; native binary ABI not certified"},trace);
    }
}
