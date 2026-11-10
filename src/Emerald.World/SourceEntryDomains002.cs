using System.Text.RegularExpressions;

namespace Emerald.World;

/// <summary>Explicit schema4 entry-domain contract. It is not a save format.
/// Legacy immutable constraints and their serialization are unchanged.</summary>
internal static class SourceEntryDomains002
{
    public const string Backend="control-flow-entry-domains-v1";
    public static void Validate(IReadOnlyDictionary<string,int[]> domains)
    {
        if(domains.Count==0||domains.Any(p=>!Regex.IsMatch(p.Key,@"^(VAR|FLAG)_[A-Za-z0-9_]+$")||
            p.Key is "VAR_FACING" or "VAR_LAST_TALKED" || p.Value is null||p.Value.Length is <1 or >64||
            p.Value.Distinct().Count()!=p.Value.Length||p.Value.Any(v=>v is <0 or >65535||p.Key.StartsWith("FLAG_",StringComparison.Ordinal)&&v>1)))
            throw new InvalidDataException("Invalid entry domains; actor-bound scratch values require their own context contract.");
    }
}
