using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceSendOutBall002(ushort Item,string Resource,byte Red,byte Green,byte Blue);
public readonly record struct SourceSendOutFrame002(SourceBallReleaseFrame002 Ball,int MonX,int MonY,int? HealthboxOffset);

/// <summary>Ordinary singles send-out. Ball primitives are shared with
/// the tutorial adapter. No battle rules or save state live here.</summary>
public sealed class SourceSendOut002
{
    private sealed record SpeciesProfile(ushort Species,int BackYOffset,int FrontDelay);
    private sealed record Document(int Schema,bool EnemyThrows,bool PlayerThrowSound,bool EnemyThrowSound,
        SpeciesProfile[] Species,SourceSendOutBall002[] Balls);
    private static readonly Document Data=Load();
    private readonly SourceBallRelease002 _release;
    private readonly SourceEntryMotion002 _motion;
    public bool Player {get;}
    public SpeciesId Species {get;}
    public bool InitialTrainer {get;}
    public bool Shiny {get;}
    public SourceSendOutBall002 Ball {get;}
    public int CryTick=>_release.CryTick;
    public int OpenTick=>_release.OpenTick;
    public int MotionEndTick=>CryTick+_motion.Duration;
    // The switch controller first observes the release-data sprite. The
    // player starts its healthbox then; the opponent transfers to a second
    // CB1 handler, which additionally waits for motion and shiny completion.
    public int HealthboxStart=>InitialTrainer?CryTick:Player?CryTick+1:
        Math.Max(CryTick+2,Math.Max(MotionEndTick,Shiny?CryTick+SourceShinyPresentation002.ControllerReadyFrame():0)+1);
    public int Duration=>Math.Max(Math.Max(HealthboxStart+23,MotionEndTick+1),_release.PaletteEndTick);
    public static bool Supports(SpeciesId species)=>Data.Species.Any(row=>row.Species==(ushort)species);

    public SourceSendOut002(SpeciesId species,bool player,uint personality,bool scenes,ItemId ball,bool initialTrainer,bool shiny=false)
    {
        var profile=Data.Species.SingleOrDefault(row=>row.Species==(ushort)species)
            ??throw new NotSupportedException("Ordinary source release unavailable for "+species);
        Player=player;Species=species;InitialTrainer=initialTrainer;Shiny=shiny;
        Ball=Data.Balls.SingleOrDefault(row=>row.Item==(ushort)ball)
            ??throw new NotSupportedException("Unreviewed source send-out ball "+ball);
        _release=player?new(initialTrainer?31:0,24,68,72,Math.Min(104,80+profile.BackYOffset+8)+24):new(0,200,24,176,64);
        _motion=new(species,player,personality,scenes);
    }

    public SourceSendOutFrame002 At(int tick)
    {
        var ball=_release.At(tick);
        var (x,y)=_motion.At(tick-CryTick);
        int? hud=tick<HealthboxStart?null:Math.Max(0,22-(tick-HealthboxStart))*5*(Player?1:-1);
        return new(ball,x,y+ball.MonY,hud);
    }
    public SourceAffinePose002? AffineAt(int tick)=>_motion.AffineAt(tick-CryTick);
    public string? FrameResourceAt(int tick,bool shiny,bool female)=>_motion.FrameResourceAt(tick-CryTick,shiny,female);

    private static Document Load()
    {
        using var stream=typeof(SourceSendOut002).Assembly.GetManifestResourceStream("Emerald.Application.Data.send-out-002.json")
            ??throw new InvalidDataException("Source send-out profile absent.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source send-out profile.");
        data = data with { Species = [..data.Species,
            ..SourceEvolutionResources105.ConsumerRows<SpeciesProfile>("SendOutProfiles")] };
        if(data.Schema!=1||!data.EnemyThrows||!data.PlayerThrowSound||!data.EnemyThrowSound||
            data.Species.Any(row=>row.FrontDelay!=0||row.BackYOffset is <0 or >32)||
            data.Species.Select(row=>row.Species).Distinct().Count()!=data.Species.Length||
            !data.Species.Select(row=>row.Species).Order().SequenceEqual(SourceBattleAppearance002.Original.Select(row=>row.Species).Distinct().Order())||
            !data.Balls.Select(row=>row.Item).Order().SequenceEqual(new ushort[]{1,2,3,4,5})||
            data.Balls.Any(row=>row.Red>31||row.Green>31||row.Blue>31||row.Resource.Contains("..",StringComparison.Ordinal)))
            throw new InvalidDataException("Unreviewed source send-out profile.");
        return data;
    }
}
