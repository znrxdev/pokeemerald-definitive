using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageReleaseView(string Phase,bool Yes,int ScaleQ8,bool Visible,
    bool Party,int Box,int Position,PartyPokemon Member,bool FromHand);

public sealed partial class CampaignMenuSession
{
    private string? _storageReleasePhase;
    private bool _storageReleaseYes;
    private bool _storageReleaseFromHand;
    private int _storageReleaseFrame;
    private StorageLocation? _storageReleaseTarget;
    private PartyPokemon? _storageReleaseMember;
    private PcReleaseReview? _storageReleaseReview;
    private string ReleaseMap=>currentMap?.Invoke()??throw new InvalidOperationException("Release needs the actual World map; no location will be invented.");
    private StorageReleaseView? ReleaseView()=>_storageReleasePhase is not {} phase?null:
        new(phase,_storageReleaseYes,phase=="Shrink"?SourceStorageReleaseRules.ShrinkScale(_storageReleaseFrame):
            phase=="Return"?SourceStorageReleaseRules.ReturnScale(_storageReleaseFrame):256,
            phase is "Confirm" or "Shrink" or "Return" or "CameBack" or "Worried",
            _storageReleaseTarget!.Party,_storageReleaseTarget.Box,_storageReleaseTarget.Slot,_storageReleaseMember!,_storageReleaseFromHand);
    private void StartRelease()
    {
        var target=_storageHeldFrom??StoragePoint;var member=_storageHeld??AtStoragePoint(target)!;
        var review=_items.ReviewRelease(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),member,ReleaseMap);
        if(review.Outcome=="Blocked")
        {SourceSounds?.Play(_eventOwner??"storage-release","SE_FAILURE");_storageNotice=review.Message;return;}
        _storageReleaseTarget=target;_storageReleaseMember=member;_storageReleaseReview=review;
        _storageReleaseFromHand=_storageHeld is not null;
        _storageReleasePhase="Confirm";_storageReleaseYes=false;
        _storageNotice=SourcePcUi.FormatStorageMessage("MSG_RELEASE_POKE");
        SourceSounds?.Play(_eventOwner??"storage-release","SE_SELECT");
    }
    private void EndRelease()
    {
        if(_storageReleasePhase=="Bye"&&_storageReleaseTarget?.Party==true&&_storageParty)
            state.Party.CompactForPc();
        _storageReleasePhase=null;_storageReleaseTarget=null;_storageReleaseMember=null;
        _storageReleaseReview=null;_storageNotice=null;_storageReleaseFrame=0;
    }
    private bool HandleStorageRelease(CampaignMenuCommand command)
    {
        if(_storageReleasePhase is not {} phase)return false;
        if(phase=="Confirm")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
            {_storageReleaseYes=command==CampaignMenuCommand.Up;SourceSounds?.Play(_eventOwner??"storage-release","SE_SELECT");}
            else if(command==CampaignMenuCommand.Cancel||command==CampaignMenuCommand.Confirm&&!_storageReleaseYes)EndRelease();
            else if(command==CampaignMenuCommand.Confirm)
            {_storageNotice=null;_storageReleasePhase="Shrink";_storageReleaseFrame=0;}
        }
        else if(phase is not("Shrink" or "Return")&&command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or
            CampaignMenuCommand.Left or CampaignMenuCommand.Right or CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
        {
            string name=_storageReleaseMember!.Nickname??SpeciesCatalog.Get(_storageReleaseMember.Pokemon.Species).Name;
            switch(phase)
            {
                case "Released":_storageReleasePhase="Bye";_storageNotice=SourcePcUi.FormatStorageMessage("MSG_BYE_BYE",name);break;
                case "ComeReleased":_storageReleasePhase="Surprise";_storageNotice=SourcePcUi.FormatStorageMessage("MSG_SURPRISE");break;
                case "Surprise":_storageReleasePhase="Return";_storageReleaseFrame=0;_storageNotice=null;break;
                case "CameBack":_storageReleasePhase="Worried";_storageNotice=SourcePcUi.FormatStorageMessage("MSG_WORRIED");break;
                default:EndRelease();break;
            }
        }
        _revision++;return true;
    }
    private bool TickStorageRelease()
    {
        if(_page!="Storage"||_storageReleasePhase is not("Shrink" or "Return"))return false;
        int duration=_storageReleasePhase=="Shrink"?SourceStorageReleaseRules.ShrinkFrames:SourceStorageReleaseRules.ReturnFrames;
        if(++_storageReleaseFrame<=duration){_revision++;return true;}
        string name=_storageReleaseMember!.Nickname??SpeciesCatalog.Get(_storageReleaseMember.Pokemon.Species).Name;
        if(_storageReleasePhase=="Return")
        {_storageReleasePhase="CameBack";_storageNotice=SourcePcUi.FormatStorageMessage("MSG_CAME_BACK",name);}
        else if(_storageReleaseReview!.Outcome=="CameBack")
        {_storageReleasePhase="ComeReleased";_storageNotice=SourcePcUi.FormatStorageMessage("MSG_WAS_RELEASED",name);}
        else
        {
            var target=_storageReleaseTarget!;
            var result=_items.ReleasePokemon(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),
                _storageReleaseMember!,ReleaseMap,_storageReleaseFromHand);
            if(result.Accepted)
            {
                if(_storageReleaseFromHand){_storageHeld=null;_storageHeldFrom=null;}
                _storageReleasePhase="Released";_storageNotice=result.Reason;
            }
            else{EndRelease();_storageNotice=result.Reason;}
        }
        _revision++;return true;
    }
}
