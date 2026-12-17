using Emerald.Application;

public partial class CampaignServicesOverlay
{
    private StorageView? _pcCursorPrevious;
    private StorageView? _pcCursorTarget;
    private int _pcCursorElapsed;
    public bool PcCursorBusy => _pcCursorPrevious is not null;
    public int PcCursorElapsed => _pcCursorElapsed;
    public PcCursorTrace? PcCursorTrace => _pcCursorPrevious is {} from&&_pcCursorTarget is {} to
        ?new(from.Area,from.Position,to.Area,to.Position,to.Held is not null,_pcCursorElapsed,
            SourcePcVisualRules.CursorSteps(from.Area,from.Position,to.Area,to.Position),PcCursorPosition!) :null;
    public PcCursorPoint? PcCursorPosition =>
        _pcCursorPrevious is {} from&&_pcCursorTarget is {} to
            ?SourcePcVisualRules.CursorFrame(from.Area,from.Position,to.Area,to.Position,to.Held is not null,_pcCursorElapsed)
            :null;

    private bool BeginPcCursor(CampaignMenuView next)
    {
        if(next is not {Page:"Storage",Storage:{} to}||View is not {Page:"Storage",Storage:{} from}||
            PcScreenBusy||from.Box!=to.Box||from.BoxScroll is not null||to.BoxScroll is not null||
            from.Withdrawal is not null||to.Withdrawal is not null||from.Group is not null||to.Group is not null||
            from.PartyVisible!=to.PartyVisible||from.Area==to.Area&&from.Position==to.Position)return false;
        _pcCursorPrevious=from;
        _pcCursorTarget=to;
        _pcCursorElapsed=0;
        return true;
    }

    private void TickPcCursor()
    {
        if(_pcCursorPrevious is not {} from||_pcCursorTarget is not {} to)return;
        if(++_pcCursorElapsed<SourcePcVisualRules.CursorSteps(from.Area,from.Position,to.Area,to.Position))return;
        _pcCursorPrevious=_pcCursorTarget=null;
        var identity=PortraitIdentity(View?.Storage);
        if(identity!=_pcPortraitIdentity)
        {
            _pcPortraitIdentity=identity;
            _pcMosaicElapsed=0;
        }
    }
}

public sealed record PcCursorTrace(string FromArea,int From,string ToArea,int To,bool Holding,
    int Elapsed,int Steps,PcCursorPoint Point);
