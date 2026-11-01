namespace Emerald.Core;

/// <summary>Expansion's SFC32 stream (STREAM1), kept byte-for-byte modulo uint.</summary>
public struct Sfc32Random
{
    private uint _a, _b, _c, _counter, _stream;
    public Sfc32Random(uint seed, uint stream = 1) { _a = 0; _b = 0; _c = seed; _counter = stream; _stream = stream; for (var i = 0; i < 16; i++) Next32(); }
    public uint Next32()
    {
        var result = unchecked(_a + _b + _counter);
        _counter = unchecked(_counter + _stream);
        _a = _b ^ (_b >> 9);
        _b = unchecked(_c * 9);
        _c = unchecked(result + BitOperations.RotateLeft(_c, 21));
        return result;
    }
    public ushort Next16() => (ushort)(Next32() >> 16);
    public readonly (uint A, uint B, uint C, uint Counter) State => (_a, _b, _c, _counter);
    public void Restore((uint A, uint B, uint C, uint Counter) state) { _a = state.A; _b = state.B; _c = state.C; _counter = state.Counter; }
}
