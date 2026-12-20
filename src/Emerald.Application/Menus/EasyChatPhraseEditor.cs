using Emerald.Core;

namespace Emerald.Application;

public enum EasyChatPurpose { Profile, Mail, Questionnaire, DewfordTrend }
public enum EasyChatPage { Phrase, Footer, Keyboard, Words, ExitPrompt, DeleteAllPrompt, ConfirmPrompt }
public enum EasyChatMotion
{
    None, FadeIn, FadeOut, OpenKeyboard, CloseKeyboard, OpenWords, WordsToKeyboard,
    WordsToPhrase, SwitchKeyboard, ScrollRow, ScrollPage, Prompt
}

public sealed record EasyChatEditorView(string Owner, EasyChatPurpose Purpose, EasyChatPage Page,
    IReadOnlyList<ushort> Draft, int PhraseColumn, int PhraseRow, bool Alphabet,
    IReadOnlyList<string> Groups, IReadOnlyList<EasyChatWord> Words,
    int Column, int Row, int KeyboardScroll, int WordScroll, int PreviousScroll, bool Yes,
    EasyChatMotion Motion, int MotionTick, int MotionDuration, long Revision, long Tick);

/// <summary>The source Easy Chat input contract shared by four-word profiles
/// and nine-word mail. The draft and animation clock never own saves or RNG.</summary>
internal sealed class EasyChatPhraseEditor
{
    private static readonly int[][] LetterRows = [[1, 2, 3, 4, 5, 6, 0], [7, 8, 9, 10, 11, 12],
        [13, 14, 15, 16, 17, 18, 19], [20, 21, 22, 23, 24, 25, 26]];
    private const int VisibleRows = 4;
    private readonly EasyChatCatalog _catalog;
    private readonly EasyChatUnlocks _unlocks;
    private readonly IReadOnlyList<EasyChatGroup> _groups;
    private readonly IReadOnlyList<string> _groupNames;
    private readonly ushort[] _initial, _draft;
    private IReadOnlyList<EasyChatWord> _words = [];
    private readonly int _phraseRows;
    private int _phraseColumn, _phraseRow, _keyboardColumn, _keyboardRow, _keyboardScroll;
    private int _wordColumn, _wordRow, _wordScroll, _previousScroll;
    private bool _alphabet, _yes;
    private EasyChatPage _page, _beforePrompt;
    private EasyChatMotion _motion;
    private int _motionTick, _motionDuration;
    private CampaignMenuCommand? _held;
    private int _repeatDelay;
    private long _revision, _tick;

    public EasyChatPhraseEditor(string owner, EasyChatPurpose purpose, IReadOnlyList<ushort> initial,
        EasyChatUnlocks unlocks, EasyChatCatalog? catalog = null)
    {
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("A source screen needs a continuation owner.", nameof(owner));
        Owner = owner;
        Purpose = purpose;
        _phraseRows = purpose switch
        {
            EasyChatPurpose.DewfordTrend => 1,
            EasyChatPurpose.Profile or EasyChatPurpose.Questionnaire => 2,
            EasyChatPurpose.Mail => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        };
        if (initial.Count != (_phraseRows == 5 ? 9 : _phraseRows * 2)) throw new ArgumentException("Unexpected source phrase length.", nameof(initial));
        _initial = initial.ToArray();
        _draft = initial.ToArray();
        _catalog = catalog ?? EasyChatCatalog.Original;
        _unlocks = unlocks;
        _groups = _catalog.AvailableGroups(unlocks);
        _groupNames = _groups.Select(group => group.Name).ToArray();
        Animate(EasyChatMotion.FadeIn, 16);
    }

