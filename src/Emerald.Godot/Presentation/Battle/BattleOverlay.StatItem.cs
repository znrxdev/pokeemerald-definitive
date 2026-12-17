using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private readonly Dictionary<(Emerald.Core.Stat Stat, bool Increase), byte[]> _statBackgrounds = new();
    private ImageTexture? _statTexture;
    private ulong _statSource;
    private byte[] _statBase = [];
    private byte[] _statPixels = [];
    private (long Event, int Tick, Vector2 Position) _statFrame;

    private static byte[] ReadStatPixels(Texture2D texture)
    {
        using var image = texture.GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return image.GetData();
    }

    private Texture2D StatBattlerTexture(Texture2D battler, int actor, Vector2 position)
    {
        if (Visual is not { Event: { Actor: var target, StatChange: { } effect } clip, Tick: var tick }
            || actor != target)
            return battler;
        var (scrollX, scrollY, alpha) = effect.At(tick);
        if (alpha == 0) return battler;
        ulong source = battler.GetInstanceId();
        var frame = (clip.Id, tick, position);
        if (_statTexture is not null && _statSource == source && _statFrame == frame)
            return _statTexture;

        var key = (effect.Stat, effect.Stages > 0);
        if (!_statBackgrounds.TryGetValue(key, out var background))
        {
            string stat = effect.Stat.ToString().ToLowerInvariant();
            string direction = key.Item2 ? "increase" : "decrease";
            using var texture = GD.Load<Texture2D>($"res://StatChangeOriginal002/{stat}-{direction}.png")
                ?? throw new InvalidDataException($"Original stat animation missing: {stat}-{direction}");
            if (texture.GetSize() != new Vector2(256, 256))
                throw new InvalidDataException("Invalid stat animation tilemap size.");
            background = ReadStatPixels(texture);
            _statBackgrounds.Add(key, background);
        }
        if (_statSource != source)
        {
            _statSource = source;
            _statBase = ReadStatPixels(battler);
            _statPixels = new byte[_statBase.Length];
        }
        _statBase.CopyTo(_statPixels, 0);
        int width = battler.GetWidth(), height = battler.GetHeight();
        int screenX = (int)position.X, screenY = (int)position.Y;
        for (int y = 0; y < height; y++)
        {
            int backgroundRow = ((screenY + y + scrollY) & 255) * 256;
            for (int x = 0; x < width; x++)
            {
                int pixel = (y * width + x) * 4;
                int color = (backgroundRow + ((screenX + x + scrollX) & 255)) * 4;
                if (_statBase[pixel + 3] == 0 || background[color + 3] == 0) continue;
                for (int channel = 0; channel < 3; channel++)
                    _statPixels[pixel + channel] = SourceStatItemPresentation.BlendChannel(
                        background[color + channel], _statBase[pixel + channel], alpha);
            }
        }
        using var blended = Image.CreateFromData(width, height, false, Image.Format.Rgba8, _statPixels);
        if (_statTexture?.GetSize() == battler.GetSize()) _statTexture.Update(blended);
        else
        {
            _statTexture?.Dispose();
            _statTexture = ImageTexture.CreateFromImage(blended);
        }
        _statFrame = frame;
        return _statTexture;
    }
}
