using Emerald.Application;
using Emerald.MapImport;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class StartupFrontend001Tests
{
    [Fact]public void RemappingIsImmutableAndRejectsConflictsReservedAndUnknownKeys()
    {
        var original=new GameKeyBindings();original.Validate();var next=original.Rebind(GameAction.A,"K");
        Assert.Equal("Z",original.A);Assert.Equal(GameAction.A,next.Resolve("K"));Assert.Null(next.Resolve("Z"));Assert.Equal(GameAction.B,next.Resolve("Escape"));
        Assert.Throws<InvalidDataException>(()=>next.Rebind(GameAction.Start,"K"));
        foreach(string key in new[]{"Escape","F5","F9","None","","Alt"})Assert.Throws<InvalidDataException>(()=>next.Rebind(GameAction.A,key));
        Assert.Equal("K",next.A);Assert.Equal("Enter",next.Start);Assert.Equal(GameAction.Start,original.Resolve("Enter"));Assert.Null(original.Resolve("M"));
        var movement=next.Rebind(GameAction.Up,"I");Assert.Equal(GameAction.Up,movement.Resolve("I"));Assert.Null(movement.Resolve("Up"));Assert.Null(movement.Resolve("W"));
    }
    [Fact]public void ConfigurationRoundTripHasItsOwnExplicitSchemaAndNoCampaignFields()
    {
        string directory=Path.Combine(Path.GetTempPath(),"Startup001",Guid.NewGuid().ToString("N"));var a=new FrontendPreferencesStore(directory);
        var value=new FrontendPreferences(1,new(TextSpeed.Fast,6,false,false,false,ButtonMode.LEqualsA),new GameKeyBindings().Rebind(GameAction.A,"K").Rebind(GameAction.Start,"P"));
        a.Save(value);var b=new FrontendPreferencesStore(directory);Assert.Equal(value,b.Load());
        string json=File.ReadAllText(a.Path);Assert.DoesNotContain("EffectiveOptions",json);Assert.DoesNotContain("OriginalTrainer",json);Assert.DoesNotContain("Party",json);Assert.Empty(Directory.GetFiles(directory,"*.pending"));
        byte[] before=File.ReadAllBytes(a.Path);Assert.Throws<NotSupportedException>(()=>b.Save(value with{Schema=2}));Assert.Equal(before,File.ReadAllBytes(a.Path));
        Assert.Throws<InvalidDataException>(()=>b.Save(value with{Bindings=value.EffectiveBindings with{Start="K"}}));Assert.Equal(before,File.ReadAllBytes(a.Path));
        a.Save(value with{Options=new(TextSpeed.Slow)});Assert.Equal(TextSpeed.Slow,b.Load().EffectiveOptions.TextSpeed);
    }
    [Fact]public void BadConfigIsNotRewrittenOrSilentlyMigrated()
    {
        string directory=Path.Combine(Path.GetTempPath(),"Startup001",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);var store=new FrontendPreferencesStore(directory);
        Assert.Equal(new FrontendPreferences(),store.Load());Assert.False(File.Exists(store.Path));
        File.WriteAllText(store.Path,"{\"Schema\":99}");Assert.Throws<NotSupportedException>(()=>store.Load());Assert.Equal("{\"Schema\":99}",File.ReadAllText(store.Path));
    }
    [Fact]public void OpeningTimelineHasSourceLikeShotsAndSupportsSkipWithoutAWorldOwner()
    {
        var clock=new StartupSequence();var boundaries=new Dictionary<int,StartupScene>{{0,StartupScene.Copyright},{90,StartupScene.Sky},{270,StartupScene.Riders},{510,StartupScene.Legends},{750,StartupScene.Rayquaza},{960,StartupScene.Complete}};
        for(int tick=0;tick<=960;tick++){if(boundaries.TryGetValue(tick,out var expected))Assert.Equal(expected,clock.Scene);clock.Tick();}
        Assert.Equal(960,clock.TickCount);var skipped=new StartupSequence();skipped.Skip();Assert.Equal(StartupScene.Complete,skipped.Scene);
    }
    [Fact]public void KeyboardUsesSevenCharacterLimitAndVirtualBackCaseAndOk()
    {
        var keyboard=new NamingKeyboard();Assert.False(keyboard.Submit());keyboard.Confirm();Assert.Equal("A",keyboard.Name);keyboard.Move(1,0);keyboard.Confirm();Assert.Equal("AB",keyboard.Name);
        keyboard.TogglePage();keyboard.Confirm();Assert.Equal("ABb",keyboard.Name);keyboard.Backspace();Assert.Equal("AB",keyboard.Name);
        foreach(char c in "CDEFG")Assert.True(keyboard.Type(c));Assert.Equal("ABCDEFG",keyboard.Name);Assert.False(keyboard.Type('H'));Assert.False(keyboard.Type(' '));
        Assert.True(keyboard.Submit());keyboard.Reset();keyboard.Move(-1,-1);Assert.Equal(8,keyboard.Column);Assert.Equal(4,keyboard.Row);Assert.False(keyboard.Confirm());
    }
    [Fact]public void GrayscaleIsStillRejectedByTheNativeIndexedImporter()
    {
        // Independent Python/zlib2x1, grayscale4bpp indices1/14; no candidate encoder oracle.
        byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABBAAAAAAUuc1XAAAACklEQVR4nGOQAwAAIAAfa4ND6wAAAABJRU5ErkJggg==");
        Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png));Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png,maximumIndex:255));
    }
    [Fact]public void NativeLogoIndicesAbove15RequireExplicitEightBitContract()
    {
        byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAMAAADD/I+4AAAAM1BMVEUAAAAPDw8eHh4tLS08PDxLS0taWlppaWl4eHiHh4eWlpalpaW0tLTDw8PS0tLh4eHw8PAp1mhdAAAAC0lEQVR4nGNgFAAAABUAEjyfUEcAAAAASUVORK5CYII=");
        Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png));Assert.Equal(new byte[]{1,16},PngCodec.ReadIndexed(png,maximumIndex:255).Indices);Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png,maximumIndex:16));
    }
}
