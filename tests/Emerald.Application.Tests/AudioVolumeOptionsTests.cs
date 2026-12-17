using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class AudioVolumeOptionsTests
{
    [Fact]
    public void OldPreferencesDefaultToFullVolumeAndRoundTripNewLevels()
    {
        var old = JsonSerializer.Deserialize<FrontendPreferences>(
            """{"Schema":1,"Options":{"WindowFrame":4,"MonoSound":false}}""")!;
        Assert.Equal(100, old.EffectiveOptions.MusicVolume);
        Assert.Equal(100, old.EffectiveOptions.SoundEffectsVolume);
        Assert.Equal(4, old.EffectiveOptions.WindowFrame);
        Assert.False(old.EffectiveOptions.MonoSound);

        var directory = Path.Combine(Path.GetTempPath(), "EmeraldAudioOptions", Guid.NewGuid().ToString("N"));
        var store = new FrontendPreferencesStore(directory);
        var changed = old.EffectiveOptions with { MusicVolume = 0, SoundEffectsVolume = 40 };
        store.Save(old with { Options = changed });
        Assert.Equal(changed, store.Load().EffectiveOptions);
        Assert.Throws<InvalidDataException>(() => (changed with { MusicVolume = -1 }).Validate());
        Assert.Throws<InvalidDataException>(() => (changed with { SoundEffectsVolume = 101 }).Validate());
    }

    [Fact]
    public void ControlsAreIndependentAndClampAtBothEnds()
    {
        var content = JsonSerializer.Deserialize<FrontendContent>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root, "frontend.json")))!;
        var editor = FrontendSession.ForFieldOptions(content, new());
        editor.MoveOption(FrontendSession.MusicVolumeOptionIndex);
        for (int i = 0; i < 12; i++)
            editor.ChangeOption(-1);

        Assert.Equal(0, editor.Options.MusicVolume);
        Assert.Equal(100, editor.Options.SoundEffectsVolume);
        editor.MoveOption(1);
        editor.ChangeOption(-1);
        Assert.Equal(90, editor.Options.SoundEffectsVolume);
        Assert.Equal(0, editor.Options.MusicVolume);
        editor.ChangeOption(1);
        editor.ChangeOption(1);
        Assert.Equal(100, editor.Options.SoundEffectsVolume);
    }
}
