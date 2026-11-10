using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

/// <summary>Directed source-gate probe using ordinary movement only.</summary>
public sealed class OldaleGateReplay001
{
    private bool _blockedEventSeen;
    private int _npcAttempts;
    private string? _stableTownState;
    public bool Complete {get;private set;}
    public bool BlockedEventSeen=>_blockedEventSeen;
    public int OccupiedExitAttempts=>_npcAttempts;
    public StoryReplayDecision Decide(TraversalSession s)
    {
        var e=s.Events!;var p=s.Snapshot;
        if(s.WildMenu?.Snapshot is {} wild)
            return new(BattleCommand:wild.Phase=="Actions"&&wild.ActionSelection!=3
                ?BattleMenuGrid001.Toward(wild.ActionSelection,3):CampaignBattleCommand.Confirm);
        if(p.Map=="MAP_ROUTE103")return new(p.Y==21&&p.X==10?Facing.Down:StoryReplay066.Toward(s,10,21));
        if(p.Map!="MAP_OLDALE_TOWN")throw new InvalidOperationException("Unexpected gate-probe map "+p.Map);
        if(s.WorldSnapshot.Flags.Contains("FLAG_ADVENTURE_STARTED"))throw new InvalidOperationException("Pre-adventure gate proof requires the actual pre-Pokedex campaign.");
        string current=JsonSerializer.Serialize(new{s.GameState.RandomState,Party=s.Party.Snapshot(),Inventory=s.GameState.Inventory.Snapshot(),s.GameState.Wallet.Money});
        _stableTownState??=current;
        if(current!=_stableTownState)throw new InvalidOperationException("The source town gate changed RNG, party, inventory or money.");
        if(e.Snapshot.EventId=="OldaleTown_EventScript_BlockedPath"&&e.IsActive)_blockedEventSeen=true;
        if(e.Snapshot.Dialogue is not null && !e.CanConfirmDialogue)return new();
        if(e.Snapshot.Dialogue is not null)return new(Confirm:true);
        if(e.IsActive||e.RequiresNeutralInput||p.Phase!="Idle"||s.WarpSnapshot.InputLocked||s.Lifecycle?.InputLocked==true)return new();
        var npc=s.Actors.Single(a=>a.LocalId=="LOCALID_FOOTPRINTS_MAN");
        if(npc.X!=1||npc.Y!=11)throw new InvalidOperationException("The source Oldale transition callback did not position the west gate actor.");
        if(!_blockedEventSeen)return new(p.X==1&&p.Y==10?Facing.Left:StoryReplay066.Toward(s,1,10));
        if(p.X!=1||p.Y!=10)throw new InvalidOperationException("The source coordinate event did not return the player from the west edge.");
        if(_npcAttempts++<12)return new(Facing.Down);
        if(s.WorldSnapshot.Vars.GetValueOrDefault("VAR_OLDALE_TOWN_STATE")!=0)throw new InvalidOperationException("The pre-adventure town state changed.");
        Complete=true;return new();
    }
}
