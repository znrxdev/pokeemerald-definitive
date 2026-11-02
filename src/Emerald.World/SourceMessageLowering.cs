namespace Emerald.World;

public static class SourceMessageLowering
{
    public static void Lower(string arguments,List<EventOperation> operations,List<string> unsupported)
    {
        var parts=arguments.Split(',',StringSplitOptions.TrimEntries);
        string mode=parts.Length>1?parts[1]:"MSGBOX_DEFAULT";
        if(parts.Length is <1 or >2 || string.IsNullOrWhiteSpace(parts[0]) || mode is not("MSGBOX_DEFAULT" or "MSGBOX_NPC" or "MSGBOX_SIGN" or "MSGBOX_AUTOCLOSE" or "MSGBOX_YESNO"))
        {unsupported.Add("msgbox:"+mode);return;}
        // Expansión de std_msgbox.inc; release cierra el cuadro después del acknowledgement.
        if(mode=="MSGBOX_SIGN")operations.Add(new(EventOpCode.SetFlag,"FLAG_SAFE_FOLLOWER_MOVEMENT"));
        if(mode is "MSGBOX_NPC" or "MSGBOX_SIGN")operations.Add(new(EventOpCode.LockAll));
        if(mode=="MSGBOX_NPC")operations.Add(new(EventOpCode.FacePlayer,Target:"SELECTED"));
        operations.Add(new(EventOpCode.Message,parts[0]));
        if(mode=="MSGBOX_YESNO")operations.Add(new(EventOpCode.Choice,"VAR_RESULT"));
        if(mode is "MSGBOX_NPC" or "MSGBOX_SIGN" or "MSGBOX_AUTOCLOSE")
        {
            operations.Add(new(EventOpCode.CloseMessage));
            operations.Add(new(EventOpCode.ReleaseAll));
        }
        if(mode=="MSGBOX_SIGN")operations.Add(new(EventOpCode.ClearFlag,"FLAG_SAFE_FOLLOWER_MOVEMENT"));
    }
}
