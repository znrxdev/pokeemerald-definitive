using System.Text.Json;
namespace Emerald.World;
public static class SourceSceneRules066
{
    private sealed record Rules(int Schema,int ExclamationTicks,int ExclamationInitialVelocity,int TelevisionBehavior,int TelevisionOffMetatile,Dictionary<string,string> Hashes,Dictionary<string,string> Strings,Dictionary<string,int> Directions);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        using var stream=typeof(SourceSceneRules066).Assembly.GetManifestResourceStream("Emerald.World.Data.scene-rules-066.json")??throw new InvalidDataException("Scene source rules missing.");
        var rules=JsonSerializer.Deserialize<Rules>(stream)??throw new InvalidDataException("Empty scene rules.");
        if(rules.Schema!=1||rules.ExclamationTicks!=60||rules.ExclamationInitialVelocity!=-5||rules.Hashes.Count!=8||rules.Hashes.Values.Any(h=>h.Length!=64)||rules.Strings.Count!=6||rules.Directions.Count!=5)throw new InvalidDataException("Unreviewed scene rules.");
        return rules;
    }
    public static int ExclamationTicks=>Data.ExclamationTicks;
    public static int InitialVelocity=>Data.ExclamationInitialVelocity;
    public static int TelevisionBehavior=>Data.TelevisionBehavior;
    public static int TelevisionOffMetatile=>Data.TelevisionOffMetatile;
    public static string Text(string key)=>Data.Strings.GetValueOrDefault(key)??throw new NotSupportedException("Missing source special string: "+key);
    public static int FacingValue(Facing facing)=>Data.Directions[facing switch{Facing.Down=>"DIR_SOUTH",Facing.Up=>"DIR_NORTH",Facing.Left=>"DIR_WEST",Facing.Right=>"DIR_EAST",_=>throw new ArgumentOutOfRangeException(nameof(facing))}];
    public static int ResolveDirection(string root,string token)
    {
        string path=Path.Combine(root,"include/constants/global.h");
        if(!File.Exists(path)||!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).Equals(Data.Hashes["include/constants/global.h"],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Direction enum source differs from reviewed profile.");
        return Data.Directions.TryGetValue(token,out int value)?value:throw new NotSupportedException("Unknown source direction: "+token);
    }
}
