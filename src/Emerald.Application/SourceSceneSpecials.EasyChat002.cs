using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record EasyChatChoiceView002(string Owner, int Selection);

internal sealed partial class SourceSceneSpecials
{
    private const string ProfileChoice002 = "ScriptMultichoiceYesNoInfo002";
    private EasyChatChoiceView002? _easyChatChoice002;
    private int _easyChatChoiceDelay002;
    private EasyChatPhraseEditor002? _easyChatEditor002;

    public EasyChatChoiceView002? EasyChatChoice002 => _easyChatChoice002;
    public EasyChatEditorView002? EasyChatEditor002 => _easyChatEditor002?.Snapshot;

    private bool ExecuteEasyChat002(string owner, string special)
    {
        if (state.CampaignServices005 is not { } services || dialogue is null)
            throw new InvalidOperationException("Easy Chat requires the campaign service and field dialogue owners.");
        switch (special)
        {
            case ProfileChoice002:
                if (_completedMenu005 is { } result && result.Owner == owner && result.Special == special)
                    return true;
                if (!dialogue.IsOpen) throw new InvalidOperationException("The source multichoice requires its field message.");
                if (_easyChatChoice002 is null)
                {
                    _easyChatChoice002 = new(owner, 0);
                    _easyChatChoiceDelay002 = 2;
                }
                else if (_easyChatChoice002.Owner != owner)
                    throw new InvalidOperationException("The source multichoice continuation changed owners.");
                return false;
            case "ShowEasyChatScreen":
                int purpose = world.GetVar("VAR_0x8004");
                bool questionnaire = purpose == SourceQuestionnaireRules002.Purpose;
                if (purpose != 0 && !questionnaire)
                    throw new NotSupportedException("Unreviewed field Easy Chat purpose.");
                if (_easyChatEditor002 is null)
                {
                    var initial = questionnaire
                        ? services.Questionnaire002?.Words() ?? Enumerable.Repeat(SourceEasyChatCatalog002.EmptyWord,4).ToArray()
                        : services.EasyChatProfile002?.Words() ??
                        (world.HasFlag(CampaignEasyChatSaveCodec002.ProfileFlag)
                            ? Enumerable.Repeat(SourceEasyChatCatalog002.EmptyWord, 4).ToArray()
                            : SourceEasyChatCatalog002.Original.DefaultProfile.ToArray());
                    _easyChatEditor002 = new(owner, questionnaire ? EasyChatPurpose002.Questionnaire : EasyChatPurpose002.Profile,
                        initial, EasyChatUnlocksFor(services, world.HasFlag));
                    return false;
                }
                if (_easyChatEditor002.Owner != owner)
                    throw new InvalidOperationException("The Easy Chat continuation changed owners.");
                if (!_easyChatEditor002.Finished) return false;
                if (questionnaire)
                {
                    if (_easyChatEditor002.PhraseConfirmed)
                        services.Questionnaire002 = QuestionnaireAnswer002.FromPhrase(_easyChatEditor002.ConfirmedPhrase);
                    // Native SetSpecialEasyChatResult resets the type to 0 and
                    // returns 2 for the exact four-word Mystery Gift password.
                    // Cancelling does not invoke that callback (type stays 20).
                    if (_easyChatEditor002.PhraseConfirmed)
                        world.SetVar("VAR_0x8004", _easyChatEditor002.ConfirmedPhrase.SequenceEqual(
                            SourceQuestionnaireRules002.MysteryGiftPhrase) ? 2 : 0);
                }
                else if (_easyChatEditor002.Result == 1)
                {
                    var profile = EasyChatProfile002.FromPhrase(_easyChatEditor002.ConfirmedPhrase);
                    world.SetFlag(CampaignEasyChatSaveCodec002.ProfileFlag);
                    services.EasyChatProfile002 = profile;
                }
                _completedMenu005 = (owner, special, _easyChatEditor002.Result!.Value);
                _easyChatEditor002 = null;
                return true;
            case "ShowEasyChatProfile":
                if (world.GetVar("VAR_0x8004") != 0 || services.EasyChatProfile002 is not { } saved)
                    throw new InvalidOperationException("The source profile printer requires a confirmed phrase.");
                const string source = "src/easy_chat.c";
                string text = EasyChatDisplayText002.Profile(saved);
                dialogue.ShowAutomatically002(new(1, "EasyChatPlayerProfile002", source, 5331,
                    SourceEasyChatCatalog002.Original.SourceHashes[source], text, text, []));
                return true;
            default:
                throw new NotSupportedException("Unreviewed Easy Chat special: " + special);
        }
    }

