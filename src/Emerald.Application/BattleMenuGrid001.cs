namespace Emerald.Application;

/// <summary>The source move/action cursor is a bounded two-column grid.
/// Empty positions do not wrap to another row; PP or move legality is checked on confirmation.</summary>
public static class BattleMenuGrid001
{
    public static int Navigate(int selected, int count, CampaignBattleCommand command)
    {
        if (count is < 1 or > 4 || selected < 0 || selected >= count)
            throw new ArgumentOutOfRangeException(nameof(selected));
        int candidate = command switch
        {
            CampaignBattleCommand.Left when (selected & 1) != 0 => selected ^ 1,
            CampaignBattleCommand.Right when (selected & 1) == 0 => selected ^ 1,
            CampaignBattleCommand.Up when (selected & 2) != 0 => selected ^ 2,
            CampaignBattleCommand.Down when (selected & 2) == 0 => selected ^ 2,
            _ => selected
        };
        return candidate < count ? candidate : selected;
    }

    // Directed test controllers use the same spatial controls a player sees.
    // This chooses an input, never an action result or battle mutation.
    public static CampaignBattleCommand Toward(int selected, int desired)
    {
        if (selected is < 0 or > 3 || desired is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(desired));
        // In a three-move list, the lower right cell is empty. Go via the
        // upper left cell when moving diagonally from slot 2 to slot 1.
        if (selected == 2 && desired == 1)
            return CampaignBattleCommand.Up;
        if ((selected & 1) != (desired & 1))
            return (desired & 1) == 0 ? CampaignBattleCommand.Left : CampaignBattleCommand.Right;
        if ((selected & 2) != (desired & 2))
            return (desired & 2) == 0 ? CampaignBattleCommand.Up : CampaignBattleCommand.Down;
        return CampaignBattleCommand.Confirm;
    }
}
