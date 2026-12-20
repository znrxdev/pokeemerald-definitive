using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay
{
    private bool DrawSourceFieldPause(CampaignMenuView view)
    {
        if(view.Page is not ("Pause" or "PokenavStartTutorial"))return false;
        // menu.c:AddStartMenuWindow and start_menu.c:PrintStartMenuActions.
        // Draw on the live field, with the original frame/font/cursor assets.
        // Remaining PLAYER/POKéDEX consumers are tracked separately; geometry
        // does not certify completeness of the current functional action list.
        if(view.Entries.Count is <1 or >8)throw new NotSupportedException("Unreviewed source start-menu height.");
        int left = view.Entries.Contains(DeveloperText.DevOptions) ? 152 : 176;
        _source.Window(this,new(left,8,232-left,(view.Entries.Count*2+2)*8),WindowFrame,transparentFieldExterior:true);
        for(int i=0;i<view.Entries.Count;i++)SourceText(view.Entries[i],left+8,17+i*16,standard:true);
        SourceCursor(left,17+view.Selection*16,standard:true);
        return true;
    }
}