    public string Owner { get; }
    public EasyChatPurpose Purpose { get; }
    public int? Result { get; private set; }
    public bool PhraseConfirmed { get; private set; }
    public bool Finished => Result.HasValue && _motion == EasyChatMotion.None;
    public IReadOnlyList<ushort> ConfirmedPhrase => PhraseConfirmed
        ? Array.AsReadOnly(_draft.ToArray()) : throw new InvalidOperationException("No confirmed phrase.");
    public EasyChatEditorView Snapshot => new(Owner, Purpose, _page, Array.AsReadOnly(_draft.ToArray()),
        _phraseColumn, _phraseRow, _alphabet, _groupNames, _words,
        _page == EasyChatPage.Words ? _wordColumn : _keyboardColumn,
        _page == EasyChatPage.Words ? _wordRow : _keyboardRow,
        _keyboardScroll, _wordScroll,
        _previousScroll, _yes, _motion, _motionTick, _motionDuration, _revision, _tick);

    public bool Tick()
    {
        _tick++;
        if (_motion != EasyChatMotion.None && ++_motionTick == _motionDuration)
        {
            _motion = EasyChatMotion.None;
            _motionTick = _motionDuration = 0;
            _revision++;
        }
        if (_held is not { } held || --_repeatDelay > 0) return false;
        _repeatDelay = 5;
        return _page is EasyChatPage.Keyboard or EasyChatPage.Words && Press(held);
    }

    public bool Input(CampaignMenuCommand command, bool pressed)
    {
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or
            CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {
            if (!pressed)
            {
                if (_held == command) _held = null;
                return false;
            }
            _held = command;
            _repeatDelay = 40;
        }
        return pressed && Press(command);
    }

    private bool Press(CampaignMenuCommand command)
    {
        if (_motion != EasyChatMotion.None || Result.HasValue) return false;
        bool changed = _page switch
        {
            EasyChatPage.Phrase or EasyChatPage.Footer => Main(command),
            EasyChatPage.Keyboard => Keyboard(command),
            EasyChatPage.Words => WordList(command),
            _ => Prompt(command)
        };
        if (changed) _revision++;
        return changed;
    }

    private bool Main(CampaignMenuCommand command)
    {
        switch (command)
        {
            case CampaignMenuCommand.Confirm when _page == EasyChatPage.Phrase:
                _keyboardColumn = _keyboardRow = _keyboardScroll = 0;
                _page = EasyChatPage.Keyboard;
                Animate(EasyChatMotion.OpenKeyboard, 29);
                return true;
            case CampaignMenuCommand.Confirm when _phraseColumn == 0:
                OpenPrompt(EasyChatPage.DeleteAllPrompt, false);
                return true;
            case CampaignMenuCommand.Cancel:
            case CampaignMenuCommand.Confirm when _phraseColumn == 1:
                OpenPrompt(EasyChatPage.ExitPrompt, false);
                return true;
            case CampaignMenuCommand.Start:
            case CampaignMenuCommand.Confirm:
                bool publish = Purpose == EasyChatPurpose.Questionnaire ||
                    _draft.Any(word => word != EasyChatCatalog.EmptyWord) && !_draft.SequenceEqual(_initial);
                if (Purpose == EasyChatPurpose.DewfordTrend)
                    publish = _draft.All(word => word != EasyChatCatalog.EmptyWord) && !_draft.SequenceEqual(_initial);
                OpenPrompt(publish ? EasyChatPage.ConfirmPrompt : EasyChatPage.ExitPrompt, publish);
                return true;
            case CampaignMenuCommand.Up:
                _phraseRow = (_phraseRow + _phraseRows) % (_phraseRows + 1);
                break;
            case CampaignMenuCommand.Down:
                _phraseRow = (_phraseRow + 1) % (_phraseRows + 1);
                break;
            case CampaignMenuCommand.Left:
            case CampaignMenuCommand.Right:
                int columns = _page == EasyChatPage.Footer ? 3 : 2;
                _phraseColumn = (_phraseColumn + columns + (command == CampaignMenuCommand.Left ? -1 : 1)) % columns;
                break;
            default: return false;
        }
        _page = _phraseRow == _phraseRows ? EasyChatPage.Footer : EasyChatPage.Phrase;
        if (_page == EasyChatPage.Phrase)
            _phraseColumn = Math.Min(_phraseColumn, _phraseRow * 2 + 1 < _draft.Length ? 1 : 0);
        return true;
    }

