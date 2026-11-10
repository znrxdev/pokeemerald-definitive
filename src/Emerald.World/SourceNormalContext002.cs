using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Emerald.World;

internal static class SourceNormalContext002
{
    private static void Verify(string root,string file,string expected)
    {
        if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,file))))!=expected)
            throw new NotSupportedException("The reviewed normal script context changed: "+file);
    }
    public static void VerifyBirch(string root)=>Verify(root,"src/time_events.c","808125DC34F33931E6404D4C9990941479C40DE900C7D77241F8367732B8487D");
    public static EventOperation RematchNoOp(string root,string argument)
    {
        foreach(var (file,hash) in new[]{
            ("asm/macros/event.inc","B4BB97D2841E705DF12A186B20EA15BBA8EEFBA373F2A8AC35B1F995D75D608C"),
            ("src/script.c","083DDBCFE2566B0AA844DC04E0817A4BEC82CB2821AF26420EA945B26248FA9F"),
            ("src/vs_seeker.c","481E3B9BFA62B7CAE606DBC169D4905E8C716A8AB7F0E997DC3AE18A20A9F645"),
            ("src/field_control_avatar.c","57B0D66868C3C574F798956871914A819A7CCAFD4C9F1ACEE6900F5477D0251A"),
            ("include/constants/opponents.h","89BF014C301C92A564CF810F8404BF6BF5E53C854D530395630E4D1E4D873E8D")})Verify(root,file,hash);
        if(!Regex.IsMatch(argument,@"^TRAINER_[A-Z0-9_]+$"))throw new NotSupportedException("Invalid source rematch operand.");
        var matches=Regex.Matches(File.ReadAllText(Path.Combine(root,"include/constants/opponents.h")),
            @"(?m)^#define\s+"+Regex.Escape(argument)+@"\s+(\d+)\s*$");
        if(matches.Count!=1||!ushort.TryParse(matches[0].Groups[1].Value,out ushort id))throw new NotSupportedException("Unresolved source rematch trainer.");
        // Normal ScriptContext initializes breakOnTrainerBattle=FALSE. The
        // source macro consumes this ID and does nothing. Trainer inspection
        // is a separate capability, not an alias for this execution context.
        return new(EventOpCode.SourceNoOp,"NormalContextRematchScanInactive002",id,Argument2:argument);
    }
}
