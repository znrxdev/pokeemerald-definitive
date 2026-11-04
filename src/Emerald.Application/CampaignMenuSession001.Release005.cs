using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageReleaseView005(string Phase,bool Yes,int ScaleQ8,bool Visible,
    bool Party,int Box,int Position,PartyPokemon Member,bool FromHand);

public sealed partial class CampaignMenuSession001
{
    private string? _storageReleasePhase005;
    private bool _storageReleaseYes005;
    private bool _storageReleaseFromHand005;
    private int _storageReleaseFrame005;
    private StoragePoint005? _storageReleaseTarget005;
    private PartyPokemon? _storageReleaseMember005;
    private PcReleaseReview005? _storageReleaseReview005;
    private string ReleaseMap005=>currentMap?.Invoke()??throw new InvalidOperationException("Release needs the actual World map; no location will be invented.");
    private StorageReleaseView005? ReleaseView005()=>_storageReleasePhase005 is not {} phase?null:
        new(phase,_storageReleaseYes005,phase=="Shrink"?SourceStorageReleaseRules005.ShrinkScale(_storageReleaseFrame005):
            phase=="Return"?SourceStorageReleaseRules005.ReturnScale(_storageReleaseFrame005):256,
            phase is "Confirm" or "Shrink" or "Return" or "CameBack" or "Worried",
            _storageReleaseTarget005!.Party,_storageReleaseTarget005.Box,_storageReleaseTarget005.Slot,_storageReleaseMember005!,_storageReleaseFromHand005);
    private void StartRelease005()
    {
        var target=_storageHeldFrom005??StoragePoint;var member=_storageHeld005??AtStoragePoint005(target)!;
        var review=_items.ReviewRelease005(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),member,ReleaseMap005);
        if(review.Outcome=="Blocked")
        {SourceSounds005?.Play(_eventOwner??"storage-release","SE_FAILURE");_storageNotice005=review.Message;return;}
        _storageReleaseTarget005=target;_storageReleaseMember005=member;_storageReleaseReview005=review;
        _storageReleaseFromHand005=_storageHeld005 is not null;
        _storageReleasePhase005="Confirm";_storageReleaseYes005=false;
        _storageNotice005=SourcePcUi005.StorageMessage005("MSG_RELEASE_POKE");
        SourceSounds005?.Play(_eventOwner??"storage-release","SE_SELECT");
    }
    private void EndRelease005()
    {
        if(_storageReleasePhase005=="Bye"&&_storageReleaseTarget005?.Party==true&&_storageParty005)
            state.Party.CompactForPc005();
        _storageReleasePhase005=null;_storageReleaseTarget005=null;_storageReleaseMember005=null;
        _storageReleaseReview005=null;_storageNotice005=null;_storageReleaseFrame005=0;
    }
    private bool HandleStorageRelease005(CampaignMenuCommand001 command)
    {
        if(_storageReleasePhase005 is not {} phase)return false;
        if(phase=="Confirm")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
            {_storageReleaseYes005=command==CampaignMenuCommand001.Up;SourceSounds005?.Play(_eventOwner??"storage-release","SE_SELECT");}
            else if(command==CampaignMenuCommand001.Cancel||command==CampaignMenuCommand001.Confirm&&!_storageReleaseYes005)EndRelease005();
            else if(command==CampaignMenuCommand001.Confirm)
            {_storageNotice005=null;_storageReleasePhase005="Shrink";_storageReleaseFrame005=0;}
        }
        else if(phase is not("Shrink" or "Return")&&command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or
            CampaignMenuCommand001.Left or CampaignMenuCommand001.Right or CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
        {
            string name=_storageReleaseMember005!.Nickname??SpeciesCatalog.Get(_storageReleaseMember005.Pokemon.Species).Name;
            switch(phase)
            {
                case "Released":_storageReleasePhase005="Bye";_storageNotice005=SourcePcUi005.StorageMessage005("MSG_BYE_BYE",name);break;
                case "ComeReleased":_storageReleasePhase005="Surprise";_storageNotice005=SourcePcUi005.StorageMessage005("MSG_SURPRISE");break;
                case "Surprise":_storageReleasePhase005="Return";_storageReleaseFrame005=0;_storageNotice005=null;break;
                case "CameBack":_storageReleasePhase005="Worried";_storageNotice005=SourcePcUi005.StorageMessage005("MSG_WORRIED");break;
                default:EndRelease005();break;
            }
        }
        _revision++;return true;
    }
    private bool TickStorageRelease005()
    {
        if(_page!="Storage"||_storageReleasePhase005 is not("Shrink" or "Return"))return false;
        int duration=_storageReleasePhase005=="Shrink"?SourceStorageReleaseRules005.ShrinkFrames:SourceStorageReleaseRules005.ReturnFrames;
        if(++_storageReleaseFrame005<=duration){_revision++;return true;}
        string name=_storageReleaseMember005!.Nickname??SpeciesCatalog.Get(_storageReleaseMember005.Pokemon.Species).Name;
        if(_storageReleasePhase005=="Return")
        {_storageReleasePhase005="CameBack";_storageNotice005=SourcePcUi005.StorageMessage005("MSG_CAME_BACK",name);}
        else if(_storageReleaseReview005!.Outcome=="CameBack")
        {_storageReleasePhase005="ComeReleased";_storageNotice005=SourcePcUi005.StorageMessage005("MSG_WAS_RELEASED",name);}
        else
        {
            var target=_storageReleaseTarget005!;
            var result=_items.ReleasePokemon005(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),
                _storageReleaseMember005!,ReleaseMap005,_storageReleaseFromHand005);
            if(result.Accepted)
            {
                if(_storageReleaseFromHand005){_storageHeld005=null;_storageHeldFrom005=null;}
                _storageReleasePhase005="Released";_storageNotice005=result.Reason;
            }
            else{EndRelease005();_storageNotice005=result.Reason;}
        }
        _revision++;return true;
    }
}
