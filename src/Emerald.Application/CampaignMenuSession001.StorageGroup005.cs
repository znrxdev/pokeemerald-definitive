using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageGroupIcon005(int Position, SpeciesId Species);
public sealed record StorageGroupView005(bool Selecting, IReadOnlyList<int> Highlighted,
    IReadOnlyList<StorageGroupIcon005> Icons, int OffsetX, int OffsetY, int Lift);

public sealed partial class CampaignMenuSession001
{
    private int? _groupAnchor005;
    private StoredPokemon067[]? _groupMembers005;
    private int _groupMotion005, _groupDx005, _groupDy005;
    private int _groupLeft005,_groupRight005,_groupTop005,_groupBottom005;
    private bool _groupLifting005, _groupPlacing005;
    public bool StorageGroupActive005 => _page=="Storage" && _groupAnchor005.HasValue;
    public bool StorageGroupSelecting005 => StorageGroupActive005 && _groupMembers005 is null;

    private void ClearStorageGroup005()
    {
        _groupAnchor005=null;
        _groupMembers005=null;
        _groupMotion005=_groupDx005=_groupDy005=0;
        _groupLifting005=_groupPlacing005=false;
    }

    private bool TickStorageGroup005()
    {
        if(_page!="Storage"||_groupMotion005==0)return false;
        if(--_groupMotion005==0)
        {
            _groupLifting005=false;
            if(_groupPlacing005)ClearStorageGroup005();
        }
        _revision++;
        return true;
    }

    private StorageGroupView005? StorageGroupView005()
    {
        if(_groupAnchor005 is not {} anchor)return null;
        if(_groupMembers005 is null)
            return new(true,Enumerable.Range(0,SourceStorageRules067.BoxSize)
                .Where(position=>InSelection005(position,anchor,_storagePosition005)).ToArray(),[],0,0,0);
        var icons=_groupMembers005.Select(row=>new StorageGroupIcon005(
            row.Slot.Position+_storagePosition005-anchor,row.Member.Pokemon.Species)).ToArray();
        int lift=_groupLifting005?8-_groupMotion005:_groupPlacing005?_groupMotion005:8;
        return new(false,[],icons,-4*_groupDx005*_groupMotion005,-4*_groupDy005*_groupMotion005,lift);
    }

    private IReadOnlyList<StoredPokemon067> VisibleBoxMembers005(int box) =>
        StorageOwner005.Storage.Snapshot().Members.Where(row=>row.Slot.Box==box&&
            !(_groupMembers005?.Any(group=>group.Member.Personality==row.Member.Personality)??false)).ToArray();

    private static bool InSelection005(int position,int first,int last)
    {
        int columns=SourceStorageRules067.BoxColumns;
        int x=position%columns,y=position/columns;
        return x>=Math.Min(first%columns,last%columns)&&x<=Math.Max(first%columns,last%columns)&&
            y>=Math.Min(first/columns,last/columns)&&y<=Math.Max(first/columns,last/columns);
    }

    private bool HandleStorageGroup005(CampaignMenuCommand001 command)
    {
        if(_groupAnchor005 is not {} anchor)return false;
        if(_groupMotion005!=0)return true;
        int columns=SourceStorageRules067.BoxColumns;
        if(_groupMembers005 is null&&command==CampaignMenuCommand001.ConfirmReleased)
        {
            if(anchor==_storagePosition005)
            {
                ClearStorageGroup005();
                ApplyStorageAction005("MOVE");
            }
            else
            {
                _groupMembers005=VisibleBoxMembers005(StorageOwner005.Storage.CurrentBox)
                    .Where(row=>InSelection005(row.Slot.Position,anchor,_storagePosition005)).ToArray();
                int endX=_storagePosition005%columns,endY=_storagePosition005/columns;
                _groupLeft005=Math.Min(anchor%columns-endX,0);
                _groupRight005=Math.Max(anchor%columns-endX,0);
                _groupTop005=Math.Min(anchor/columns-endY,0);
                _groupBottom005=Math.Max(anchor/columns-endY,0);
                _groupAnchor005=_storagePosition005;
                _groupLifting005=true;
                _groupMotion005=8;
            }
        }
        else if(_groupMembers005 is not null&&command==CampaignMenuCommand001.Confirm)
        {
            int box=StorageOwner005.Storage.CurrentBox;
            var plan=_groupMembers005.Select(row=>(row.Slot,
                new StorageSlot067(box,row.Slot.Position+_storagePosition005-anchor),row.Member)).ToArray();
            if(StorageOwner005.Storage.TryMoveBoxGroup005(plan))
            {
                _groupDx005=_groupDy005=0;
                _groupPlacing005=true;
                _groupMotion005=8;
            }
            else PlayStorageGroupFailure005();
        }
        else if(command==CampaignMenuCommand001.Cancel&&_groupMembers005 is not null)
            PlayStorageGroupFailure005(); // Expansion keeps the moving group in hand on B.
        else if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
        {
            int dx=command==CampaignMenuCommand001.Left?-1:command==CampaignMenuCommand001.Right?1:0;
            int dy=command==CampaignMenuCommand001.Up?-1:command==CampaignMenuCommand001.Down?1:0;
            int x=_storagePosition005%columns+dx,y=_storagePosition005/columns+dy;
            if(_groupMembers005 is null)
            {
                if(x>=0&&x<columns&&y>=0&&y<SourceStorageRules067.BoxRows)
                    _storagePosition005=y*columns+x;
                else PlayStorageGroupFailure005();
            }
            else
            {
                bool fits=x+_groupLeft005>=0&&x+_groupRight005<columns&&
                    y+_groupTop005>=0&&y+_groupBottom005<SourceStorageRules067.BoxRows;
                if(fits)
                {
                    _storagePosition005=y*columns+x;
                    _groupDx005=dx;_groupDy005=dy;_groupMotion005=6;
                }
                else if(dx!=0)
                    BeginBoxScroll005((StorageOwner005.Storage.CurrentBox+SourceStorageRules067.BoxCount+dx)%SourceStorageRules067.BoxCount,dx);
                else PlayStorageGroupFailure005();
            }
        }
        _revision++;
        return true;
    }

    private void PlayStorageGroupFailure005() => SourceSounds005?.Play(_eventOwner??"storage-group","SE_FAILURE");
}
