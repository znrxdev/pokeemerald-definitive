using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class FieldOptions008Tests
{
    [Fact]
    public void OrdinaryFieldMenuBorrowsExistingOptionsEditorAndReturnsToTheSourceOptionCursor()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        var before=JsonSerializer.Serialize(s.CaptureGameSave());var random=s.GameState.RandomState;
        var menu=s.Events!.Menus!;menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="OPTION")Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand.Down));
        Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand.Confirm));
        Assert.True(menu.OptionsRequested);Assert.False(menu.IsOpen);Assert.False(menu.ControlsRequested);
        var content=JsonSerializer.Deserialize<FrontendContent>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"frontend.json")))!;
        var editor=FrontendSession.ForFieldOptions(content,s.EffectiveOptions);
        Assert.Equal(FrontendPhase.Options,editor.Snapshot.Phase);
        editor.MoveOption(5);editor.ChangeOption(1);
        var changed=editor.Options;
        s.ApplyFieldOptions(changed);
        Assert.Equal(changed,s.EffectiveOptions);Assert.Equal(changed,menu.SourceOptions);
        Assert.Equal(before,JsonSerializer.Serialize(s.CaptureGameSave()));Assert.Equal(random,s.GameState.RandomState);
        menu.ReturnFromFieldOptions();
        Assert.Equal("OPTION",menu.Snapshot.Entries[menu.Snapshot.Selection]);
        Assert.False(menu.OptionsRequested);Assert.True(menu.IsOpen);
        Assert.Throws<InvalidOperationException>(()=>s.ApplyFieldOptions(new()));
        Assert.Throws<InvalidOperationException>(()=>menu.ReturnFromFieldOptions());
    }

    [Fact]
    public void ConfigurationUsesExistingPersistenceAndDoesNotEnterTheCampaignSaveFormat()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        var before=GameSaveIdentityCodec.Encode(s);
        var directory=Path.Combine(Path.GetTempPath(),"FieldOptions008",Guid.NewGuid().ToString("N"));
        var store=new FrontendPreferencesStore(directory);
        var options=new GameOptions(TextSpeed.Fast,7,false,false,false,ButtonMode.LEqualsA);
        var bindings=new GameKeyBindings().Rebind(GameAction.A,"C");
        store.Save(new(1,options,bindings));s.ApplyFieldOptions(options);
        var loaded=new FrontendPreferencesStore(directory).Load();
        Assert.Equal(options,loaded.EffectiveOptions);Assert.Equal(bindings,loaded.EffectiveBindings);
        Assert.Equal(before,GameSaveIdentityCodec.Encode(s));
        Assert.Throws<InvalidDataException>(()=>s.ApplyFieldOptions(options with{WindowFrame=20}));
        Assert.Equal(options,s.EffectiveOptions);
    }
}
