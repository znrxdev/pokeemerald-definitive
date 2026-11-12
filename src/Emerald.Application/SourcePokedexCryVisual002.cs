namespace Emerald.Application;

/// <summary>Transient classic Pokédex waveform and needle callbacks. Input is
/// the 16 unsigned amplitude bytes read by the original visual task.</summary>
public sealed class SourcePokedexCryVisual002
{
    public const int BufferWidth = 256, VisibleWidth = 240, Height = 56;
    private static readonly byte[] Gradient = [15, 14, 13, 12, 11, 10, 9, 8, 8, 9, 10, 11, 12, 13, 14, 15];
    private readonly byte[] _tile, _pixels = new byte[BufferWidth * Height], _visible = new byte[VisibleWidth * Height];
    private readonly byte[] _amplitudes = new byte[16];
    private int _previousY = 28, _rotation = 32, _target = 32, _increment;
    public int Ticks { get; private set; }
    public int Head { get; private set; }
    public int CryState { get; private set; }
    public int Rotation => _rotation;
    public int NeedleX => 184 + CaptureVisual006.Sin((_rotation + 127) & 255, 256) * 24 / 256;
    public int NeedleY => 80 + CaptureVisual006.Sin(((_rotation + 127) & 255) + 64, 256) * 24 / 256;
    public ReadOnlySpan<byte> Pixels => _visible;

    public SourcePokedexCryVisual002(ReadOnlySpan<byte> backgroundTile)
    {
        if (backgroundTile.Length != 64 || backgroundTile.ContainsAnyExceptInRange((byte)0, (byte)15))
            throw new ArgumentException("The source waveform needs one 8×8 palette tile.", nameof(backgroundTile));
        _tile = backgroundTile.ToArray();
        for (int x = 0; x < BufferWidth; x++) ClearColumn(x);
        for (int x = 0; x < 240; x++) DrawSegment(x, 0);
        Publish(0);
    }

    public void StartPlayback() => CryState = 1;

    public void Advance(bool playing, ReadOnlySpan<byte> amplitudes, bool delayedRestart = false)
    {
        if (amplitudes.Length != 16)
            throw new ArgumentException("Cry waveform callbacks require sixteen samples.", nameof(amplitudes));
        Publish(Head); // CopyWindowToVram precedes this callback's writes.
        Head = (Head + 2) & 255;
        int clearedTile = (Head / 8 + 31) & 31;
        for (int x = clearedTile * 8; x < clearedTile * 8 + 8; x++) ClearColumn(x);
        Ticks++;
        if (delayedRestart)
        {
            StartPlayback();
            DrawFlatline();
            return;
        }
        if (CryState == 0)
        {
            DrawFlatline();
            return;
        }
        if (CryState > 8 && !playing)
        {
            CryState = 0;
            DrawFlatline();
            return;
        }
        if (CryState is 1 or > 8)
        {
            amplitudes.CopyTo(_amplitudes);
            CryState = 1;
        }
        int pair = 2 * (CryState - 1);
        DrawSegment((240 + Head - 2) & 255, _amplitudes[pair]);
        DrawSegment((240 + Head - 1) & 255, _amplitudes[pair + 1]);
        CryState++;
    }

    public void AnimateNeedle()
    {
        if (CryState == 0)
        {
            _target = 32;
            if (_rotation > 0)
            {
                if (_increment != 1) _increment = (_increment - 1) & 255;
            }
            else _increment = 5;
        }
        else if (CryState == 2)
        {
            sbyte peak = 0;
            foreach (byte amplitude in _amplitudes)
                if (peak < amplitude) peak = unchecked((sbyte)amplitude);
            SetTarget(peak * 208 / 256);
        }
        else if (CryState == 6)
            SetTarget(unchecked((sbyte)(_amplitudes[10] * 208 / 256)));

        if (_rotation < _target)
        {
            _rotation = unchecked((sbyte)(_rotation + _increment));
            if (_rotation > _target) { _rotation = _target; _target = 0; }
        }
        else if (_rotation > _target)
        {
            _rotation = unchecked((sbyte)(_rotation - _increment));
            if (_rotation < _target) { _rotation = _target; _target = 0; }
        }
    }

    private void SetTarget(int offset)
    {
        int target = (32 - offset) & 255;
        if (target is > 32 and < 224) target = 224;
        _target = unchecked((sbyte)target);
        _increment = 5;
    }

    private void DrawFlatline()
    {
        DrawSegment((240 + Head - 2) & 255, 0);
        DrawSegment((240 + Head - 1) & 255, 0);
    }

    private void DrawSegment(int x, byte amplitude)
    {
        // Source arithmetic stores (amplitude + 127) * 256 in u16 first.
        int y = Math.Min(55, (((amplitude + 127) * 256) & 65535) / 1152);
        int endpoint = y, direction = y > _previousY ? -1 : 1;
        do
        {
            _pixels[y * BufferWidth + x] = Gradient[((y / 3) - 1) & 15];
            y += direction;
        }
        while (direction < 0 ? y > _previousY : y < _previousY);
        _previousY = endpoint;
    }

    private void ClearColumn(int x)
    {
        for (int y = 0; y < Height; y++)
            _pixels[y * BufferWidth + x] = _tile[(y & 7) * 8 + (x & 7)];
    }

    private void Publish(int offset)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < VisibleWidth; x++)
                _visible[y * VisibleWidth + x] = _pixels[y * BufferWidth + ((x + offset) & 255)];
    }
}
