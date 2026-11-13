using Emerald.Core;

namespace Emerald.Application;

public enum EasyChatPurpose002 { Profile, Mail, Questionnaire }
public enum EasyChatPage002 { Phrase, Footer, Keyboard, Words, ExitPrompt, DeleteAllPrompt, ConfirmPrompt }
public enum EasyChatMotion002
{
    None, FadeIn, FadeOut, OpenKeyboard, CloseKeyboard, OpenWords, WordsToKeyboard,
    WordsToPhrase, SwitchKeyboard, ScrollRow, ScrollPage, Prompt
}

public sealed record EasyChatEditorView002(string Owner, EasyChatPurpose002 Purpose, EasyChatPage002 Page,
    IReadOnlyList<ushort> Draft, int PhraseColumn, int PhraseRow, bool Alphabet,
    IReadOnlyList<string> Groups, IReadOnlyList<EasyChatWord002> Words,
    int Column, int Row, int KeyboardScroll, int WordScroll, int PreviousScroll, bool Yes,
    EasyChatMotion002 Motion, int MotionTick, int MotionDuration, long Revision, long Tick);

/// <summary>The source Easy Chat input contract shared by four-word profiles
/// and nine-word mail. The draft and animation clock never own saves or RNG.</summary>
internal sealed class EasyChatPhraseEditor002
{
    private static readonly int[][] LetterRows = [[1, 2, 3, 4, 5, 6, 0], [7, 8, 9, 10, 11, 12],
        [13, 14, 15, 16, 17, 18, 19], [20, 21, 22, 23, 24, 25, 26]];
    private const int VisibleRows = 4;
    private readonly SourceEasyChatCatalog002 _catalog;
    private readonly EasyChatUnlocks002 _unlocks;
    private readonly IReadOnlyList<EasyChatGroup002> _groups;
    private readonly IReadOnlyList<string> _groupNames;
    private readonly ushort[] _initial, _draft;
    private IReadOnlyList<EasyChatWord002> _words = [];
    private readonly int _phraseRows;
    private int _phraseColumn, _phraseRow, _keyboardColumn, _keyboardRow, _keyboardScroll;
    private int _wordColumn, _wordRow, _wordScroll, _previousScroll;
    private bool _alphabet, _yes;
    private EasyChatPage002 _page, _beforePrompt;
    private EasyChatMotion002 _motion;
    private int _motionTick, _motionDuration;
    private CampaignMenuCommand001? _held;
    private int _repeatDelay;
    private long _revision, _tick;

    public EasyChatPhraseEditor002(string owner, EasyChatPurpose002 purpose, IReadOnlyList<ushort> initial,
        EasyChatUnlocks002 unlocks, SourceEasyChatCatalog002? catalog = null)
    {
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("A source screen needs a continuation owner.", nameof(owner));
        Owner = owner;
        Purpose = purpose;
        _phraseRows = purpose switch
        {
            EasyChatPurpose002.Profile or EasyChatPurpose002.Questionnaire => 2,
            EasyChatPurpose002.Mail => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        };
        if (initial.Count != (_phraseRows == 2 ? 4 : 9)) throw new ArgumentException("Unexpected source phrase length.", nameof(initial));
        _initial = initial.ToArray();
        _draft = initial.ToArray();
        _catalog = catalog ?? SourceEasyChatCatalog002.Original;
        _unlocks = unlocks;
        _groups = _catalog.AvailableGroups(unlocks);
        _groupNames = _groups.Select(group => group.Name).ToArray();
        Animate(EasyChatMotion002.FadeIn, 16);
    }

    public string Owner { get; }
    public EasyChatPurpose002 Purpose { get; }
    public int? Result { get; private set; }
    public bool PhraseConfirmed { get; private set; }
    public bool Finished => Result.HasValue && _motion == EasyChatMotion002.None;
    public IReadOnlyList<ushort> ConfirmedPhrase => PhraseConfirmed
        ? Array.AsReadOnly(_draft.ToArray()) : throw new InvalidOperationException("No confirmed phrase.");
    public EasyChatEditorView002 Snapshot => new(Owner, Purpose, _page, Array.AsReadOnly(_draft.ToArray()),
        _phraseColumn, _phraseRow, _alphabet, _groupNames, _words,
        _page == EasyChatPage002.Words ? _wordColumn : _keyboardColumn,
        _page == EasyChatPage002.Words ? _wordRow : _keyboardRow,
        _keyboardScroll, _wordScroll,
        _previousScroll, _yes, _motion, _motionTick, _motionDuration, _revision, _tick);

