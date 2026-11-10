using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Directed continuation through original events and the ordinary battle
/// BAG. Observes campaign state; never prepares balls, wild Pokémon or a capture.</summary>
public sealed class PostRivalCaptureReplay006
{
    private readonly PostRivalLabReplay006 _lab = new();
    private bool _right;
    public bool Complete(TraversalSession s) => s.Party.Count >= 2 && !s.WildOwnsInput &&
        s.Signals.Any(signal => signal.Kind == "WildBattleReturned" && signal.Detail == "Captured") &&
        s.SaveBlockedReason is null;

    public StoryReplayDecision Decide(TraversalSession s)
    {
        if (!s.WorldSnapshot.Flags.Contains("FLAG_ADVENTURE_STARTED")) return _lab.Decide(s);
        var e=s.Events!;
        if (s.WildMenu?.Snapshot is { } view)
        {
            if (view.Phase=="CaptureNameQuestion") return new(BattleCommand:CampaignBattleCommand.Cancel);
            if (view.Phase=="Actions") return new(BattleCommand:BattleMenuGrid001.Toward(view.ActionSelection,1));
            if (view.Phase=="Bag")
            {
                var bag=view.Bag005!;
                if(bag.Pocket!=1)return new(BattleCommand:CampaignBattleCommand.Right);
                if(!bag.Items.Any(item=>item.Id==ItemId.PokeBall))throw new InvalidOperationException("No legal gifted Poké Balls remain.");
            }
            return new(BattleCommand:CampaignBattleCommand.Confirm);
        }
        if(e.Choice is not null)return new(SourceAnswer:true);
        if(e.Snapshot.Dialogue is not null && !e.CanConfirmDialogue)return new();
        if(e.Snapshot.Dialogue is not null)return new(Confirm:true);
        if(e.IsActive || e.RequiresNeutralInput || s.WildRequiresNeutralInput || s.Snapshot.Phase!="Idle" || s.WarpSnapshot.InputLocked ||
            s.WarpSnapshot.RequiresNeutralInput || s.Lifecycle?.InputLocked==true)return new();
        var p=s.Snapshot;
        if(p.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")return OpeningAcceptanceReplay001.ToWarp(s,"MAP_LITTLEROOT_TOWN");
        if(p.Map=="MAP_LITTLEROOT_TOWN")return new(p is{X:11,Y:0}?Facing.Up:StoryReplay066.Toward(s,11,0));
        if(p.Map=="MAP_ROUTE101")
        {
            if(p.X==(_right?15:14)&&p.Y==12)_right=!_right;
            return new(StoryReplay066.Toward(s,_right?15:14,12));
        }
        throw new NotSupportedException("Unexpected capture continuation map: "+p.Map);
    }
}
