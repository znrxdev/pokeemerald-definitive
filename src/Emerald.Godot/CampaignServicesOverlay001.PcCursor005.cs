using Emerald.Application;

public partial class CampaignServicesOverlay001
{
    private StorageView005? _pcCursorPrevious005;
    private StorageView005? _pcCursorTarget005;
    private int _pcCursorElapsed005;
    public bool PcCursorBusy005 => _pcCursorPrevious005 is not null;
    public int PcCursorElapsed005 => _pcCursorElapsed005;
    public PcCursorTrace005? PcCursorTrace005 => _pcCursorPrevious005 is {} from&&_pcCursorTarget005 is {} to
        ?new(from.Area,from.Position,to.Area,to.Position,to.Held is not null,_pcCursorElapsed005,
            SourcePcVisualRules005.CursorSteps(from.Area,from.Position,to.Area,to.Position),PcCursorPosition005!) :null;
    public PcCursorPoint005? PcCursorPosition005 =>
        _pcCursorPrevious005 is {} from&&_pcCursorTarget005 is {} to
            ?SourcePcVisualRules005.CursorFrame(from.Area,from.Position,to.Area,to.Position,to.Held is not null,_pcCursorElapsed005)
            :null;

    private bool BeginPcCursor005(CampaignMenuView001 next)
    {
        if(next is not {Page:"Storage",Storage:{} to}||View is not {Page:"Storage",Storage:{} from}||
            PcScreenBusy005||from.Box!=to.Box||from.BoxScroll is not null||to.BoxScroll is not null||
            from.Withdrawal is not null||to.Withdrawal is not null||from.Group is not null||to.Group is not null||
            from.PartyVisible!=to.PartyVisible||from.Area==to.Area&&from.Position==to.Position)return false;
        _pcCursorPrevious005=from;
        _pcCursorTarget005=to;
        _pcCursorElapsed005=0;
        return true;
    }

    private void TickPcCursor005()
    {
        if(_pcCursorPrevious005 is not {} from||_pcCursorTarget005 is not {} to)return;
        if(++_pcCursorElapsed005<SourcePcVisualRules005.CursorSteps(from.Area,from.Position,to.Area,to.Position))return;
        _pcCursorPrevious005=_pcCursorTarget005=null;
        var identity=PortraitIdentity005(View?.Storage);
        if(identity!=_pcPortraitIdentity005)
        {
            _pcPortraitIdentity005=identity;
            _pcMosaicElapsed005=0;
        }
    }
}

public sealed record PcCursorTrace005(string FromArea,int From,string ToArea,int To,bool Holding,
    int Elapsed,int Steps,PcCursorPoint005 Point);