    internal static EasyChatUnlocks002 EasyChatUnlocksFor(CampaignServicesStateOwner005 services, Func<string, bool>? hasFlag)
    {
        if (hasFlag?.Invoke("FLAG_UNLOCKED_TRENDY_SAYINGS") == true)
            throw new NotSupportedException("The native trendy saying bitfield has no represented campaign owner.");
        var seen = services.Acquisition006?.Pokedex?.Seen.Select(id =>
                PokedexCatalog002.Original.TrySpecies(id, out var entry) ? entry.NationalNumber : 0)
            .Where(number => number != 0).ToHashSet() ?? [];
        // Campaign 002 has no producer for the saved National Dex magic.
        return new(seen, GameClear: hasFlag?.Invoke("FLAG_SYS_GAME_CLEAR") == true);
    }

    public bool HandleEasyChat002(string owner, CampaignMenuCommand001 command, bool pressed)
    {
        if (_easyChatEditor002 is { } editor && editor.Owner == owner)
        {
            if (!editor.Input(command, pressed)) return false;
            sounds.Play(owner, "SE_SELECT");
            return true;
        }
        if (_easyChatChoice002 is not { } choice || choice.Owner != owner || !pressed || _easyChatChoiceDelay002 > 0)
            return false;
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            int next = Math.Clamp(choice.Selection + (command == CampaignMenuCommand001.Up ? -1 : 1), 0, 2);
            if (next == choice.Selection) return false;
            _easyChatChoice002 = choice with { Selection = next };
        }
        else if (command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
        {
            _completedMenu005 = (owner, ProfileChoice002, command == CampaignMenuCommand001.Confirm ? choice.Selection : 127);
            _easyChatChoice002 = null;
        }
        else return false;
        sounds.Play(owner, "SE_SELECT");
        return true;
    }

    private void TickEasyChat002()
    {
        if (_easyChatChoiceDelay002 > 0) _easyChatChoiceDelay002--;
        if (_easyChatEditor002 is { } editor && editor.Tick()) sounds.Play(editor.Owner, "SE_SELECT");
    }

    private void CancelEasyChat002(string owner)
    {
        if (_easyChatChoice002?.Owner == owner) _easyChatChoice002 = null;
        if (_easyChatEditor002?.Owner == owner) _easyChatEditor002 = null;
    }
}

public static class EasyChatDisplayText002
{
    public static string Word(ushort id, bool showEmpty = false)
    {
        if (id == SourceEasyChatCatalog002.EmptyWord) return showEmpty ? "------------" : "";
        if (!SourceEasyChatCatalog002.Original.Words.TryGetValue(id, out var word)) return "???";
        return word.Text.Replace("{PK}", "\uE053", StringComparison.Ordinal)
            .Replace("{POKEBLOCK}", "\uE055\uE056\uE057\uE058\uE059", StringComparison.Ordinal);
    }

    public static string Profile(EasyChatProfile002 profile)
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
    public EasyChatChoiceView002? EasyChatChoice002 => _specials?.EasyChatChoice002;
    public EasyChatEditorView002? EasyChatEditor002 => _specials?.EasyChatEditor002;

    public bool HandleEasyChat002(string execution, CampaignMenuCommand001 command, bool pressed) =>
        IsActive && _executor?.ExecutionId == execution &&
        _specials?.HandleEasyChat002(execution, command, pressed) == true;
}
