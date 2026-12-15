using Emerald.Core;

namespace Emerald.Application;

/// <summary>A single entry request. KO's two requests and retained first
/// displacement remain in SourceKnockoutReaction002.</summary>
public sealed class SourceEntryMotion
{
    private readonly SourceBackMotion? _back;
    private readonly SourceFrontMotion? _front;
    private readonly SourceAffineMotion? _affine;
    private readonly SourceFrontFrameTrack? _track;
    public int Duration {get;}
    public string Family {get;}

    public SourceEntryMotion(SpeciesId species,bool player,uint personality,bool enabled)
    {
        var families=SourceKnockoutReaction.FamiliesFor(species);
        Family=player?families.Back:families.Front;
        if(!enabled)return;
        if(player&&SourceBackMotion.Supports(Family))_back=new(Family,personality);
        else if(!player&&SourceFrontMotion.Supports(Family))_front=new(Family);
        else _affine=new(Family,personality);
        if(!player)_track=SourceFrontFrameTrack.For(species,Family)
            ??throw new NotSupportedException("Entry frame track unavailable for "+species);
        Duration=Math.Max(_back?.Duration??_front?.Duration??_affine!.Duration,
            _track is null?0:_track.Steps.Sum(step=>step.Duration)+1);
    }

    public (int X,int Y) At(int age)
    {
        if(age<0)return(0,0);
        return _back?.At(age)??_front?.At(age,(0,0))??(_affine is null?(0,0):(_affine.At(age).X,_affine.At(age).Y));
    }
    public SourceAffinePose? AffineAt(int age)=>age<0?null:_affine?.At(age);
    public string? FrameResourceAt(int age,bool shiny,bool female)=>age<0?null:_track?.ResourceAt(age+66,shiny,female);
}
