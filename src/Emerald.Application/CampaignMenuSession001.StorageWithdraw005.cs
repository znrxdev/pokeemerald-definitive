using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageWithdrawView005(int PartyOffsetY,int HandOffsetY);

public sealed partial class CampaignMenuSession001
{
    private const int WithdrawPanelFrames005=20;
    private const int WithdrawHandFrames005=8;
    private int? _withdrawFrame005;
    private int _withdrawBoxCursor005,_withdrawPartySlot005;

    private StorageWithdrawView005? WithdrawView005()
    {
        if(_withdrawFrame005 is not {} frame)return null;
        int partyOffset=frame<WithdrawPanelFrames005?8*(frame-WithdrawPanelFrames005):
            -8*Math.Max(0,frame-WithdrawPanelFrames005-2*WithdrawHandFrames005);
        int handOffset=Math.Max(0,WithdrawHandFrames005-Math.Abs(frame-WithdrawPanelFrames005-WithdrawHandFrames005));
        return new(partyOffset,handOffset);
    }

    private void BeginWithdraw005()
    {
        // Expansion removes the moving member from its origin while it is
        // held. Here the durable origin remains reserved until placement.
        int reservedPartySlot=_storageHeldFrom005 is {Party:true} source?source.Slot:-1;
        _withdrawPartySlot005=Enumerable.Range(0,PartyState.MaxPartySize)
            .FirstOrDefault(slot=>slot==reservedPartySlot||state.Party.Slots[slot] is null,-1);
        if(_withdrawPartySlot005<0)
        {
            _storageNotice005=SourcePcUi005.StorageMessage005("MSG_PARTY_FULL");
            return;
        }
        if(_storageHeld005 is null)BeginStorageHold005();
        _withdrawBoxCursor005=_storagePosition005;
        _storageParty005=true;
        _withdrawFrame005=0;
        SourceSounds005?.Play(_eventOwner??"storage-withdraw","SE_WIN_OPEN");
    }

    private bool TickStorageWithdraw005()
    {
        if(_page!="Storage"||_withdrawFrame005 is not {} frame)return false;
        _withdrawFrame005=++frame;
        if(frame==WithdrawPanelFrames005)
        {
            _storageArea005="Party";
            _storagePosition005=_withdrawPartySlot005;
        }
        else if(frame==WithdrawPanelFrames005+WithdrawHandFrames005)
        {
            PlaceStorageHeld005();
            if(_storageHeld005 is not null)FinishStorageWithdraw005();
        }
        else if(frame==WithdrawPanelFrames005+2*WithdrawHandFrames005)PlayBoxSelect005();
        else if(frame==2*WithdrawPanelFrames005+2*WithdrawHandFrames005)
        {
            state.Party.CompactForPc005();
            FinishStorageWithdraw005();
        }
        _revision++;
        return true;
    }

    private void FinishStorageWithdraw005()
    {
        _storageParty005=false;
        _storageArea005="Box";
        _storagePosition005=_withdrawBoxCursor005;
        _withdrawFrame005=null;
    }
}
