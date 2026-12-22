namespace Emerald.Application;

public readonly record struct BattleRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Contains(BattleRect r) => r.X >= X && r.Y >= Y && r.Right <= Right && r.Bottom <= Bottom;
    public bool Intersects(BattleRect r) => X < r.Right && Right > r.X && Y < r.Bottom && Bottom > r.Y;
}
public readonly record struct BattleSpritePlacement(int DrawX, int DrawY, BattleRect Visible, int SupportX, int SupportY)
{
    public BattleRect FullInk { get; init; }
    public int HiddenBottomPixels => FullInk.Height - Visible.Height;
}

/// <summary>One presentation contract at the existing logical 240x160 resolution.
/// Back sprites intentionally continue behind the command foreground. Front sprites
/// stand on their platform. Neither treatment edits or scales original pixels.</summary>
public static class BattleLayout
{
    public const int Width = 240, Height = 160, CommandHeight = 48;
    public static BattleRect Screen => new(0, 0, Width, Height);
    public static BattleRect Commands => new(0, Height - CommandHeight, Width, CommandHeight);
    public static BattleRect ActionPrompt=>new(0,Commands.Y,122,CommandHeight);
    public static BattleRect ActionMenu=>new(120,Commands.Y,120,CommandHeight);
    public static BattleRect ActionLabel(int index)
    {
        if(index is <0 or >3)throw new ArgumentOutOfRangeException(nameof(index));
        return new(134+index%2*64,Commands.Y+8+index/2*16,index%2==0?58:36,16);
    }
    public static BattleRect OpponentHud => new(12, 14, 104, 32);
    public static BattleRect MoveLabel(int index)
    {
        if(index is <0 or >3)throw new ArgumentOutOfRangeException(nameof(index));
        return new(15+index%2*86,Commands.Y+8+index/2*16,77,16);
    }
    public static BattleRect MoveDetails => new(181,Commands.Y+8,55,32);
    // Source singles healthbox origins: (158-32,88-16), (44-32,30-16).
    public static BattleRect PlayerHud => new(126, 72, 104, 40);
    public const int HpInnerWidth = 48, ExperienceInnerWidth = 64;
    public static BattleRect PlayerArea => new(8, OpponentHud.Bottom + 2, 104, Commands.Y - OpponentHud.Bottom - 2);
    public static BattleRect OpponentArea => new(128, 4, 104, PlayerHud.Y - 8);
    public static BattleRect PlayerPlatform => new(0, 104, 128, 24);
    public static BattleRect OpponentPlatform => new(112, 49, 128, 31);
    public static (int X,int Y) CaptureRestingCenter =>
        (OpponentPlatform.X+OpponentPlatform.Width/2,OpponentPlatform.Y+OpponentPlatform.Height/2);

    public static BattleSpritePlacement Place(BattleRect ink, bool player)
    {
        if (ink.Width <= 0 || ink.Height <= 0 || ink.X < 0 || ink.Y < 0)
            throw new ArgumentException("A nonempty source-alpha bounding box is required.", nameof(ink));
        var area = player ? PlayerArea : OpponentArea;
        // A back sprite is partial artwork: its bottom is behind the foreground,
        // rather than exposed as a supposedly complete pair of feet.
        int supportX = player ? 72 : OpponentPlatform.X + OpponentPlatform.Width / 2;
        int supportY = player ? Commands.Y + 2 : OpponentPlatform.Y + OpponentPlatform.Height / 2;
        // A tall front sprite can use the lower part of the platform before reaching the HUD.
        if (!player) supportY = Math.Max(supportY, area.Y + ink.Height);
        int x = supportX - ink.Width / 2, y = supportY - ink.Height;
        var fullInk = new BattleRect(x, y, ink.Width, ink.Height);
        var visible = fullInk with { Height = Math.Min(fullInk.Bottom, Commands.Y) - y };
        if (visible.Height <= 0 || !area.Contains(visible) || visible.Intersects(Commands)
            || visible.Intersects(player ? PlayerHud : OpponentHud))
            throw new NotSupportedException("Battler exceeds the reviewed safe area; only the intentional back-sprite foreground occlusion is supported.");
        return new(x - ink.X, y - ink.Y, visible, supportX, supportY) { FullInk = fullInk };
    }

    // Geometry only: never writes HP or infers combat state.
    public static int HpFill(ushort hp, ushort maximum, int innerWidth)
    {
        if (innerWidth < 0 || hp > maximum) throw new ArgumentOutOfRangeException(nameof(hp));
        return maximum == 0 || hp == 0 || innerWidth == 0 ? 0 : Math.Max(1,(int)((uint)hp * (uint)innerWidth / maximum));
    }

    public static int ExperienceFill(BattleExperienceView? experience, int innerWidth)
    {
        if(innerWidth < 0)throw new ArgumentOutOfRangeException(nameof(innerWidth));
        if(experience is null || experience.AtLevelCap || innerWidth == 0)return 0;
        if(experience.NextLevelStart <= experience.LevelStart)throw new ArgumentException("Invalid experience interval.",nameof(experience));
        uint progress=experience.Total <= experience.LevelStart?0:Math.Min(experience.Total-experience.LevelStart,experience.NextLevelStart-experience.LevelStart);
        return progress==0?0:Math.Max(1,(int)((ulong)progress*(uint)innerWidth/(experience.NextLevelStart-experience.LevelStart)));
    }

    public static string Fit(string text, int maximumWidth, Func<string, int> measure)
    {
        if (measure(text) <= maximumWidth) return text;
        const string suffix = "...";
        if (measure(suffix) > maximumWidth) return "";
        int count = text.Length;
        while (count > 0 && measure(text[..count] + suffix) > maximumWidth) count--;
        return text[..count] + suffix;
    }
}
