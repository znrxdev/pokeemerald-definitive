using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Draws the source tile, sprite and font assets over the 240 by 160 viewport.</summary>
public partial class EasyChatOverlay : Control
{
    private static readonly Color Ink = new("636363"), Shadow = new("ded6de"), Empty = new("428c4a");
    private static readonly Color TitleInk = new("39ceff"), TitleShadow = new("adadef");
    private static readonly string[] Footer = ["DEL. ALL", "CANCEL", "OK"];
    private static readonly int[] FooterX = [16, 111, 196];
    private static readonly string[] FieldChoices = ["YES", "NO", "INFO"];
    private static readonly string[] LetterRows = ["ABCDEF", "GHIJKL", "MNOPQRS", "TUVWXYZ"];
    private static readonly int[] LetterOffsets = [0, 12, 24, 56, 68, 80, 92];
    // easy_chat.c DrawLowerWindowFrame, in native tiles.
    private static readonly Rect2I[] LowerFrames =
    [
        new(), new(11,14,3,2), new(9,14,7,2), new(7,14,11,2), new(5,14,15,2),
        new(3,14,19,2), new(1,14,23,2), new(1,13,23,4), new(1,12,23,6),
        new(1,11,23,8), new(1,10,23,10), new(1,10,24,10), new(1,10,25,10),
        new(1,10,26,10), new(1,10,27,10), new(1,10,28,10), new(1,10,29,10),
        new(0,10,30,10), new(1,10,23,10), new(1,11,23,8), new(1,12,23,6),
        new(1,13,23,4), new(1,14,23,2)
    ];
    private readonly Dictionary<string, Texture2D> _assets = [];
    private SourceMenuArt _art = null!;
    private NativeWindow _window = null!;
    private EasyChatChoiceView? _choice;
    private EasyChatEditorView? _editor;
    private int _frame;

    public override void _Ready()
    {
        Size = new(240, 160);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        _art = new();
        _window = new();
    }

