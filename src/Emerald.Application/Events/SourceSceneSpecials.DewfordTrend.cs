using Emerald.Core;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    internal Action? UpdateDailyTime { get; set; }

    private static bool IsDewfordTrendSpecial(string special) => special is
        "DoTimeBasedEvents" or "BufferTrendyPhraseString" or "BufferDeepLinkPhrase" or
        "IsTrendyPhraseBoring" or "GetDewfordHallPaintingNameIndex";

    private bool ExecuteDewfordTrend(string special)
    {
        if (special == "DoTimeBasedEvents")
        {
            UpdateDailyTime?.Invoke();
            return true;
        }

        var trends = state.DailyState?.Trends ?? throw new InvalidOperationException("The campaign has no saved trend record.");
        var first = trends[0];
        switch (special)
        {
            case "BufferTrendyPhraseString":
                int index = world.GetVar("VAR_0x8004");
                if (index < 0 || index >= trends.Count)
                    throw new InvalidOperationException("Invalid campaign trend index.");
                var trend = trends[index];
                world.SetTextVariable("STR_VAR_1", EasyChatDisplayText.Word(trend.FirstWord) + " " +
                    EasyChatDisplayText.Word(trend.SecondWord));
                break;
            case "BufferDeepLinkPhrase":
                var random = state.Random;
                int groupId = (random.Next16() & 1) != 0 ? 13 : 12;
                var words = EasyChatCatalog.Original.Groups.Single(group => group.Id == groupId).Order;
                ushort word = words.Order().ElementAt(random.Next16() % words.Count);
                world.SetTextVariable("STR_VAR_2", EasyChatDisplayText.Word(word));
                state.Random = random;
                break;
            case "IsTrendyPhraseBoring":
                var second = trends[1];
                bool boring = first.Trendiness - second.Trendiness <= 1 && !first.Gaining && second.Gaining;
                world.SetVar("VAR_RESULT", boring ? 1 : 0);
                break;
            case "GetDewfordHallPaintingNameIndex":
                world.SetVar("VAR_RESULT", (first.FirstWord + first.SecondWord) & 7);
                break;
        }
        return true;
    }
}
