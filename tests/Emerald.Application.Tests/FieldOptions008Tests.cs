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
        var menu=s.Events!.Menus001!;menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="OPTION")Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Down));
        Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Confirm));
        Assert.True(menu.OptionsRequested008);Assert.False(menu.IsOpen);Assert.False(menu.ControlsRequested);
        var content=JsonSerializer.Deserialize<FrontendContent>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"frontend.json")))!;
        var editor=FrontendSession.ForFieldOptions008(content,s.EffectiveOptions008);
        Assert.Equal(FrontendPhase.Options,editor.Snapshot.Phase);
        editor.MoveOption(5);editor.ChangeOption(1);
        var changed=editor.Options;
        s.ApplyFieldOptions008(changed);
        Assert.Equal(changed,s.EffectiveOptions008);Assert.Equal(changed,menu.SourceOptions005);
        Assert.Equal(before,JsonSerializer.Serialize(s.CaptureGameSave()));Assert.Equal(random,s.GameState.RandomState);
        menu.ReturnFromFieldOptions008();
        Assert.Equal("OPTION",menu.Snapshot.Entries[menu.Snapshot.Selection]);
        Assert.False(menu.OptionsRequested008);Assert.True(menu.IsOpen);
        Assert.Throws<InvalidOperationException>(()=>s.ApplyFieldOptions008(new()));
        Assert.Throws<InvalidOperationException>(()=>menu.ReturnFromFieldOptions008());
    }

    [Fact]
    public void ConfigurationUsesExistingPersistenceAndDoesNotEnterTheCampaignSaveFormat()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        var before=GameSaveIdentityCodec001.Encode(s);
        var directory=Path.Combine(Path.GetTempPath(),"FieldOptions008",Guid.NewGuid().ToString("N"));
        var store=new FrontendPreferencesStore001(directory);
        var options=new GameOptions(TextSpeed.Fast,7,false,false,false,ButtonMode001.LEqualsA);
        var bindings=new GameKeyBindings001().Rebind(GameAction001.A,"C");
        store.Save(new(1,options,bindings));s.ApplyFieldOptions008(options);
        var loaded=new FrontendPreferencesStore001(directory).Load();
        Assert.Equal(options,loaded.EffectiveOptions);Assert.Equal(bindings,loaded.EffectiveBindings);
        Assert.Equal(before,GameSaveIdentityCodec001.Encode(s));
        Assert.Throws<InvalidDataException>(()=>s.ApplyFieldOptions008(options with{WindowFrame=20}));
        Assert.Equal(options,s.EffectiveOptions008);
    }
}
