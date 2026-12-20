using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record EasyChatChoiceView(string Owner, int Selection);

internal sealed partial class SourceSceneSpecials
{
    private const string ProfileChoice = "ScriptMultichoiceYesNoInfo002";
    private EasyChatChoiceView? _easyChatChoice;
    private int _easyChatChoiceDelay;
    private EasyChatPhraseEditor? _easyChatEditor;

    public EasyChatChoiceView? EasyChatChoice => _easyChatChoice;
    public EasyChatEditorView? EasyChatEditor => _easyChatEditor?.Snapshot;

    private bool ExecuteEasyChat(string owner, string special)
    {
        if (state.CampaignServices is not { } services || dialogue is null)
            throw new InvalidOperationException("Easy Chat requires the campaign service and field dialogue owners.");
        switch (special)
        {
            case ProfileChoice:
                if (_completedMenu is { } result && result.Owner == owner && result.Special == special)
                    return true;
                if (!dialogue.IsOpen) throw new InvalidOperationException("The source multichoice requires its field message.");
                if (_easyChatChoice is null)
                {
                    _easyChatChoice = new(owner, 0);
                    _easyChatChoiceDelay = 2;
                }
                else if (_easyChatChoice.Owner != owner)
                    throw new InvalidOperationException("The source multichoice continuation changed owners.");
                return false;
            case "EditDewfordTrend":
                if (_easyChatEditor is null)
                {
                    UpdateDailyTime?.Invoke();
                    var current = state.DailyState?.Trends[0] ??
                        throw new InvalidOperationException("The campaign has no saved trend record.");
                    _easyChatEditor = new(owner, EasyChatPurpose.DewfordTrend,
                        [current.FirstWord, current.SecondWord], EasyChatUnlocksFor(services, world.HasFlag));
                    return false;
                }
                if (_easyChatEditor.Owner != owner)
                    throw new InvalidOperationException("The trend editor changed owners.");
                if (!_easyChatEditor.Finished) return false;
                int trendResult = 0;
                if (_easyChatEditor.PhraseConfirmed)
                {
                    var words = _easyChatEditor.ConfirmedPhrase;
                    var daily = state.DailyState!;
                    bool duplicate = daily.Trends.Any(row => row.FirstWord == words[0] && row.SecondWord == words[1]);
                    var random = state.Random;
                    var proposal = daily.ProposeTrend(words[0], words[1],
                        !world.HasFlag("FLAG_SYS_CHANGED_DEWFORD_TREND") && !world.HasFlag("FLAG_SYS_MIX_RECORD"), ref random);
                    if (!duplicate)
                    {
                        state.DailyState = proposal.State;
                        state.Random = random;
                        world.SetFlag("FLAG_SYS_CHANGED_DEWFORD_TREND");
                    }
                    trendResult = proposal.Accepted ? 1 : 2;
                }
                _completedMenu = (owner, special, trendResult);
                _easyChatEditor = null;
                return true;
            case "ShowEasyChatScreen":
                int purpose = world.GetVar("VAR_0x8004");
                bool questionnaire = purpose == QuestionnaireRules.Purpose;
                if (purpose != 0 && !questionnaire)
                    throw new NotSupportedException("Unreviewed field Easy Chat purpose.");
                if (_easyChatEditor is null)
                {
                    var initial = questionnaire
                        ? services.Questionnaire?.Words() ?? Enumerable.Repeat(EasyChatCatalog.EmptyWord,4).ToArray()
                        : services.EasyChatProfile?.Words() ??
                        (world.HasFlag(EasyChatProfile.ProfileFlag)
                            ? Enumerable.Repeat(EasyChatCatalog.EmptyWord, 4).ToArray()
                            : EasyChatCatalog.Original.DefaultProfile.ToArray());
                    _easyChatEditor = new(owner, questionnaire ? EasyChatPurpose.Questionnaire : EasyChatPurpose.Profile,
                        initial, EasyChatUnlocksFor(services, world.HasFlag));
                    return false;
                }
                if (_easyChatEditor.Owner != owner)
                    throw new InvalidOperationException("The Easy Chat continuation changed owners.");
                if (!_easyChatEditor.Finished) return false;
                if (questionnaire)
                {
                    if (_easyChatEditor.PhraseConfirmed)
                        services.Questionnaire = QuestionnaireAnswer.FromPhrase(_easyChatEditor.ConfirmedPhrase);
                    // Native SetSpecialEasyChatResult resets the type to 0 and
                    // returns 2 for the exact four-word Mystery Gift password.
                    // Cancelling does not invoke that callback (type stays 20).
                    if (_easyChatEditor.PhraseConfirmed)
                        world.SetVar("VAR_0x8004", _easyChatEditor.ConfirmedPhrase.SequenceEqual(
                            QuestionnaireRules.MysteryGiftPhrase) ? 2 : 0);
                }
                else if (_easyChatEditor.Result == 1)
                {
                    var profile = EasyChatProfile.FromPhrase(_easyChatEditor.ConfirmedPhrase);
                    world.SetFlag(EasyChatProfile.ProfileFlag);
                    services.EasyChatProfile = profile;
                }
                _completedMenu = (owner, special, _easyChatEditor.Result!.Value);
                _easyChatEditor = null;
                return true;
            case "ShowEasyChatProfile":
                if (world.GetVar("VAR_0x8004") != 0 || services.EasyChatProfile is not { } saved)
                    throw new InvalidOperationException("The source profile printer requires a confirmed phrase.");
                const string source = "src/easy_chat.c";
                string text = EasyChatDisplayText.Profile(saved);
                dialogue.ShowAutomatically(new(1, "EasyChatPlayerProfile002", source, 5331,
                    EasyChatCatalog.Original.SourceHashes[source], text, text, []));
                return true;
            default:
                throw new NotSupportedException("Unreviewed Easy Chat special: " + special);
        }
    }

