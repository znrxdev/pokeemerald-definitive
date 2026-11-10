namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private bool AdvanceRepelOnCompletedStep002(bool coordinateCandidate)
    {
        if(!IsCampaign || coordinateCandidate || Events?.IsActive==true || Events is null ||
            _lifecycle?.Snapshot.InputLocked==true || _warpTicks!=0 || _warpNeutral)return false;
        int remaining=_world.GetVar("VAR_REPEL_STEP_COUNT");
        if(remaining==0)return false;
        if(remaining is <0 or >=0x8000)throw new NotSupportedException("This field spray requires its own encounter contract.");
        if(remaining==1)Events.ValidateProgram("EventScript_SprayWoreOff");
        _world.SetVar("VAR_REPEL_STEP_COUNT",remaining-1);
        if(remaining!=1)return false;
        var result=Events.RunMapCallback(_world.CurrentMap,"EventScript_SprayWoreOff");
        if(!result.Accepted)throw new InvalidOperationException("The source Repel expiration could not acquire control: "+result.Reason);
        _signals.Add(new(_tick,_step,"SourceRepelExpired",_world.CurrentMap,_world.Position.X,_world.Position.Y,"EventScript_SprayWoreOff"));
        return true;
    }
}
