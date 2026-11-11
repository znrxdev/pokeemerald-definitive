using System.Text.Json;

namespace Emerald.Application;

public sealed record WaterIntroFrame002(int X,int Y,int Top,int Bottom,int Displacement,
    int Eva,int Evb,bool Bg1Visible,bool SpritesReleased);

/// <summary>Ordinary water opening tasks reconstructed from frozen source.
/// The presentation clock is independent of Battle RNG and message confirmation.</summary>
public static class SourceWaterIntro002
{
    private sealed record Profile(int Schema,Dictionary<string,WaterIntroFrame002[]> Frames,
        Dictionary<string,string> SourceHashes,string R22ManifestSha256);
    private static readonly Profile Data=Load();
    public const int SpriteReleaseTick=33, NativeWildSlideTicks=120, LastTick=154;
    private static Profile Load()
    {
        using var stream=typeof(SourceWaterIntro002).Assembly
            .GetManifestResourceStream("Emerald.Application.Data.water-intro-presentation-002.json")
            ??throw new InvalidDataException("Source water intro absent.");
        var d=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Empty water intro.");
        if(d.Schema!=1||!d.Frames.Keys.ToHashSet().SetEquals(new[]{"Pond","Water"})
            ||d.Frames.Values.Any(frames=>frames.Length!=155||!frames[33].SpritesReleased
                ||frames[32].SpritesReleased||frames[^1].Bg1Visible)
            ||d.SourceHashes.Values.Any(h=>h.Length!=64)||d.R22ManifestSha256.Length!=64)
            throw new InvalidDataException("Unreviewed water intro projection.");
        return d;
    }
    public static bool Applies(CampaignBattleSnapshot view)
        => !view.CatchTutorial002&&view.Terrain002 is CampaignBattleTerrain002.Pond or CampaignBattleTerrain002.Water;
    // BGCNT_TXT256x512: only the first 32x32 screen block is loaded.
    // The lower block remains tile zero after CB2_InitBattleInternal clears VRAM.
    public static int ForegroundSourceRow002(int screenY, WaterIntroFrame002 frame)
    {
        if (screenY is < 0 or >= 160) throw new ArgumentOutOfRangeException(nameof(screenY));
        return (screenY + frame.Y) & 511;
    }
    public static WaterIntroFrame002 Frame(CampaignBattleTerrain002 terrain,int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        if(terrain is not(CampaignBattleTerrain002.Pond or CampaignBattleTerrain002.Water))
            throw new NotSupportedException("This intro projection only covers ordinary Pond and Water.");
        return Data.Frames[terrain==CampaignBattleTerrain002.Pond?"Pond":"Water"][Math.Min(tick,LastTick)];
    }
}
