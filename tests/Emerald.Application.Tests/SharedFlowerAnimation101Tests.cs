using System.Security.Cryptography;
using System.Text.Json;
using Emerald.MapImport;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SharedFlowerAnimation101Tests
{
    // Independent static PNG/palette oracle from project_shared_flowers_r101.py.
    // Hashes cover four source 8x8 tiles in DMA order, rather than rendered frames.
    private static readonly string[] RgbaHashes =
    [
        "951c45b7e74898b55434405cf486abdc954651486216aaff89d45e4e4cf22e6b",
        "81f69ccdc388520df717962d86e1c7e684d4f0bf94ecb1baf0ada71788bdf2e9",
        "951c45b7e74898b55434405cf486abdc954651486216aaff89d45e4e4cf22e6b",
        "98617527e2a20dba25304c419a0fb802509ef8ea4cc5423b001c206713339f3e"
    ];

    private static ImportedMap Map(string name) => JsonSerializer.Deserialize<ImportedMap>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"NewGameCorpus","Maps",name+".json")))!;

    private static string FlowerHash(ImportedMap map,byte[] rgba)
    {
        var pixels = new List<byte>();
        foreach (var entry in map.Atlas.Where(a=>a.TileId is >=508 and <512).OrderBy(a=>a.TileId))
        for (int y=0;y<8;y++)
        for (int x=0;x<8;x++)
        {
            int offset=((entry.Index/32*8+y)*256+entry.Index%32*8+x)*4;
            pixels.AddRange(rgba.AsSpan(offset,4).ToArray());
        }
        return Convert.ToHexString(SHA256.HashData(pixels.ToArray())).ToLowerInvariant();
    }

    [Theory]
    [InlineData("LittlerootTown")]
    [InlineData("OldaleTown")]
    [InlineData("Route102")]
    public void SharedOriginalFlowerFramesAdvanceAtNativeBoundariesAndResetWithoutTouchingOtherTiles(string name)
    {
        var map=Map(name);
        var track=Assert.Single(map.Animations,a=>a.Program is not null);
        Assert.Equal("QueueAnimTiles_General_Flower",track.Name);
        Assert.Equal("TilesetAnim_General",track.Callback);
        Assert.Equal(508,track.DestinationTile);Assert.Equal(4,track.TileCount);
        Assert.Equal(new[]{"0.png","1.png","0.png","2.png"},track.Frames.Select(Path.GetFileName));
        Assert.Equal(16,track.Program!.Uploads.Length);
        var entries=map.Atlas.Where(a=>a.TileId is >=508 and <512).ToArray();
        Assert.Equal(4,entries.Length);Assert.All(entries,e=>Assert.Equal(2,e.Palette));
        int height=Math.Max(1,(map.Atlas.Length+31)/32)*8;
        var original=Enumerable.Repeat((byte)0xa5,256*height*4).ToArray();
        var state=new MapAnimationState(map,256,original);
        for(int tick=1;tick<16;tick++)Assert.Empty(state.Advance());
        Assert.Equal(original,state.AtlasRgba);
        Assert.Single(state.Advance());Assert.Equal(RgbaHashes[1],FlowerHash(map,state.AtlasRgba));
        for(int tick=17;tick<=256;tick++)
        {
            var updates=state.Advance();
            if(tick%16==0)
            {
                Assert.Single(updates);
                Assert.Equal(RgbaHashes[(tick/16)%4],FlowerHash(map,state.AtlasRgba));
            }
            else Assert.Empty(updates);
        }
        Assert.Equal(0,state.Counter);Assert.Equal(256,state.Ticks);
        var flowerPixels=new HashSet<int>();
        foreach(var entry in entries)
        for(int y=0;y<8;y++)
        for(int x=0;x<8;x++)
        for(int channel=0;channel<4;channel++)
            flowerPixels.Add(((entry.Index/32*8+y)*256+entry.Index%32*8+x)*4+channel);
        Assert.All(Enumerable.Range(0,original.Length).Where(i=>!flowerPixels.Contains(i)),i=>Assert.Equal(original[i],state.AtlasRgba[i]));
        state.Reset();Assert.Equal(0,state.Counter);Assert.Equal(0,state.Ticks);Assert.Equal(original,state.AtlasRgba);
    }

    [Theory]
    [InlineData("Route101")]
    [InlineData("Route103")]
    public void GeneralMapsWithoutFlowerReferencesDoNotGainAnUnnecessaryAnimatedTexture(string name)
    {
        var map=Map(name);
        Assert.DoesNotContain(map.Atlas,a=>a.TileId is >=508 and <512);
        Assert.All(map.Animations,a=>Assert.Null(a.Program));
    }
}
