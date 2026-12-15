
namespace Emerald.Application;

public sealed record WaterIntroFrame(int X,int Y,int Top,int Bottom,int Displacement,
    int Eva,int Evb,bool Bg1Visible,bool SpritesReleased);

/// <summary>Ordinary water opening tasks reconstructed from frozen source.
/// The presentation clock is independent of Battle RNG and message confirmation.</summary>
public static class SourceWaterIntro
{
    private sealed record Profile(int Schema,Dictionary<string,WaterIntroFrame[]> Frames,
        Dictionary<string,string> SourceHashes,string R22ManifestSha256);
    private static readonly Profile Data=Load();
    public const int SpriteReleaseTick=33, NativeWildSlideTicks=120, LastTick=154;
    private static Profile Load()
    {
        var d = ApplicationData.Read<Profile>("water-intro-presentation.json");
        if(d.Schema!=1||!d.Frames.Keys.ToHashSet().SetEquals(new[]{"Pond","Water"})
            ||d.Frames.Values.Any(frames=>frames.Length!=155||!frames[33].SpritesReleased
                ||frames[32].SpritesReleased||frames[^1].Bg1Visible)
            ||d.SourceHashes.Values.Any(h=>h.Length!=64)||d.R22ManifestSha256.Length!=64)
            throw new InvalidDataException("Unreviewed water intro projection.");
        return d;
    }
    public static bool Applies(CampaignBattleSnapshot view)
        => !view.CatchTutorial&&view.Terrain is CampaignBattleTerrain.Pond or CampaignBattleTerrain.Water;
    // BGCNT_TXT256x512: only the first 32x32 screen block is loaded.
    // The lower block remains tile zero after CB2_InitBattleInternal clears VRAM.
    public static int ForegroundSourceRow(int screenY, WaterIntroFrame frame)
    {
        if (screenY is < 0 or >= 160) throw new ArgumentOutOfRangeException(nameof(screenY));
        return (screenY + frame.Y) & 511;
    }
    public static WaterIntroFrame Frame(CampaignBattleTerrain terrain,int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        if(terrain is not(CampaignBattleTerrain.Pond or CampaignBattleTerrain.Water))
            throw new NotSupportedException("This intro projection only covers ordinary Pond and Water.");
        return Data.Frames[terrain==CampaignBattleTerrain.Pond?"Pond":"Water"][Math.Min(tick,LastTick)];
    }
}
