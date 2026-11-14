namespace Emerald.Application;

/// <summary>OBJ rotation at unit scale using the original BIOS Q14 table.</summary>
internal static class SourceObjRotation002
{
    // One quadrant of sineTable in src/platform/bios.c. The other quadrants
    // are symmetric. The callback sine table in CaptureVisual006 is Q8.
    private static readonly short[] QuarterSine =
    [
        0x0000, 0x0192, 0x0323, 0x04B5, 0x0645, 0x07D5, 0x0964, 0x0AF1,
        0x0C7C, 0x0E05, 0x0F8C, 0x1111, 0x1294, 0x1413, 0x158F, 0x1708,
        0x187D, 0x19EF, 0x1B5D, 0x1CC6, 0x1E2B, 0x1F8B, 0x20E7, 0x223D,
        0x238E, 0x24DA, 0x261F, 0x275F, 0x2899, 0x29CD, 0x2AFA, 0x2C21,
        0x2D41, 0x2E5A, 0x2F6B, 0x3076, 0x3179, 0x3274, 0x3367, 0x3453,
        0x3536, 0x3612, 0x36E5, 0x37AF, 0x3871, 0x392A, 0x39DA, 0x3A82,
        0x3B20, 0x3BB6, 0x3C42, 0x3CC5, 0x3D3E, 0x3DAE, 0x3E14, 0x3E71,
        0x3EC5, 0x3F0E, 0x3F4E, 0x3F84, 0x3FB1, 0x3FD3, 0x3FEC, 0x3FFB,
        0x4000
    ];

    private static int Sine(int theta)
    {
        int halfTurn = theta & 127;
        int magnitude = QuarterSine[halfTurn <= 64 ? halfTurn : 128 - halfTurn];
        return (theta & 128) == 0 ? magnitude : -magnitude;
    }

    internal static SourceAffinePose002 At(int x, int y, int rotation)
    {
        // ObjAffineSet reads rotation as u16, then uses its upper eight bits.
        int theta = (rotation >> 8) & 255;
        int diagonal = Sine(theta + 64) >> 6;
        int cross = Sine(theta) >> 6;
        return new(x, y, diagonal, diagonal, true) { PB = -cross, PC = cross };
    }
}
