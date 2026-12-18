using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OptionsTabsTests
{
    private static FrontendContent Content() => JsonSerializer.Deserialize<FrontendContent>(
        File.ReadAllText(Path.Combine(LegalNewGameTests.Root, "frontend.json")))!;

    [Fact]
    public void TitleAndFieldShareTabsAndKeepEveryRowReachable()
    {
        var title = new FrontendSession(Content());
        title.Confirm();
        title.Navigate(1);
        title.Confirm();
        Assert.Equal(FrontendPhase.Options, title.Snapshot.Phase);
        var field = FrontendSession.ForFieldOptions(Content(), new());
        foreach (var editor in new[] { title, field })
        {
            Assert.Equal(OptionsTab.Text, editor.ActiveOptionTab);
            var seen = new HashSet<int>();
            for (int tab = 0; tab < 4; tab++)
            {
                var rows = FrontendSession.RowsFor(editor.ActiveOptionTab);
                foreach (var row in rows)
                {
                    Assert.Equal(row, editor.OptionSelection);
                    seen.Add(row);
                    editor.MoveOptionRow(1);
                }
                editor.MoveOptionTab();
            }
            Assert.Equal(12, seen.Count);
        }
    }

    [Fact]
    public void ControlsResetRequiresConfirmationAndPreservesEverythingElse()
    {
        var initial = new GameOptions(TextSpeed.Fast, 4, false, false, false, ButtonMode.LEqualsA, 30, 40);
        var editor = FrontendSession.ForFieldOptions(Content(), initial);
        var custom = new GameKeyBindings().Rebind(GameAction.A, "C");
        Assert.Equal(custom, editor.FinishControlReset(true, custom));
        editor.BeginControlReset();
        Assert.Equal(custom, editor.FinishControlReset(false, custom));
        Assert.Equal(initial, editor.Options);
        editor.BeginControlReset();
        Assert.Equal(new GameKeyBindings(), editor.FinishControlReset(true, custom));
        Assert.Equal(initial with { ButtonMode = ButtonMode.Normal }, editor.Options);
    }

    [Fact]
    public void InstantRevealsWholePageIncludingExplicitPauseWithoutAdvancing()
    {
        var editor = FrontendSession.ForFieldOptions(Content(), new(TextSpeed.Fast));
        editor.ChangeOption(1);
        Assert.Equal(TextSpeed.Instant, editor.Options.TextSpeed);
        var page = new SourceTextPlayback();
        page.Load("FIRST{PAUSE 5} SECOND");
        page.Tick(editor.Options);
        Assert.Equal("FIRST SECOND", page.Text);
        Assert.Equal(page.Text.Length, page.VisibleCharacters);
        Assert.False(page.Complete);
        for (int tick = 0; tick < 10; tick++)
            page.Tick(editor.Options);
        Assert.True(page.Complete);
        Assert.Equal("FIRST SECOND", page.Text);
    }
}
