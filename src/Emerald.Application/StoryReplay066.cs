using Emerald.World;
namespace Emerald.Application;
public sealed record StoryReplayDecision(Facing? Direction=null,bool Confirm=false,bool Interact=false,string Stage="Waiting",CampaignBattleCommand? BattleCommand=null,bool? SourceAnswer=null,bool CancelNickname=false);
/// <summary>TEST ONLY: reads real state and proposes ordinary controls. Never writes flags, position, party or results.</summary>
public sealed class StoryReplay066(PlayerAvatar avatar,bool rescue=false,bool battle=false,int starter=2,bool nickname=false)
{
    private int _clockTicks;
    public bool Complete(TraversalSession s)=>(battle?s.Snapshot.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB"&&s.WorldSnapshot.Vars.GetValueOrDefault("VAR_ROUTE101_STATE")==3&&s.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE")==3:rescue?s.WorldSnapshot.Vars.GetValueOrDefault("VAR_ROUTE101_STATE")==2:s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_RIVAL_STATE")==3)&&s.Events?.IsActive==false;
    public StoryReplayDecision Decide(TraversalSession s)
    {
        var e=s.Events??throw new InvalidOperationException("Source events required.");var state=s.Snapshot;
        if(e.Choice is {} choice)return new(Confirm:true,Stage:"Original source yes/no",SourceAnswer:choice.Prompt.Contains("nickname",StringComparison.OrdinalIgnoreCase)?nickname:true);
        if(e.Nickname is not null)return new(Stage:"Original nickname cancel",CancelNickname:true);
        if(battle&&e.StarterBattle?.Snapshot is {} encounter)
        {
            var command=CampaignBattleCommand.Confirm;
            if(encounter.Phase=="SelectingStarter"&&encounter.StarterSelection!=starter)command=encounter.StarterSelection<starter?CampaignBattleCommand.Right:CampaignBattleCommand.Left;
            // The legal source-level starter begins with its first ordinary
            // damaging move. Slot 2 belonged to an older diagnostic party.
            if(encounter.Phase=="Moves"&&encounter.MoveSelection!=0)command=CampaignBattleCommand.Up;
            return new(Stage:"Actual battle controls",BattleCommand:command);
        }
        if(e.Clock.Snapshot is not null){_clockTicks++;return new(_clockTicks<=12?Facing.Right:null,_clockTicks>20,Stage:"Clock controls");}
        if(e.Snapshot.Dialogue is not null && !e.CanConfirmDialogue)return new();
        if(e.Snapshot.Dialogue is not null)return new(Confirm:true,Stage:"Source dialogue");
        if(e.IsActive||e.RequiresNeutralInput||s.WarpSnapshot.InputLocked||s.WarpSnapshot.RequiresNeutralInput||s.Lifecycle?.InputLocked==true||state.Phase!="Idle")return new();
        if(battle&&state.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")return new(Stage:"Await original lab callback");
        if(state.Map=="MAP_INSIDE_OF_TRUCK")return new(Facing.Right,Stage:"Leave source truck");
        bool male=avatar==PlayerAvatar.Brendan;int intro=s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_INTRO_STATE");
        string own="MAP_LITTLEROOT_TOWN_"+(male?"BRENDANS":"MAYS")+"_HOUSE_";
        string rival="MAP_LITTLEROOT_TOWN_"+(male?"MAYS":"BRENDANS")+"_HOUSE_";
        if(state.Map==own+"2F"&&intro<6)return InteractAt(s,male?5:3,2,Facing.Up,"Set own clock");
        if(state.Map==own+"2F")return new(Toward(s,male?7:1,1),Stage:"Return downstairs");
        if(state.Map==own+"1F"&&intro<6)return new(TowardWarp(s,own+"2F"),Stage:"Climb own stairs");
        if(state.Map==own+"1F")return new(Toward(s,male?8:2,8),Stage:"Leave own house after TV");
        bool met=s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_RIVAL_STATE")==3;
        if(rescue&&met&&state.Map=="MAP_LITTLEROOT_TOWN")return new(state.Y==0&&state.X==11?Facing.Up:Toward(s,11,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_TOWN_STATE")==1?1:0),Stage:"Original twin trigger and Route101 exit");
        if(rescue&&met&&state.Map==rival+"2F")return new(TowardWarp(s,rival+"1F"),Stage:"Leave rival bedroom");
        if(rescue&&met&&state.Map==rival+"1F")return new(Toward(s,male?2:8,8),Stage:"Leave rival house");
        if(battle&&state.Map=="MAP_ROUTE101"&&s.WorldSnapshot.Vars.GetValueOrDefault("VAR_ROUTE101_STATE")==2)return InteractAt(s,7,15,Facing.Up,"Original starter bag interaction");
        if(rescue&&state.Map=="MAP_ROUTE101")return new(Toward(s,10,19),Stage:"Original Birch rescue coordinate trigger");
        if(state.Map=="MAP_LITTLEROOT_TOWN")return new(Toward(s,male?14:5,8),Stage:"Walk to rival house");
        if(state.Map==rival+"1F")return new(TowardWarp(s,rival+"2F"),Stage:"Climb rival stairs");
        if(state.Map==rival+"2F")return InteractAt(s,male?5:3,5,Facing.Up,"Interact with rival source ball");
        throw new NotSupportedException("Replay reached unexpected map: "+state.Map);
    }
    private static StoryReplayDecision InteractAt(TraversalSession s,int x,int y,Facing facing,string stage)
    {
        if(s.Snapshot.X!=x||s.Snapshot.Y!=y)return new(Toward(s,x,y),Stage:stage);
        if(s.Snapshot.Facing!=facing)return new(facing,Stage:stage);
        return new(Interact:true,Stage:stage);
    }
    private static Facing? TowardWarp(TraversalSession s,string destination)
    {
        var warp=s.Catalogue.Find(s.Snapshot.Map)!.Warps.First(w=>w.DestinationMap==destination);
        return Toward(s,warp.X,warp.Y);
    }
    public static Facing? Toward(TraversalSession s,int x,int y,IReadOnlySet<(int X,int Y)>? avoid=null)
    {
        var state=s.Snapshot;var map=s.Catalogue.Find(state.Map)!;
        if(state.X==x&&state.Y==y)return WorldWarpResolver.ArrowDirection(s.EffectiveCell(x,y)!.Behavior);
        var queue=new Queue<(int X,int Y,Facing? First)>();var seen=new HashSet<(int,int)>{(state.X,state.Y)};queue.Enqueue((state.X,state.Y,null));
        while(queue.TryDequeue(out var node))foreach(var direction in new[]{Facing.Up,Facing.Down,Facing.Left,Facing.Right})
        {
            int nx=node.X+(direction==Facing.Left?-1:direction==Facing.Right?1:0),ny=node.Y+(direction==Facing.Up?-1:direction==Facing.Down?1:0);
            if(avoid?.Contains((nx,ny))==true)continue;
            if(seen.Contains((nx,ny))||s.EffectiveCell(nx,ny) is not {} target)continue;
            if(s.Actors.Any(a=>a.X==nx&&a.Y==ny))continue;
            var origin=s.EffectiveCell(node.X,node.Y)!;
            if(WorldWarpResolver.IsSupported(origin.Behavior)&&WorldWarpResolver.Find(map,node.X,node.Y,origin.Elevation)>=0)origin=origin with{Behavior=0};
            byte enteredElevation=target.Elevation is 0 or 15?origin.Elevation:target.Elevation;
            bool warp=WorldWarpResolver.Find(map,nx,ny,enteredElevation)>=0&&WorldWarpResolver.IsSupported(target.Behavior);
            if(warp&&target.Behavior==0x69&&direction!=Facing.Up)continue;
            if(warp)target=target with{Behavior=0,Collision=target.Behavior==0x69?(byte)0:target.Collision};
            if(TerrainRules.Check(origin,target,direction,origin.Elevation)!=WorldMovementBlockReason.None)continue;
            Facing first=node.First??direction;
            if(nx==x&&ny==y)return first;
            // Do not route through an unrelated warp: it changes maps before the planned next step.
            if(warp)continue;
            seen.Add((nx,ny));queue.Enqueue((nx,ny,first));
        }
        throw new InvalidOperationException($"No legal replay route from{state.Map}({state.X},{state.Y}) to({x},{y}).");
    }
}
