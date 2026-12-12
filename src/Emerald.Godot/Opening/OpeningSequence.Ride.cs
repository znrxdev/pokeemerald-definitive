using Godot;

public partial class OpeningSequence
{
    private readonly record struct RidePose(int X, int Y, int Frame);
    private readonly record struct RideFrame(RidePose Rider, RidePose Bike, RidePose Manectric,
        RidePose Torchic, RidePose Volbeat, RidePose Flygon);

    private static readonly int[] TorchicStride = [0, 1, 2, 1];
    private static readonly int[] IntroSine = Enumerable.Range(0, 256)
        .Select(angle => (int)(256 * Math.Sin(angle * Math.PI / 128))).ToArray();
    private static readonly RideFrame[] RideFrames = BuildRideFrames();

    // Scene 2 in intro.c and intro_credits_graphics.c. Coordinates are OAM centers.
    // All motion advances on the opening clock, independent of how often Godot draws.
    private static RideFrame[] BuildRideFrames()
    {
        var frames = new RideFrame[RideDuration];
        int riderX = 272, riderY = 0, riderState = 0;
        uint presentationRandom = 0;
        int manectricX = 272, manectricY = 128, manectricDx = 0, manectricDy = 0, manectricAngle = 0;
        int torchicX = 288, torchicCarry = 0, torchicReturn = 1856;
        int flygonX = -96, flygonState = 0;
        var volbeat = new VolbeatMotion();
        for (int age = 0; age < frames.Length; age++)
        {
            int tick = ForestDuration + age;
            riderState = tick switch
            {
                1109 => 1,
                1214 => 0,
                1398 => 2,
                1576 => 3,
                1727 => 4,
                _ => riderState
            };
            riderX += riderState switch
            {
                0 => -1,
                1 when (tick & 7) == 0 => 1,
                2 when riderX <= 120 || (tick & 7) != 0 => 1,
                4 when riderX > -32 => -2,
                _ => 0
            };
            if ((tick & 7) == 0)
            {
                // Presentation-local reproduction of the wobble, isolated from campaign RNG.
                if (riderY != 0)
                    riderY = 0;
                else
                {
                    presentationRandom = unchecked(presentationRandom * 1103515245 + 24691);
                    riderY = (presentationRandom >> 16 & 3) switch
                    {
                        0 => -1,
                        1 => 1,
                        _ => 0
                    };
                }
            }

            if (tick is > 1088 and <= 1168)
                manectricX -= 2;
            if (tick == 1168)
                manectricY -= 12;
            if (tick >= 1168 && manectricX + manectricDx > -32)
            {
                int angle = (128 + manectricAngle) & 255;
                if (angle == 64)
                    manectricX -= 48;
                manectricDx = Sin(angle, angle < 64 ? 16 : 64);
                manectricDy = Sin(manectricAngle++ + 64, 12);
            }

            int torchicFrame;
            if (tick < 1224)
                torchicFrame = TorchicStride[age / 5 % 4];
            else if (tick < 1576)
            {
                if (tick > 1224)
                    torchicX -= CarryStep(ref torchicCarry, 64);
                torchicFrame = TorchicStride[(tick - 1224) / 3 % 4];
            }
            else if (tick < 1735)
            {
                if (tick > 1576)
                    torchicX += CarryStep(ref torchicCarry, 32);
                torchicFrame = TorchicStride[(tick - 1576) / 5 % 4];
            }
            else if (tick < 1815)
            {
                if (tick > 1735)
                    torchicX -= CarryStep(ref torchicCarry, 64);
                torchicFrame = TorchicStride[(tick - 1735) / 3 % 4];
            }
            else if (tick < 1856)
            {
                if (tick >= 1826 && torchicX <= 336)
                {
                    torchicX += 4;
                    if (torchicX > 336)
                        torchicReturn = tick;
                }
                torchicFrame = tick < 1819 ? 3 : tick < 1825 ? 4 : tick < torchicReturn ? 5
                    : TorchicStride[(tick - torchicReturn) / 3 % 4];
            }
            else
            {
                torchicX -= 2;
                torchicFrame = TorchicStride[(tick - torchicReturn) / 3 % 4];
            }

            if (tick == 1394)
                flygonState = 1;
            switch (flygonState)
            {
                case 1 when flygonX < 304:
                    flygonX += 8;
                    break;
                case 1:
                    flygonState = 2;
                    break;
                case 2 when flygonX > 120:
                    flygonX--;
                    break;
                case 2:
                    flygonState = 3;
                    break;
                case 3 when flygonX > -96:
                    flygonX -= 2;
                    break;
            }
            int flygonY = 60 + Sin(age * 4, 8) - Sin(Math.Min(Math.Max(age - 1, 0), 512) >> 2 & 127, 48);
            frames[age] = new(new(riderX, 100 + riderY, age / 4 % 4), new(riderX, 108 + riderY, age / 8 % 4),
                new(manectricX + manectricDx, manectricY + manectricDy, age / 4 % 4),
                new(torchicX, 110, torchicFrame), volbeat.Step(age), new(flygonX, flygonY, 0));
        }
        return frames;
    }