    public bool Tick()
    {
        _tick++;
        if (_motion != EasyChatMotion002.None && ++_motionTick == _motionDuration)
        {
            _motion = EasyChatMotion002.None;
            _motionTick = _motionDuration = 0;
            _revision++;
        }
        if (_held is not { } held || --_repeatDelay > 0) return false;
        _repeatDelay = 5;
        return _page is EasyChatPage002.Keyboard or EasyChatPage002.Words && Press(held);
    }

    public bool Input(CampaignMenuCommand001 command, bool pressed)
    {
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or
            CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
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

    private bool Press(CampaignMenuCommand001 command)
    {
        if (_motion != EasyChatMotion002.None || Result.HasValue) return false;
        bool changed = _page switch
        {
            EasyChatPage002.Phrase or EasyChatPage002.Footer => Main(command),
            EasyChatPage002.Keyboard => Keyboard(command),
            EasyChatPage002.Words => WordList(command),
            _ => Prompt(command)
        };
        if (changed) _revision++;
        return changed;
    }

    private bool Main(CampaignMenuCommand001 command)
    {
        switch (command)
        {
            case CampaignMenuCommand001.Confirm when _page == EasyChatPage002.Phrase:
                _keyboardColumn = _keyboardRow = _keyboardScroll = 0;
                _page = EasyChatPage002.Keyboard;
                Animate(EasyChatMotion002.OpenKeyboard, 29);
                return true;
            case CampaignMenuCommand001.Confirm when _phraseColumn == 0:
                OpenPrompt(EasyChatPage002.DeleteAllPrompt, false);
                return true;
            case CampaignMenuCommand001.Cancel:
            case CampaignMenuCommand001.Confirm when _phraseColumn == 1:
                OpenPrompt(EasyChatPage002.ExitPrompt, false);
                return true;
            case CampaignMenuCommand001.Start:
            case CampaignMenuCommand001.Confirm:
                bool publish = Purpose == EasyChatPurpose002.Questionnaire ||
                    _draft.Any(word => word != SourceEasyChatCatalog002.EmptyWord) && !_draft.SequenceEqual(_initial);
                OpenPrompt(publish ? EasyChatPage002.ConfirmPrompt : EasyChatPage002.ExitPrompt, publish);
                return true;
            case CampaignMenuCommand001.Up:
                _phraseRow = (_phraseRow + _phraseRows) % (_phraseRows + 1);
                break;
            case CampaignMenuCommand001.Down:
                _phraseRow = (_phraseRow + 1) % (_phraseRows + 1);
                break;
            case CampaignMenuCommand001.Left:
            case CampaignMenuCommand001.Right:
                int columns = _page == EasyChatPage002.Footer ? 3 : 2;
                _phraseColumn = (_phraseColumn + columns + (command == CampaignMenuCommand001.Left ? -1 : 1)) % columns;
                break;
            default: return false;
        }
        _page = _phraseRow == _phraseRows ? EasyChatPage002.Footer : EasyChatPage002.Phrase;
        if (_page == EasyChatPage002.Phrase)
            _phraseColumn = Math.Min(_phraseColumn, _phraseRow * 2 + 1 < _draft.Length ? 1 : 0);
        return true;
    }

    private bool Keyboard(CampaignMenuCommand001 command)
    {
        switch (command)
        {
            case CampaignMenuCommand001.Select:
                SwitchKeyboard();
                return true;
            case CampaignMenuCommand001.Cancel:
                CloseKeyboard();
                return true;
            case CampaignMenuCommand001.Confirm when _keyboardColumn == -1:
                switch (_keyboardRow)
                {
                    case 0: SwitchKeyboard(); break;
                    case 1: _draft[_phraseRow * 2 + _phraseColumn] = SourceEasyChatCatalog002.EmptyWord; break;
                    case 2: CloseKeyboard(); break;
                }
                return true;
            case CampaignMenuCommand001.Confirm:
                var words = _alphabet
                    ? _catalog.WordsByLetter(LetterRows[_keyboardRow][_keyboardColumn], _unlocks)
                    : _catalog.WordsInGroup(_groups[(_keyboardRow + _keyboardScroll) * 2 + _keyboardColumn].Id, _unlocks);
                if (words.Count == 0) return false;
                _words = words;
                _wordColumn = _wordRow = _wordScroll = 0;
                _page = EasyChatPage002.Words;
                Animate(EasyChatMotion002.OpenWords, 24);
                return true;
            default: return MoveKeyboard(command);
        }
    }

    private bool MoveKeyboard(CampaignMenuCommand001 command)
    {
        var before = (_keyboardColumn, _keyboardRow, _keyboardScroll);
        if (_keyboardColumn < 0)
        {
            switch (command)
            {
                case CampaignMenuCommand001.Up: _keyboardRow = (_keyboardRow + 2) % 3; break;
                case CampaignMenuCommand001.Down: _keyboardRow = (_keyboardRow + 1) % 3; break;
                case CampaignMenuCommand001.Left: _keyboardRow++; _keyboardColumn = LastKeyboardColumn(); break;
                case CampaignMenuCommand001.Right: _keyboardRow++; _keyboardColumn = 0; break;
                default: return false;
            }
        }
        else switch (command)
        {
            case CampaignMenuCommand001.Up or CampaignMenuCommand001.Down:
                int delta = command == CampaignMenuCommand001.Up ? -1 : 1;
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
            case CampaignMenuCommand001.Left or CampaignMenuCommand001.Right:
                _keyboardColumn += command == CampaignMenuCommand001.Left ? -1 : 1;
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

    private bool WordList(CampaignMenuCommand001 command)
    {
        int lastRow = (_words.Count - 1) / 2, priorScroll = _wordScroll;
        var before = (_wordColumn, _wordRow, _wordScroll);
        switch (command)
        {
            case CampaignMenuCommand001.Confirm:
                _draft[_phraseRow * 2 + _phraseColumn] = _words[(_wordRow + _wordScroll) * 2 + _wordColumn].Id;
                _page = EasyChatPage002.Phrase;
                Animate(EasyChatMotion002.WordsToPhrase, 20);
                return true;
            case CampaignMenuCommand001.Cancel:
                _page = EasyChatPage002.Keyboard;
                Animate(EasyChatMotion002.WordsToKeyboard, 27);
                return true;
            case CampaignMenuCommand001.Up or CampaignMenuCommand001.Down:
                int delta = command == CampaignMenuCommand001.Up ? -1 : 1;
                int target = _wordScroll + _wordRow + delta;
                if (target < 0 || target > lastRow) return false;
                if (_wordRow + delta is < 0 or >= VisibleRows) _wordScroll += delta;
                else _wordRow += delta;
                break;
            case CampaignMenuCommand001.Left or CampaignMenuCommand001.Right:
                _wordColumn ^= 1;
                break;
            case CampaignMenuCommand001.Start:
                _wordScroll = Math.Max(0, _wordScroll - VisibleRows);
                break;
            case CampaignMenuCommand001.Select:
                _wordScroll = Math.Min(Math.Max(0, lastRow - VisibleRows + 1), _wordScroll + VisibleRows);
                break;
            default: return false;
        }
        if ((_wordRow + _wordScroll) * 2 + _wordColumn >= _words.Count) _wordColumn = 0;
        if (_wordScroll != priorScroll)
            Scroll(priorScroll, _wordScroll, command is CampaignMenuCommand001.Start or CampaignMenuCommand001.Select);
        return before != (_wordColumn, _wordRow, _wordScroll);
    }

    private void Scroll(int oldScroll, int nextScroll, bool page)
    {
        _previousScroll = oldScroll;
        Animate(page ? EasyChatMotion002.ScrollPage : EasyChatMotion002.ScrollRow,
            Math.Abs(nextScroll - oldScroll) * (page ? 2 : 4));
    }

    private void CloseKeyboard()
    {
        _page = EasyChatPage002.Phrase;
        Animate(EasyChatMotion002.CloseKeyboard, 24);
    }

    private void SwitchKeyboard()
    {
        _alphabet = !_alphabet;
        _keyboardColumn = _keyboardRow = _keyboardScroll = 0;
        Animate(EasyChatMotion002.SwitchKeyboard, 12);
    }

    private void OpenPrompt(EasyChatPage002 target, bool yes)
    {
        _beforePrompt = _page;
        _page = target;
        _yes = yes;
        Animate(EasyChatMotion002.Prompt, 2);
    }

    private bool Prompt(CampaignMenuCommand001 command)
    {
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            bool yes = command == CampaignMenuCommand001.Up;
            if (_yes == yes) return false;
            _yes = yes;
            return true;
        }
        if (command is not (CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)) return false;
        if (command == CampaignMenuCommand001.Cancel || !_yes)
        {
            _page = _beforePrompt;
            Animate(EasyChatMotion002.Prompt, 2);
            return true;
        }
        if (_page == EasyChatPage002.DeleteAllPrompt)
        {
            Array.Fill(_draft, SourceEasyChatCatalog002.EmptyWord);
            _page = EasyChatPage002.Footer;
            Animate(EasyChatMotion002.Prompt, 2);
            return true;
        }
        PhraseConfirmed = _page == EasyChatPage002.ConfirmPrompt;
        Result = PhraseConfirmed && (Purpose != EasyChatPurpose002.Questionnaire || !_draft.SequenceEqual(_initial)) ? 1 : 0;
        Animate(EasyChatMotion002.FadeOut, 16);
        return true;
    }

    private void Animate(EasyChatMotion002 motion, int ticks)
    {
        _motion = motion;
        _motionTick = 0;
        _motionDuration = ticks;
    }
}
