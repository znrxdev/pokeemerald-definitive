namespace Emerald.World;
public static class SourceSceneRules
{
    private sealed record Rules(int Schema,int ExclamationTicks,int ExclamationInitialVelocity,int TelevisionBehavior,int TelevisionOffMetatile,Dictionary<string,string> Hashes,Dictionary<string,string> Strings,Dictionary<string,int> Directions);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        var rules = WorldData.Read<Rules>("scene-rules.json");
        if(rules.Schema!=1||rules.ExclamationTicks!=60||rules.ExclamationInitialVelocity!=-5||rules.Hashes.Count!=8||rules.Hashes.Values.Any(h=>h.Length!=64)||rules.Strings.Count!=6||rules.Directions.Count!=5)throw new InvalidDataException("Unreviewed scene rules.");
        return rules;
    }
    public static int ExclamationTicks=>Data.ExclamationTicks;
    public static int InitialVelocity=>Data.ExclamationInitialVelocity;
    public static int TelevisionBehavior=>Data.TelevisionBehavior;
    public static int TelevisionOffMetatile=>Data.TelevisionOffMetatile;
    public static string Text(string key)=>Data.Strings.GetValueOrDefault(key)??throw new NotSupportedException("Missing source special string: "+key);
    public static int FacingValue(Facing facing)=>Data.Directions[facing switch{Facing.Down=>"DIR_SOUTH",Facing.Up=>"DIR_NORTH",Facing.Left=>"DIR_WEST",Facing.Right=>"DIR_EAST",_=>throw new ArgumentOutOfRangeException(nameof(facing))}];

    internal static string DirectionHeaderHash => Data.Hashes["include/constants/global.h"];

    internal static int ResolveDirection(string token) =>
        Data.Directions.TryGetValue(token, out int value) ? value :
            throw new NotSupportedException("Unknown source direction: " + token);
}