    private static int Sin(int angle, int amplitude) => IntroSine[angle & 255] * amplitude >> 8;

    private static int CarryStep(ref int carry, int speed)
    {
        int advance = carry + speed;
        carry = advance & 255;
        return advance >> 8;
    }

    private sealed class VolbeatMotion
    {
        private enum Motion
        {
            Hidden, Enter, Back, Down, Forward, StartFigureEight, FigureEight, Exit, Wait
        }

        private Motion _motion, _next;
        private int _x = 272, _y = 80, _dx, _dy, _wait, _xAngle, _yAngle, _loops;

        public RidePose Step(int age)
        {
            switch (_motion)
            {
                case Motion.Hidden when age == 179:
                    _motion = Motion.Enter;
                    goto case Motion.Enter;
                case Motion.Enter:
                    _x -= 4;
                    if (_x == 60)
                        Wait(20, Motion.Back);
                    break;
                case Motion.Back:
                    _x += 8;
                    _y -= 2;
                    if (_x == 124)
                        Wait(20, Motion.Down);
                    break;
                case Motion.Down:
                    _y += 4;
                    if (_y == 80)
                        Wait(10, Motion.Forward);
                    break;
                case Motion.Forward:
                    _x -= 8;
                    _y -= 2;
                    if (_x == 60)
                        Wait(10, Motion.StartFigureEight);
                    break;
                case Motion.StartFigureEight:
                    _x += 60;
                    _xAngle = 192;
                    _yAngle = 128;
                    _loops = 3;
                    _motion = Motion.FigureEight;
                    goto case Motion.FigureEight;
                case Motion.FigureEight:
                    _dx = Sin(_xAngle, 60);
                    _dy = Sin(_yAngle, 20);
                    _xAngle += 2;
                    _yAngle += 4;
                    if ((_xAngle & 255) == 64 && --_loops == 0)
                    {
                        _x += _dx;
                        _dx = 0;
                        _motion = Motion.Exit;
                    }
                    break;
                case Motion.Exit:
                    _x -= 2;
                    _dy = Sin(_yAngle, 20);
                    _yAngle += 4;
                    break;
                case Motion.Wait:
                    _dy = Sin((age + 1) * 4 + 64, 2);
                    if (--_wait == 0)
                        _motion = _next;
                    break;
            }
            return new(_x + _dx, _y + _dy, age / 2 % 2);
        }

        private void Wait(int ticks, Motion next) => (_motion, _wait, _next) = (Motion.Wait, ticks, next);
    }

    private void Ride(int tick)
    {
        int age = tick - ForestDuration;
        int scroll = Math.Min(age + 1, 1856 - ForestDuration);
        string trees = (Math.Min(tick, 1946) & 4) != 0 && age >= 16 ? "ride-trees-alt-r14" : "ride-trees";
        Tile(trees, 8 - ((scroll + 255) >> 8), 0);
        DrawSmallTrees(Math.Min(age + 1, 1856 - ForestDuration));
        Tile(trees, -((scroll + 3) >> 2), 0, sourceX: 256);
        Tile("ride-grass", -scroll * 4, 0);

        var frame = RideFrames[age];
        Sprite("ride-flygon", 1, 64, 64, frame.Flygon.X + 64, frame.Flygon.Y);
        DrawRidePose("ride-flygon", frame.Flygon, 64, 64);
        DrawRidePose("ride-volbeat", frame.Volbeat, 32, 32);
        DrawRidePose("ride-bicycle", frame.Bike, 64, 32);
        DrawRidePose(_riderMay ? "ride-may" : "ride-brendan", frame.Rider, 64, 64);
        DrawRidePose("ride-torchic", frame.Torchic, 32, 32);
        DrawRidePose("ride-manectric", frame.Manectric, 64, 64);
        Fade(Colors.White, Math.Max(1 - age / 16f, Math.Max(0, (tick - 1947 + 8) / 9) / 16f));
    }

    private void DrawSmallTrees(int tick)
    {
        var sheet = Texture("ride-small-trees-r14");
        for (int group = 2; group >= 0; group--)
        {
            int width = group == 0 ? 32 : 16;
            int speed = 8 << group;
            int start = group switch
            {
                0 => 16,
                1 => 40,
                _ => 56
            };
            for (int tree = 0; tree < 4; tree++)
            {
                int x = (start + tree * 64 + tick / speed + 32) % 288 - 32;
                DrawTextureRectRegion(sheet, new(x - width / 2, 72, width, 32), new(group * 32, 0, width, 32));
            }
        }
    }

    private void DrawRidePose(string name, RidePose pose, int width, int height) =>
        Sprite(name, pose.Frame, width, height, pose.X, pose.Y);
}