    private bool Keyboard(CampaignMenuCommand command)
    {
        switch (command)
        {
            case CampaignMenuCommand.Select:
                SwitchKeyboard();
                return true;
            case CampaignMenuCommand.Cancel:
                CloseKeyboard();
                return true;
            case CampaignMenuCommand.Confirm when _keyboardColumn == -1:
                switch (_keyboardRow)
                {
                    case 0: SwitchKeyboard(); break;
                    case 1: _draft[_phraseRow * 2 + _phraseColumn] = EasyChatCatalog.EmptyWord; break;
                    case 2: CloseKeyboard(); break;
                }
                return true;
            case CampaignMenuCommand.Confirm:
                var words = _alphabet
                    ? _catalog.WordsByLetter(LetterRows[_keyboardRow][_keyboardColumn], _unlocks)
                    : _catalog.WordsInGroup(_groups[(_keyboardRow + _keyboardScroll) * 2 + _keyboardColumn].Id, _unlocks);
                if (words.Count == 0) return false;
                _words = words;
                _wordColumn = _wordRow = _wordScroll = 0;
                _page = EasyChatPage.Words;
                Animate(EasyChatMotion.OpenWords, 24);
                return true;
            default: return MoveKeyboard(command);
        }
    }

    private bool MoveKeyboard(CampaignMenuCommand command)
    {
        var before = (_keyboardColumn, _keyboardRow, _keyboardScroll);
        if (_keyboardColumn < 0)
        {
            switch (command)
            {
                case CampaignMenuCommand.Up: _keyboardRow = (_keyboardRow + 2) % 3; break;
                case CampaignMenuCommand.Down: _keyboardRow = (_keyboardRow + 1) % 3; break;
                case CampaignMenuCommand.Left: _keyboardRow++; _keyboardColumn = LastKeyboardColumn(); break;
                case CampaignMenuCommand.Right: _keyboardRow++; _keyboardColumn = 0; break;
                default: return false;
            }
        }
        else switch (command)
        {
            case CampaignMenuCommand.Up or CampaignMenuCommand.Down:
                int delta = command == CampaignMenuCommand.Up ? -1 : 1;
                if (_alphabet) _keyboardRow = (_keyboardRow + VisibleRows + delta) % VisibleRows;
                else
                {
                    int target = _keyboardScroll + _keyboardRow + delta;
                    if (target < 0 || target > (_groups.Count - 1) / 2) return false;
                    if (_keyboardRow + delta is < 0 or >= VisibleRows) _keyboardScroll += delta;
                    else _keyboardRow += delta;
                }
                _keyboardColumn = Math.Min(_keyboardColumn, LastKeyboardColumn());
                break;
            case CampaignMenuCommand.Left or CampaignMenuCommand.Right:
                _keyboardColumn += command == CampaignMenuCommand.Left ? -1 : 1;
                if (_keyboardColumn < 0 || _keyboardColumn > LastKeyboardColumn())
                {
                    _keyboardColumn = -1;
                    _keyboardRow = Math.Max(0, _keyboardRow - 1);
                }
                break;
            default: return false;
        }
        if (_keyboardScroll != before.Item3) Scroll(before.Item3, _keyboardScroll, false);
        return before != (_keyboardColumn, _keyboardRow, _keyboardScroll);
    }

    private int LastKeyboardColumn() => _alphabet ? LetterRows[_keyboardRow].Length - 1
        : Math.Clamp(_groups.Count - (_keyboardScroll + _keyboardRow) * 2 - 1, 0, 1);

