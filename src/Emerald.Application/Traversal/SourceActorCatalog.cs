using System.Text.Json;
using Emerald.World;
namespace Emerald.Application;
public sealed record SourceActorFrame(int Frame,int Ticks,bool FlipH);
public sealed record SourceActorDefinition(string GraphicsId,int Width,int Height,int FrameCount,string Texture,Dictionary<string,SourceActorFrame[]> Animations,bool Inanimate,string OutputSha256);
public sealed record SourceActorDocument(int Schema,SourceActorDefinition[] Actors,string PlanSha256);
public sealed class SourceActorCatalog
{
    private readonly IReadOnlyDictionary<string,SourceActorDefinition> _actors;
    public SourceActorCatalog(string json)
    {
        var doc=JsonSerializer.Deserialize<SourceActorDocument>(json)??throw new InvalidDataException("Actor catalog missing.");
        if(doc.Schema!=1||doc.PlanSha256.Length!=64)throw new InvalidDataException("Actor catalog provenance missing.");
        foreach(var a in doc.Actors)
        {
            if(a.Width<=0||a.Height<=0||a.FrameCount<1||a.OutputSha256.Length!=64||a.Animations.Values.Any(s=>s.Length==0||s.Any(f=>f.Frame<0||f.Frame>=a.FrameCount||f.Ticks<1)))throw new InvalidDataException("Invalid original actor geometry/animation.");
        }
        _actors=doc.Actors.ToDictionary(a=>a.GraphicsId,StringComparer.Ordinal);
    }
    public SourceActorDefinition? Find(string id)=>_actors.GetValueOrDefault(id);
    public static SourceActorFrame Pose(SourceActorDefinition actor,Facing facing,bool walking,int elapsed,bool running=false)
    {
        if(actor.Inanimate)return new(0,1,false);
        string direction=facing switch{Facing.Down=>"SOUTH",Facing.Up=>"NORTH",Facing.Left=>"WEST",Facing.Right=>"EAST",_=>throw new ArgumentOutOfRangeException(nameof(facing))};
        string animation = (running ? "ANIM_RUN_" : walking ? "ANIM_STD_GO_" : "ANIM_STD_FACE_") + direction;
        return PoseAnimation(actor, animation, elapsed);
    }

    public static SourceActorFrame PoseAnimation(SourceActorDefinition actor, string animation, int elapsed)
    {
        var frames=actor.Animations.GetValueOrDefault(animation)??throw new InvalidDataException("Unavailable original actor animation: "+animation);
        int cursor=Math.Max(0,elapsed)%frames.Sum(f=>f.Ticks);
        foreach(var frame in frames){if(cursor<frame.Ticks)return frame;cursor-=frame.Ticks;}
        throw new InvalidDataException("Animation timeline invalid.");
    }
}
