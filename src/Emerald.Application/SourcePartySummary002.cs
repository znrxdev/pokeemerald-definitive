using Emerald.Core;

namespace Emerald.Application;

public sealed record TrainerPartySummary002(IReadOnlyList<int> Player, IReadOnlyList<int> Opponent);
public sealed record PartySummaryView002(bool Player, int Tick, int? ExitTick, IReadOnlyList<int> Icons);
public readonly record struct PartySummaryBall002(int X, int Y, int Tile, bool Visible, string? Sound);
public sealed record PartySummaryFrame002(int BarX, int BarY, int Blend, bool Exiting,
    IReadOnlyList<PartySummaryBall002> Balls);

/// <summary>Original singles party-summary callbacks and slot ordering.
/// These values belong to presentation and never change party or RNG.</summary>
public static class SourcePartySummary002
{
    public const int EntranceTicks = 120;
    public const int SetupTicks = 4;
    public const int ExitTicks = 35;

    public static IReadOnlyList<int> Icons(PartyState party, bool player)
    {
        var members = party.Slots.Where(mon => mon is not null && mon.Origin005?.IsEgg != true)
            .Select(mon => mon!.CurrentHp == 0 ? 3 : mon.Status.Condition != PrimaryStatusCondition.None ? 2 : 0)
            .ToList();
        members.AddRange(Enumerable.Repeat(1, PartyState.MaxPartySize - members.Count));
        if (!player) members.Reverse();
        return members.AsReadOnly();
    }

    public static PartySummaryFrame002 At(PartySummaryView002 view)
    {
        if (view.Tick < 0 || view.ExitTick < 0 || view.Icons.Count != 6 || view.Icons.Any(tile => tile is < 0 or > 3))
            throw new ArgumentOutOfRangeException(nameof(view));
        int startDelay = view.Player ? 0 : 2;
        int age = (view.ExitTick is { } leaving ? view.Tick - leaving - 1 : view.Tick) - startDelay;
        int barOffset = Math.Max(0, 100 - Math.Clamp(age + 1,0,20) * 5) * (view.Player ? 1 : -1);
        int blend = 16;
        bool visible = age >= 0;
        bool exiting = view.ExitTick is not null;
        if (view.ExitTick is { } exit)
        {
            blend = Math.Max(0, 16 - (exit + 1) / 2);
            barOffset += Math.Min(exit + 1,32) * (view.Player ? -2 : 2);
            visible &= exit < 32;
        }
        var balls = new PartySummaryBall002[6];
        for (int i = 0; i < balls.Length; i++)
        {
            int delay = (view.Player ? i : 6 - i) * 7 + 10;
            int moves = Math.Max(0, age - delay + 1);
            int offset = Math.Max(0, 120 - Travel(Math.Min(moves,9))) * (view.Player ? 1 : -1);
            int exitDelay = (view.Player ? i : 5 - i) * 7;
            if (view.ExitTick is { } exitTick)
            {
                int frames=Math.Max(0,Math.Min(exitTick+1,32)-exitDelay);
                int start=(view.Player?160+10*i:30+10*i)+offset;
                int direction=view.Player?-1:1;
                int step=0;
                while(step<frames)
                {
                    step++;
                    if(start+Travel(step)*direction is < -8 or >248) break;
                }
                offset+=Travel(step)*direction;
            }
            int x = (view.Player ? 160 + 10 * i : 30 + 10 * i) + offset;
            bool entered = moves == 9;
            balls[i] = new(x, view.Player ? 92 : 36, view.Icons[i],
                visible && x is >= -8 and <= 248,
                !exiting && entered ? view.Icons[i] == 1 ? "SE_BALL_TRAY_EXIT" : "SE_BALL_TRAY_BALL" : null);
        }
        return new((view.Player ? 136 : 8) + barOffset, view.Player ? 96 : 40,
            visible ? blend : 0, exiting, Array.AsReadOnly(balls));
    }

    private static int Travel(int frames)
    {
        // Each callback adds 56, discards its low nibble, then uses >>4.
        // Thus each step adds floor((48*n+8)/16), retaining the 8 remainder.
        return checked(frames * (3 * frames + 3) / 2);
    }

    public static (int PlayerX, int OpponentX) TrainerCenters(int tick)
    {
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
        int offset = Math.Max(0, 240 - 2 * (tick + 1));
        return (80 + offset, 176 - offset);
    }
}
