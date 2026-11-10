using Emerald.Application;
using Emerald.Core;
using Godot;
using System.Text.Json;

internal sealed class OriginalBerryAtlas002
{
    private sealed record Frame(int Id,int[] Rect);
    private sealed record Step(int Frame,int DurationTicks);
    private sealed record Stage(int StageId,Step[] Animation);
    private sealed record Berry(int Id,int[] FrameIds);
    private sealed record Effect(int[] FrameIds,Step[] Animation,int DurationTicks);
    private readonly Frame[] _frames;
    private readonly Dictionary<int,Stage> _stages;
    private readonly Dictionary<int,Berry> _berries;
    private readonly Effect _sparkle;
    internal Texture2D Texture {get;}

    internal OriginalBerryAtlas002()
    {
        using var json=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://BerryOriginal002/manifest.json"));
        var manifest=json.RootElement;
        Texture=GD.Load<Texture2D>("res://BerryOriginal002/berry-atlas.png")
            ??throw new InvalidDataException("Original berry tree atlas missing.");
        _frames=manifest.GetProperty("Frames").Deserialize<Frame[]>()!;
        _berries=manifest.GetProperty("Berries").Deserialize<Berry[]>()!.ToDictionary(b=>b.Id);
        _stages=manifest.GetProperty("Stages").EnumerateArray()
            .Select(row=>new Stage(row.GetProperty("Stage").GetInt32(),row.GetProperty("Animation").Deserialize<Step[]>()!))
            .ToDictionary(stage=>stage.StageId);
        _sparkle=manifest.GetProperty("Sparkle").Deserialize<Effect>()!;
        if(manifest.GetProperty("Schema").GetInt32()!=1 || _frames.Length!=279 || _berries.Count!=67 ||
            _stages.Count!=5 || _sparkle.DurationTicks!=192 || !_frames.Select(f=>f.Id).SequenceEqual(Enumerable.Range(0,_frames.Length)) ||
            _frames.Any(f=>f.Rect is not {Length:4} || f.Rect[0]<0 || f.Rect[1]<0 || f.Rect[2]!=16 ||
                f.Rect[3] is not(16 or 32) || f.Rect[0]+f.Rect[2]>Texture.GetWidth() || f.Rect[1]+f.Rect[3]>Texture.GetHeight()) ||
            _berries.Values.Any(b=>b.FrameIds.Length!=9 || !ValidFrames(b.FrameIds)) ||
            !ValidFrames(_sparkle.FrameIds) || !ValidSteps(_sparkle.Animation,_sparkle.FrameIds.Length) ||
            _sparkle.Animation.Sum(s=>s.DurationTicks)!=_sparkle.DurationTicks ||
            _stages.Values.Any(s=>s.StageId is <1 or >5 || !ValidSteps(s.Animation,9)))
            throw new InvalidDataException("Unreviewed original berry atlas or animation.");
    }
    private bool ValidFrames(IEnumerable<int> frames)=>frames.All(i=>i>=0 && i<_frames.Length);
    private static bool ValidSteps(Step[] animation,int frameCount)=>
        animation.Length>0 && animation.All(step=>step.Frame>=0 && step.Frame<frameCount && step.DurationTicks>0);
    internal Rect2 Tree(BerryVisualState002 visual)=>
        Region(_berries[visual.Berry].FrameIds[At(_stages[(int)visual.Stage].Animation,visual.FrameTick)]);
    internal Rect2 Sparkle(int tick)=>Region(_sparkle.FrameIds[At(_sparkle.Animation,tick)]);
    private Rect2 Region(int id)
    {
        var r=_frames[id].Rect;
        return new(r[0],r[1],r[2],r[3]);
    }
    private static int At(Step[] steps,int tick)
    {
        int cursor=tick%steps.Sum(step=>step.DurationTicks);
        foreach(var step in steps)
        {
            if(cursor<step.DurationTicks) return step.Frame;
            cursor-=step.DurationTicks;
        }
        throw new InvalidDataException("Missing original berry animation frame.");
    }
}