    internal static EasyChatUnlocks EasyChatUnlocksFor(CampaignServicesStateOwner services, Func<string, bool>? hasFlag)
    {
        if (hasFlag?.Invoke("FLAG_UNLOCKED_TRENDY_SAYINGS") == true)
            throw new NotSupportedException("The native trendy saying bitfield has no represented campaign owner.");
        var seen = services.Acquisition?.Pokedex?.Seen.Select(id =>
                PokedexCatalog.Original.TrySpecies(id, out var entry) ? entry.NationalNumber : 0)
            .Where(number => number != 0).ToHashSet() ?? [];
        // Campaign 002 has no producer for the saved National Dex magic.
        return new(seen, GameClear: hasFlag?.Invoke("FLAG_SYS_GAME_CLEAR") == true);
    }

    public bool HandleEasyChat(string owner, CampaignMenuCommand command, bool pressed)
    {
        if (_easyChatEditor is { } editor && editor.Owner == owner)
        {
            if (!editor.Input(command, pressed)) return false;
            sounds.Play(owner, "SE_SELECT");
            return true;
        }
        if (_easyChatChoice is not { } choice || choice.Owner != owner || !pressed || _easyChatChoiceDelay > 0)
            return false;
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            int next = Math.Clamp(choice.Selection + (command == CampaignMenuCommand.Up ? -1 : 1), 0, 2);
            if (next == choice.Selection) return false;
            _easyChatChoice = choice with { Selection = next };
        }
        else if (command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
        {
            _completedMenu = (owner, ProfileChoice, command == CampaignMenuCommand.Confirm ? choice.Selection : 127);
            _easyChatChoice = null;
        }
        else return false;
        sounds.Play(owner, "SE_SELECT");
        return true;
    }

    private void TickEasyChat()
    {
        if (_easyChatChoiceDelay > 0) _easyChatChoiceDelay--;
        if (_easyChatEditor is { } editor && editor.Tick()) sounds.Play(editor.Owner, "SE_SELECT");
    }

    private void CancelEasyChat(string owner)
    {
        if (_easyChatChoice?.Owner == owner) _easyChatChoice = null;
        if (_easyChatEditor?.Owner == owner) _easyChatEditor = null;
    }
}

public static class EasyChatDisplayText
{
    public static string Word(ushort id, bool showEmpty = false)
    {
        if (id == EasyChatCatalog.EmptyWord) return showEmpty ? "------------" : "";
        if (!EasyChatCatalog.Original.Words.TryGetValue(id, out var word)) return "???";
        return word.Text.Replace("{PK}", "\uE053", StringComparison.Ordinal)
            .Replace("{POKEBLOCK}", "\uE055\uE056\uE057\uE058\uE059", StringComparison.Ordinal);
    }

    public static string Profile(EasyChatProfile profile)
    {
        static string Line(ushort first, ushort second)
        {
            string left = Word(first);
            return (left.Length == 0 ? left : left + " ") + Word(second);
        }
        return Line(profile.First, profile.Second) + "\n" + Line(profile.Third, profile.Fourth);
    }
}

public sealed partial class WorldEventSession
{
    public EasyChatChoiceView? EasyChatChoice => _specials?.EasyChatChoice;
    public EasyChatEditorView? EasyChatEditor => _specials?.EasyChatEditor;

    public bool HandleEasyChat(string execution, CampaignMenuCommand command, bool pressed) =>
        IsActive && _executor?.ExecutionId == execution &&
        _specials?.HandleEasyChat(execution, command, pressed) == true;
}