    private bool WordList(CampaignMenuCommand command)
    {
        int lastRow = (_words.Count - 1) / 2, priorScroll = _wordScroll;
        var before = (_wordColumn, _wordRow, _wordScroll);
        switch (command)
        {
            case CampaignMenuCommand.Confirm:
                _draft[_phraseRow * 2 + _phraseColumn] = _words[(_wordRow + _wordScroll) * 2 + _wordColumn].Id;
                _page = EasyChatPage.Phrase;
                Animate(EasyChatMotion.WordsToPhrase, 20);
                return true;
            case CampaignMenuCommand.Cancel:
                _page = EasyChatPage.Keyboard;
                Animate(EasyChatMotion.WordsToKeyboard, 27);
                return true;
            case CampaignMenuCommand.Up or CampaignMenuCommand.Down:
                int delta = command == CampaignMenuCommand.Up ? -1 : 1;
                int target = _wordScroll + _wordRow + delta;
                if (target < 0 || target > lastRow) return false;
                if (_wordRow + delta is < 0 or >= VisibleRows) _wordScroll += delta;
                else _wordRow += delta;
                break;
            case CampaignMenuCommand.Left or CampaignMenuCommand.Right:
                _wordColumn ^= 1;
                break;
            case CampaignMenuCommand.Start:
                _wordScroll = Math.Max(0, _wordScroll - VisibleRows);
                break;
            case CampaignMenuCommand.Select:
                _wordScroll = Math.Min(Math.Max(0, lastRow - VisibleRows + 1), _wordScroll + VisibleRows);
                break;
            default: return false;
        }
        if ((_wordRow + _wordScroll) * 2 + _wordColumn >= _words.Count) _wordColumn = 0;
        if (_wordScroll != priorScroll)
            Scroll(priorScroll, _wordScroll, command is CampaignMenuCommand.Start or CampaignMenuCommand.Select);
        return before != (_wordColumn, _wordRow, _wordScroll);
    }

    private void Scroll(int oldScroll, int nextScroll, bool page)
    {
        _previousScroll = oldScroll;
        Animate(page ? EasyChatMotion.ScrollPage : EasyChatMotion.ScrollRow,
            Math.Abs(nextScroll - oldScroll) * (page ? 2 : 4));
    }

    private void CloseKeyboard()
    {
        _page = EasyChatPage.Phrase;
        Animate(EasyChatMotion.CloseKeyboard, 24);
    }

    private void SwitchKeyboard()
    {
        _alphabet = !_alphabet;
        _keyboardColumn = _keyboardRow = _keyboardScroll = 0;
        Animate(EasyChatMotion.SwitchKeyboard, 12);
    }

    private void OpenPrompt(EasyChatPage target, bool yes)
    {
        _beforePrompt = _page;
        _page = target;
        _yes = yes;
        Animate(EasyChatMotion.Prompt, 2);
    }

    private bool Prompt(CampaignMenuCommand command)
    {
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            bool yes = command == CampaignMenuCommand.Up;
            if (_yes == yes) return false;
            _yes = yes;
            return true;
        }
        if (command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return false;
        if (command == CampaignMenuCommand.Cancel || !_yes)
        {
            _page = _beforePrompt;
            Animate(EasyChatMotion.Prompt, 2);
            return true;
        }
        if (_page == EasyChatPage.DeleteAllPrompt)
        {
            Array.Fill(_draft, EasyChatCatalog.EmptyWord);
            _page = EasyChatPage.Footer;
            Animate(EasyChatMotion.Prompt, 2);
            return true;
        }
        PhraseConfirmed = _page == EasyChatPage.ConfirmPrompt;
        Result = PhraseConfirmed && (Purpose != EasyChatPurpose.Questionnaire || !_draft.SequenceEqual(_initial)) ? 1 : 0;
        Animate(EasyChatMotion.FadeOut, 16);
        return true;
    }

    private void Animate(EasyChatMotion motion, int ticks)
    {
        _motion = motion;
        _motionTick = 0;
        _motionDuration = ticks;
    }
}
