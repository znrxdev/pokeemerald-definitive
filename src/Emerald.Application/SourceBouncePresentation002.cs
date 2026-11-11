using System.Text.Json;

namespace Emerald.Application;

public readonly record struct BounceSpriteFrame002(bool BallVisible,bool PokemonVisible,
    int MatrixX,int MatrixY,int Y,int ShakeY);
public sealed record BounceSoundCue002(int Tick,string Id);

/// <summary>Pure presentation sampling of the effective native Bounce callbacks.
/// No battle rule, entropy, party value or scene timer is mutated here.</summary>
public static class SourceBouncePresentation002
{
    private sealed record Profile(int Schema,int Move,int[][] ChargeFrames,int LandingStep,
        int InitialY,int LandingScaleX,int LandingScaleY,int LandingClipTicks,
        int ImpactTick,int ImpactTicks,int ShakeCount,int ShakeDelay,int ShakeY,
        Dictionary<string,JsonElement[][]> SoundCues,string SourcePlanSha256,
        Dictionary<string,string> SourceHashes);
    private static readonly Profile Data=Load();
    public static int ChargeTicks=>Data.ChargeFrames.Length;
    public static int StrikeTicks=>Data.LandingClipTicks;
    public static int ImpactTick=>Data.ImpactTick;
    public static int ImpactTicks=>Data.ImpactTicks;
    private static Profile Load()
    {
        using var stream=typeof(SourceBouncePresentation002).Assembly
            .GetManifestResourceStream("Emerald.Application.Data.bounce-presentation-002.json")
            ??throw new InvalidDataException("Bounce source presentation absent.");
        var d=JsonSerializer.Deserialize<Profile>(stream)
            ??throw new InvalidDataException("Empty Bounce source presentation.");
        if(d.Schema!=1||d.Move!=340||d.ChargeFrames.Length!=25
            ||d.ChargeFrames.Any(f=>f.Length!=2||f.Any(v=>v==0))
            ||d.LandingStep!=10||d.InitialY!=-32||d.LandingClipTicks!=29
            ||d.ShakeCount!=11||d.ShakeDelay!=1||d.ImpactTick!=7||d.ImpactTicks!=8
            ||d.SourcePlanSha256.Length!=64||d.SourceHashes.Values.Any(h=>h.Length!=64))
            throw new InvalidDataException("Unreviewed Bounce source presentation.");
        return d;
    }
    public static IReadOnlyList<BounceSoundCue002> SoundCues(bool charging)
        =>Array.AsReadOnly(Data.SoundCues[charging?"Charge":"Strike"].Select(row=>
            new BounceSoundCue002(row[0].GetInt32(),row[1].GetString()!)).ToArray());
    public static BounceSpriteFrame002 Charge(int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        if(tick>=ChargeTicks)return new(false,false,256,256,0,0);
        var f=Data.ChargeFrames[tick];
        // Native ConvertScaleParam and ObjAffineSet at rotation zero.
        return new(true,false,65536/f[0],65536/f[1],0,0);
    }
    public static BounceSpriteFrame002 Strike(int tick,int targetY)
    {
        if(tick<0||targetY is <0 or >160)throw new ArgumentOutOfRangeException(nameof(tick));
        int y=Data.InitialY,phase=1;bool visible=true;
        for(int t=1;t<=tick&&visible;t++)
        {
            y+=phase==1?Data.LandingStep:-Data.LandingStep;
            if(phase==1&&y>=targetY)phase=2;
            else if(phase==2&&y<Data.InitialY)visible=false;
        }
        int shake=tick>=Data.ImpactTick&&tick<Data.ImpactTick+Data.ShakeCount*2-1
            &&((tick-Data.ImpactTick+1)/2)%2==0?Data.ShakeY:0;
        return new(visible,!visible,65536/Data.LandingScaleX,65536/Data.LandingScaleY,y,shake);
    }
}
