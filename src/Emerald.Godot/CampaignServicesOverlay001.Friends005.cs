using System.Buffers.Binary;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay001
{
    private sealed record FriendsPattern005(string Name, byte[] Tiles, byte[] Map, ushort[] Palette);
    private sealed record FriendsAssets005(FriendsPattern005[] Patterns, byte[][] Icons);

    private FriendsAssets005? _friendsAssets005;
    private (byte Pattern, byte Icon, ushort Background, ushort Foreground)? _friendsColors005;
    private Texture2D? _friendsTexture005;
    private Texture2D? _wallpaperFadeSource005;
    private readonly Dictionary<int, Texture2D> _wallpaperFades005 = [];

    private Texture2D BoxWallpaper005(int wallpaper, WaldaWallpaper005? walda, int fade = 0)
    {
        Texture2D texture = wallpaper == WaldaWallpaper005.Friends
            ? FriendsTexture005(walda ?? throw new InvalidDataException("Missing Walda wallpaper state."))
            : StorageTexture005("wallpaper-" + wallpaper);
        if (fade == 0) return texture;
        if (_wallpaperFadeSource005 != texture)
        {
            ClearWallpaperFades005();
            _wallpaperFadeSource005 = texture;
        }
        if (_wallpaperFades005.TryGetValue(fade, out var cached)) return cached;

        using var image = texture.GetImage();
        image.Convert(Image.Format.Rgba8);
        byte[] bytes = image.GetData();
        for (int offset = 0; offset < bytes.Length; offset += 4)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                int source = bytes[offset + channel] >> 3;
                bytes[offset + channel] = ExpandRgb5(source + ((31 - source) * fade >> 4));
            }
        }
        using var faded = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, bytes);
        return _wallpaperFades005[fade] = ImageTexture.CreateFromImage(faded);
    }

    private static byte ExpandRgb5(int channel) => (byte)((channel << 3) | (channel >> 2));

    private void ClearWallpaperFades005()
    {
        foreach (var texture in _wallpaperFades005.Values) texture.Dispose();
        _wallpaperFades005.Clear();
    }

    public override void _ExitTree()
    {
        EndPokedexCryVisual002();
        foreach (var texture in _cryNeedleTextures002.Values) texture.Dispose();
        _cryNeedleTextures002.Clear();
        _dexAreaGlowTexture002?.Dispose();
        ClearWallpaperFades005();
        _friendsTexture005?.Dispose();
        foreach(var texture in _storageItemAffine005.Values) texture.Dispose();
        ResetPcFade005();
        foreach(var texture in _pcMosaicTextures005.Values) texture.Dispose();
        foreach (var texture in _staticPartyIcons) texture.Dispose();
    }

    private Texture2D FriendsTexture005(WaldaWallpaper005 walda)
    {
        var key = (walda.Pattern, walda.Icon, walda.Background, walda.Foreground);
        if (_friendsColors005 == key) return _friendsTexture005!;

        _friendsAssets005 ??= JsonSerializer.Deserialize<FriendsAssets005>(
            Godot.FileAccess.GetFileAsString("res://StorageOriginal005/friends.json"))
            ?? throw new InvalidDataException("Original Walda art is missing.");
        var pattern = _friendsAssets005.Patterns[walda.Pattern];
        byte[] tiles = pattern.Tiles.ToArray();
        _friendsAssets005.Icons[walda.Icon].CopyTo(tiles, 0x800);
        ushort[] colors = pattern.Palette.ToArray();
        colors[1] = colors[17] = walda.Background;
        colors[2] = colors[18] = walda.Foreground;

        const int width = 160, height = 144;
        byte[] rgba = new byte[width * height * 4];
        for (int cell = 0; cell < 360; cell++)
        {
            ushort entry = BinaryPrimitives.ReadUInt16LittleEndian(pattern.Map.AsSpan(cell * 2));
            int bank = entry >> 12;
            if (bank == 0) continue; // These source cells are transparent over the scrolling layer.
            int tile = (entry & 1023) * 32;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int sx = (entry & 1024) != 0 ? 7 - x : x;
                int sy = (entry & 2048) != 0 ? 7 - y : y;
                int index = (tiles[tile + sy * 4 + sx / 2] >> ((sx % 2) * 4)) & 15;
                if (index == 0) continue;
                ushort color = colors[(bank - 1) * 16 + index];
                int offset = ((cell / 20 * 8 + y) * width + cell % 20 * 8 + x) * 4;
                rgba[offset] = ExpandRgb5(color & 31);
                rgba[offset + 1] = ExpandRgb5((color >> 5) & 31);
                rgba[offset + 2] = ExpandRgb5((color >> 10) & 31);
                rgba[offset + 3] = 255;
            }
        }
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        _friendsTexture005?.Dispose();
        _friendsColors005 = key;
        return _friendsTexture005 = ImageTexture.CreateFromImage(image);
    }
}
