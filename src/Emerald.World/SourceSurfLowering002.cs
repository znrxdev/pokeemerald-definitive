using System.Text.RegularExpressions;

namespace Emerald.World;

internal static class SourceSurfLowering002
{
    internal const string PathInSource="data/scripts/surf.inc";
    internal static bool TryPartySize(string root,string token,out int value)
    {
        value=0;
        if(token!="PARTY_SIZE")return false;
        string constants=File.ReadAllText(Path.Combine(root,"include/constants/global.h"));
        if(!Regex.IsMatch(constants,@"(?m)^#define\s+PARTY_SIZE\s+6\b"))
            throw new NotSupportedException("The source party size requires review.");
        value=6;return true;
    }
    internal static bool AllowsOperation(EventOperation op)=>op.Code switch
    {
        EventOpCode.SpecialVar=>op.Argument=="CheckSurfParty002",
        EventOpCode.Special=>op.Argument is "BufferSurfMember002" or "BindSurfMember002" or "UseSurf002",
        _=>false
    };
}
