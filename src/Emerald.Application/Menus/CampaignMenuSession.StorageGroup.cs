using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageGroupIcon(int Position, SpeciesId Species);
public sealed record StorageGroupView(bool Selecting, IReadOnlyList<int> Highlighted,
    IReadOnlyList<StorageGroupIcon> Icons, int OffsetX, int OffsetY, int Lift);

public sealed partial class CampaignMenuSession
{
    private int? _groupAnchor;
    private StoredPokemon[]? _groupMembers;
    private int _groupMotion, _groupDx, _groupDy;
    private int _groupLeft,_groupRight,_groupTop,_groupBottom;
    private bool _groupLifting, _groupPlacing;
    public bool StorageGroupActive => _page=="Storage" && _groupAnchor.HasValue;
    public bool StorageGroupSelecting => StorageGroupActive && _groupMembers is null;

    private void ClearStorageGroup()
    {
        _groupAnchor=null;
        _groupMembers=null;
        _groupMotion=_groupDx=_groupDy=0;
        _groupLifting=_groupPlacing=false;
    }

    private bool TickStorageGroup()
    {
        if(_page!="Storage"||_groupMotion==0)return false;
        if(--_groupMotion==0)
        {
            _groupLifting=false;
            if(_groupPlacing)ClearStorageGroup();
        }
        _revision++;
        return true;
    }

    private StorageGroupView? StorageGroupView()
    {
        if(_groupAnchor is not {} anchor)return null;
        if(_groupMembers is null)
            return new(true,Enumerable.Range(0,PokemonStorageRules.BoxSize)
                .Where(position=>InSelection(position,anchor,_storagePosition)).ToArray(),[],0,0,0);
        var icons=_groupMembers.Select(row=>new StorageGroupIcon(
            row.Slot.Position+_storagePosition-anchor,row.Member.Pokemon.Species)).ToArray();
        int lift=_groupLifting?8-_groupMotion:_groupPlacing?_groupMotion:8;
        return new(false,[],icons,-4*_groupDx*_groupMotion,-4*_groupDy*_groupMotion,lift);
    }

    private IReadOnlyList<StoredPokemon> VisibleBoxMembers(int box) =>
        StorageOwner.Storage.Snapshot().Members.Where(row=>row.Slot.Box==box&&
            !(_groupMembers?.Any(group=>group.Member.Personality==row.Member.Personality)??false)).ToArray();

    private static bool InSelection(int position,int first,int last)
    {
        int columns=PokemonStorageRules.BoxColumns;
        int x=position%columns,y=position/columns;
        return x>=Math.Min(first%columns,last%columns)&&x<=Math.Max(first%columns,last%columns)&&
            y>=Math.Min(first/columns,last/columns)&&y<=Math.Max(first/columns,last/columns);
    }

    private bool HandleStorageGroup(CampaignMenuCommand command)
    {
        if(_groupAnchor is not {} anchor)return false;
        if(_groupMotion!=0)return true;
        int columns=PokemonStorageRules.BoxColumns;
        if(_groupMembers is null&&command==CampaignMenuCommand.ConfirmReleased)
        {
            if(anchor==_storagePosition)
            {
                ClearStorageGroup();
                ApplyStorageAction("MOVE");
            }
            else
            {
                _groupMembers=VisibleBoxMembers(StorageOwner.Storage.CurrentBox)
                    .Where(row=>InSelection(row.Slot.Position,anchor,_storagePosition)).ToArray();
                int endX=_storagePosition%columns,endY=_storagePosition/columns;
                _groupLeft=Math.Min(anchor%columns-endX,0);
                _groupRight=Math.Max(anchor%columns-endX,0);
                _groupTop=Math.Min(anchor/columns-endY,0);
                _groupBottom=Math.Max(anchor/columns-endY,0);
                _groupAnchor=_storagePosition;
                _groupLifting=true;
                _groupMotion=8;
            }
        }
        else if(_groupMembers is not null&&command==CampaignMenuCommand.Confirm)
        {
            int box=StorageOwner.Storage.CurrentBox;
            var plan=_groupMembers.Select(row=>(row.Slot,
                new StorageSlot(box,row.Slot.Position+_storagePosition-anchor),row.Member)).ToArray();
            if(StorageOwner.Storage.TryMoveBoxGroup(plan))
            {
                _groupDx=_groupDy=0;
                _groupPlacing=true;
                _groupMotion=8;
            }
            else PlayStorageGroupFailure();
        }
        else if(command==CampaignMenuCommand.Cancel&&_groupMembers is not null)
            PlayStorageGroupFailure(); // Expansion keeps the moving group in hand on B.
        else if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {
            int dx=command==CampaignMenuCommand.Left?-1:command==CampaignMenuCommand.Right?1:0;
            int dy=command==CampaignMenuCommand.Up?-1:command==CampaignMenuCommand.Down?1:0;
            int x=_storagePosition%columns+dx,y=_storagePosition/columns+dy;
            if(_groupMembers is null)
            {
                if(x>=0&&x<columns&&y>=0&&y<PokemonStorageRules.BoxRows)
                    _storagePosition=y*columns+x;
                else PlayStorageGroupFailure();
            }
            else
            {
                bool fits=x+_groupLeft>=0&&x+_groupRight<columns&&
                    y+_groupTop>=0&&y+_groupBottom<PokemonStorageRules.BoxRows;
                if(fits)
                {
                    _storagePosition=y*columns+x;
                    _groupDx=dx;_groupDy=dy;_groupMotion=6;
                }
                else if(dx!=0)
                    BeginBoxScroll((StorageOwner.Storage.CurrentBox+PokemonStorageRules.BoxCount+dx)%PokemonStorageRules.BoxCount,dx);
                else PlayStorageGroupFailure();
            }
        }
        _revision++;
        return true;
    }

    private void PlayStorageGroupFailure() => SourceSounds?.Play(_eventOwner??"storage-group","SE_FAILURE");
}
