using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private readonly Dictionary<(Emerald.Core.Stat Stat, bool Increase), byte[]> _statBackgrounds002 = new();
    private ImageTexture? _statTexture002;
    private ulong _statSource002;
    private byte[] _statBase002 = [];
    private byte[] _statPixels002 = [];
    private (long Event, int Tick, Vector2 Position) _statFrame002;

    private static byte[] ReadStatPixels002(Texture2D texture)
    {
        using var image = texture.GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return image.GetData();
    }

    private Texture2D StatBattlerTexture002(Texture2D battler, int actor, Vector2 position)
    {
        if (Visual003 is not { Event: { Actor: var target, StatChange002: { } effect } clip, Tick: var tick }
            || actor != target)
            return battler;
        var (scrollX, scrollY, alpha) = effect.At(tick);
        if (alpha == 0) return battler;
        ulong source = battler.GetInstanceId();
        var frame = (clip.Id, tick, position);
        if (_statTexture002 is not null && _statSource002 == source && _statFrame002 == frame)
            return _statTexture002;

        var key = (effect.Stat, effect.Stages > 0);
        if (!_statBackgrounds002.TryGetValue(key, out var background))
        {
            string stat = effect.Stat.ToString().ToLowerInvariant();
            string direction = key.Item2 ? "increase" : "decrease";
            using var texture = GD.Load<Texture2D>($"res://StatChangeOriginal002/{stat}-{direction}.png")
                ?? throw new InvalidDataException($"Original stat animation missing: {stat}-{direction}");
            if (texture.GetSize() != new Vector2(256, 256))
                throw new InvalidDataException("Invalid stat animation tilemap size.");
            background = ReadStatPixels002(texture);
            _statBackgrounds002.Add(key, background);
        }
        if (_statSource002 != source)
        {
            _statSource002 = source;
            _statBase002 = ReadStatPixels002(battler);
            _statPixels002 = new byte[_statBase002.Length];
        }
        _statBase002.CopyTo(_statPixels002, 0);
        int width = battler.GetWidth(), height = battler.GetHeight();
        int screenX = (int)position.X, screenY = (int)position.Y;
        for (int y = 0; y < height; y++)
        {
            int backgroundRow = ((screenY + y + scrollY) & 255) * 256;
            for (int x = 0; x < width; x++)
            {
                int pixel = (y * width + x) * 4;
                int color = (backgroundRow + ((screenX + x + scrollX) & 255)) * 4;
                if (_statBase002[pixel + 3] == 0 || background[color + 3] == 0) continue;
                for (int channel = 0; channel < 3; channel++)
                    _statPixels002[pixel + channel] = SourceStatItemPresentation002.BlendChannel(
                        background[color + channel], _statBase002[pixel + channel], alpha);
            }
        }
        using var blended = Image.CreateFromData(width, height, false, Image.Format.Rgba8, _statPixels002);
        if (_statTexture002?.GetSize() == battler.GetSize()) _statTexture002.Update(blended);
        else
        {
            _statTexture002?.Dispose();
            _statTexture002 = ImageTexture.CreateFromImage(blended);
        }
        _statFrame002 = frame;
        return _statTexture002;
    }
}