    public void Present(EasyChatChoiceView? choice, EasyChatEditorView? editor, int frame)
    {
        _choice = choice;
        _editor = editor;
        _frame = frame;
        Visible = choice is not null || editor is not null;
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_editor is { } view) DrawEditor(view);
        else if (_choice is { } choice) DrawChoice(choice.Selection);
    }

    private void DrawChoice(int selection)
    {
        Color ink = _art.Color("StandardMenuPalette", 2), shadow = _art.Color("StandardMenuPalette", 3);
        int width = (FieldChoices.Max(label => _art.Measure(label)) + 9) / 8 + 1;
        _window.Draw(this, new(128, 40, (width + 2) * 8, 64), _frame);
        for (int i = 0; i < FieldChoices.Length; i++)
        {
            _art.Text(this, FieldChoices[i], 144, 49 + i * 16, "normal", ink, shadow);
            if (selection == i) _art.Selector(this, 136, 49 + i * 16, ink, shadow);
        }
    }

    private void DrawEditor(EasyChatEditorView view)
    {
        DrawTexture(Asset("background"), Vector2.Zero);
        bool mail = view.Purpose == EasyChatPurpose.Mail;
        int top = mail ? 0 : 32;
        if (mail)
        {
            DrawRect(new(24, 0, 192, 80), Colors.White);
            for (int y = 0; y < 80; y += 8)
            {
                Region("frame-orange", new(16, y, 8, 8), new(8, 8, 8, 8));
                Region("frame-orange", new(216, y, 8, 8), new(24, 8, 8, 8));
            }
        }
        else
        {
            string title = view.Purpose switch
            {
                EasyChatPurpose.Questionnaire => QuestionnaireRules.Text("Questionnaire"),
                EasyChatPurpose.DewfordTrend => "TRENDY PHRASE",
                _ => "PROFILE"
            };
            _art.Text(this, title, (240 - _art.Measure(title)) / 2, 1, "normal", TitleInk, TitleShadow);
            DrawFrame(new(2,3,26,6), "frame-orange");
        }
        int rows = (view.Draft.Count + 1) / 2;
        var clip = new Rect2(24, top, 192, 16 * rows);
        int phraseCursorX = 37;
        for (int row = 0; row < rows; row++)
        {
            int x = 41;
            for (int column = 0; column < 2 && row * 2 + column < view.Draft.Count; column++)
            {
                ushort id = view.Draft[row * 2 + column];
                bool empty = id == EasyChatCatalog.EmptyWord;
                string word = EasyChatDisplayText.Word(id, showEmpty: true);
                _art.Text(this, word, x, top + 1 + row * 16, "normal", empty ? Empty : Ink, Shadow, clip);
                if (row == view.PhraseRow && column == view.PhraseColumn) phraseCursorX = x - 4;
                x += (empty ? 72 : _art.Measure(word)) + 17;
            }
        }
        for (int i = 0; i < Footer.Length; i++) Text(Footer[i], 8 + FooterX[i], 89);
        bool busy = view.Motion != EasyChatMotion.None;
        int phraseCursorY = top + 8 + 16 * view.PhraseRow;
        switch (view.Page)
        {
            case EasyChatPage.Phrase:
            case EasyChatPage.Footer:
                DrawTriangle(view.Page == EasyChatPage.Footer ? FooterX[view.PhraseColumn] : phraseCursorX,
                    view.Page == EasyChatPage.Footer ? 96 : phraseCursorY, view.Tick, !busy);
                break;
            case EasyChatPage.Keyboard:
            case EasyChatPage.Words:
                DrawTriangle(phraseCursorX, phraseCursorY, view.Tick, false);
                break;
        }
        int step = LowerStep(view);
        if (step > 0) DrawLower(view, step);
        else DrawMessage(view);
        if (view.Motion is EasyChatMotion.FadeIn or EasyChatMotion.FadeOut)
        {
            float progress = view.MotionTick / 16f;
            DrawRect(new(0,0,240,160), new Color(0, 0, 0, view.Motion == EasyChatMotion.FadeIn ? 1 - progress : progress));
        }
    }

    private static int LowerStep(EasyChatEditorView view)
    {
        int tick = view.MotionTick;
        return view.Motion switch
        {
            EasyChatMotion.OpenKeyboard => Math.Min(10, tick),
            EasyChatMotion.CloseKeyboard => 10 - Math.Clamp(tick - 14, 0, 10),
            EasyChatMotion.OpenWords => Math.Clamp(10 + tick - 17, 10, 17),
            EasyChatMotion.WordsToKeyboard => Math.Clamp(17 - tick, 10, 17),
            EasyChatMotion.WordsToPhrase => Math.Clamp(17 - tick + 1, 0, 17),
            EasyChatMotion.SwitchKeyboard => 18 + Math.Max(0, 4 - Math.Abs(tick - 5)),
            _ => view.Page switch { EasyChatPage.Keyboard => 10, EasyChatPage.Words => 17, _ => 0 }
        };
    }

    private void DrawLower(EasyChatEditorView view, int step)
    {
        Rect2I bounds = LowerFrames[step];
        DrawFrame(bounds, "frame-green");
        if (bounds.Size.Y <= 2) return;
        Rect2I clip = new((bounds.Position.X + 1) * 8, (bounds.Position.Y + 1) * 8,
            (bounds.Size.X - 2) * 8, (bounds.Size.Y - 2) * 8);
        bool words = step is >= 11 and <= 17 && view.Words.Count != 0;
        int scroll = words ? view.WordScroll : view.KeyboardScroll;
        int firstY = 89 - scroll * 16;
        if (view.Motion is EasyChatMotion.ScrollRow or EasyChatMotion.ScrollPage)
            firstY += (scroll - view.PreviousScroll) * 16 * (view.MotionDuration - view.MotionTick) / view.MotionDuration;
        int firstIndex = Math.Max(0, (clip.Position.Y - firstY) / 16 - 1) * 2;
        if (words)
        {
            for (int i = firstIndex; i < view.Words.Count && firstY + i / 2 * 16 < clip.End.Y; i++)
                Text(EasyChatDisplayText.Word(view.Words[i].Id), 32 + 104 * (i % 2), firstY + i / 2 * 16, clip);
        }
        else if (view.Alphabet)
        {
            for (int row = 0; row < LetterRows.Length; row++)
            {
                int x = 29;
                for (int column = 0; column < LetterRows[row].Length; column++)
                {
                    string letter = LetterRows[row][column].ToString();
                    Text(letter, x, 89 + row * 16, clip);
                    x += _art.Measure(letter) + (column == 2 ? 26 : 6);
                }
                if (row == 0) Text("others", x + 20, 89, clip);
            }
        }
        else
        {
            for (int i = firstIndex; i < view.Groups.Count && firstY + i / 2 * 16 < clip.End.Y; i++)
                Text(view.Groups[i], 18 + 84 * (i % 2), firstY + i / 2 * 16, clip);
        }
        if (!words && step >= 10 && view.Motion != EasyChatMotion.WordsToPhrase)
        {
            int offset = view.Motion switch
            {
                EasyChatMotion.OpenKeyboard => -64 + Math.Clamp(view.MotionTick - 11, 0, 8) * 8,
                EasyChatMotion.CloseKeyboard or EasyChatMotion.OpenWords => -Math.Clamp(view.MotionTick - 5, 0, 8) * 8,
                EasyChatMotion.WordsToKeyboard => -64 + Math.Clamp(view.MotionTick - 9, 0, 8) * 8,
                _ => 0
            };
            if (offset > -64)
            {
                DrawTexture(Asset("button_window"), new(176 + offset, 96));
                if (offset == 0)
                {
                    int mode = view.Motion == EasyChatMotion.SwitchKeyboard && view.MotionTick < 8 ? 2 : view.Alphabet ? 0 : 1;
                    Region("mode", new(176,64,64,32), new(0,32*mode,64,32));
                }
            }
        }
        if (view.Motion != EasyChatMotion.None) return;
        if (words)
        {
            DrawTriangle(28 + 104 * view.Column, 96 + 16 * view.Row, view.Tick, true);
            ScrollIndicators(view, 120, view.Words.Count, true);
        }
        else
        {
            DrawKeyboardCursor(view);
            if (!view.Alphabet) ScrollIndicators(view, 96, view.Groups.Count, false);
        }
    }

    private void DrawKeyboardCursor(EasyChatEditorView view)
    {
        int x, y = 96 + 16 * view.Row, atlas;
        if (view.Column == -1) { x = 216; y += 16; atlas = 1; }
        else if (!view.Alphabet) { x = 58 + 84 * view.Column; atlas = 0; }
        else if (view.Row == 0 && view.Column == 6) { x = 158; atlas = 2; }
        else { x = 32 + LetterOffsets[view.Column]; atlas = 3; }
        var source = new Rect2(0, 32 * atlas, 64, 32);
        Region("rectangle_cursor", new(x - 64, y - 16, 64, 32), source);
        DrawSetTransform(new(x + 64, y - 16), 0, new(-1, 1));
        Region("rectangle_cursor", new(0,0,64,32), source);
        DrawSetTransform(Vector2.Zero);
    }

    private void ScrollIndicators(EasyChatEditorView view, int x, int count, bool pages)
    {
        int scroll = pages ? view.WordScroll : view.KeyboardScroll;
        int frame = (int)(view.Tick / 8 % 2);
        if (scroll > 0)
        {
            Region("scroll_indicator", new(x-8,72,16,16), new(0,frame*16,16,16));
            if (pages) Region("start_select_buttons", new(204,80,32,8), new(0,0,32,8));
        }
        if ((scroll + 4) * 2 < count)
        {
            DrawSetTransform(new(x-8,164), 0, new(1,-1));
            Region("scroll_indicator", new(0,0,16,16), new(0,frame*16,16,16));
            DrawSetTransform(Vector2.Zero);
            if (pages) Region("start_select_buttons", new(204,152,32,8), new(32,0,32,8));
        }
    }

    private void DrawMessage(EasyChatEditorView view)
    {
        _window.Draw(this, new(16,112,208,48), _frame);
        bool mail = view.Purpose == EasyChatPurpose.Mail;
        var (first, second) = view.Page switch
        {
            EasyChatPage.ExitPrompt => (mail ? "Stop giving the POKéMON MAIL?" : "Quit editing?", ""),
            EasyChatPage.DeleteAllPrompt => ("All the text being edited will", "be deleted. Is that okay?"),
            EasyChatPage.ConfirmPrompt => (mail ? "The MAIL message" : "Your profile", "is as shown. Okay?"),
            _ => mail ? ("Combine nine words or phrases", "and make a message.")
                : ("Combine four words or phrases", "and make your profile.")
        };
        if (view.Purpose == EasyChatPurpose.Questionnaire)
            (first, second) = view.Page switch
            {
                EasyChatPage.ExitPrompt => (QuestionnaireRules.Text("QuitEditing"), ""),
                EasyChatPage.DeleteAllPrompt => (first,second),
                EasyChatPage.ConfirmPrompt => (QuestionnaireRules.Text("TheAnswer"), QuestionnaireRules.Text("IsAsShownOkay")),
                _ => (QuestionnaireRules.Text("CombineFourWordsOrPhrases"), QuestionnaireRules.Text("AndFillOutTheQuestionnaire"))
            };
        if (view.Purpose == EasyChatPurpose.DewfordTrend)
            (first, second) = view.Page switch
            {
                EasyChatPage.ConfirmPrompt => ("Submit this phrase?", ""),
                EasyChatPage.ExitPrompt => ("Quit editing the trend?", ""),
                EasyChatPage.DeleteAllPrompt => (first, second),
                _ => ("Choose two words", "for a new trend.")
            };
        Text(first, 24, 121);
        Text(second, 24, 137);
        if (view.Page is not (EasyChatPage.ExitPrompt or EasyChatPage.DeleteAllPrompt or EasyChatPage.ConfirmPrompt)) return;
        _window.Draw(this, new(168,64,56,48), _frame);
        Text("YES", 184, 73);
        Text("NO", 184, 89);
        _art.Selector(this, 176, view.Yes ? 73 : 89, Ink, Shadow);
    }

    private void DrawFrame(Rect2I tiles, string atlas)
    {
        for (int y = 0; y < tiles.Size.Y; y++)
        for (int x = 0; x < tiles.Size.X; x++)
        {
            Rect2 at = new((tiles.Position.X + x) * 8, (tiles.Position.Y + y) * 8, 8, 8);
            int column = x == 0 ? 1 : x == tiles.Size.X - 1 ? 3 : 2;
            int row = y == 0 ? 0 : y == tiles.Size.Y - 1 ? 2 : 1;
            if (column == 2 && row == 1) DrawRect(at, Colors.White);
            else Region(atlas, at, new(column * 8, row * 8, 8, 8));
        }
    }

    private void DrawTriangle(int x, int y, long tick, bool animated)
    {
        int phase = (int)(tick / 3 % 7);
        int offset = animated && phase != 0 ? phase - 7 : 0;
        DrawTexture(Asset("triangle_cursor"), new(x - 4 + offset, y - 4));
    }

    private void Text(string text, int x, int y, Rect2? clip = null)
        => _art.Text(this, text, x, y, "normal", Ink, Shadow, clip);

    private void Region(string name, Rect2 destination, Rect2 source)
        => DrawTextureRectRegion(Asset(name), destination, source);

    private Texture2D Asset(string name)
    {
        if (!_assets.TryGetValue(name, out var texture))
            _assets.Add(name, texture = GD.Load<Texture2D>($"res://EasyChatOriginal002/{name}.png")
                ?? throw new InvalidDataException("Missing original Easy Chat asset: " + name));
        return texture;
    }
}
