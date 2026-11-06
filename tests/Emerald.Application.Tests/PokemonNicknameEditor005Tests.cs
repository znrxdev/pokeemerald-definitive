using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonNicknameEditor005Tests
{
    [Fact]
    public void NativeKeyboardUsesEightLetterColumnsSixSymbolColumnsAndButtonRows()
    {
        var editor=new PokemonNicknameEditor005();
        editor.Activate();
        Assert.Equal("A",editor.Text);
        editor.Move(0,-1); // upper page, T row
        editor.Activate();
        Assert.Equal("AT",editor.Text);
        editor.Move(-1,0); // wrap to OK on the button column
        Assert.Equal((8,2),(editor.Column,editor.Row));
        editor.Move(0,-1); // BACK
        editor.Move(-1,0); // source tButtonId=2, therefore return to row2
        Assert.Equal((7,2),(editor.Column,editor.Row));
        editor.ChangePage();
        editor.ChangePage();
        Assert.Equal(2,editor.Page);
        Assert.Equal(6,editor.ColumnCount);
        editor.Handle(CampaignMenuCommand001.Start);
        Assert.Equal((6,2),(editor.Column,editor.Row));
        editor.Activate();
        Assert.True(editor.Complete);
        Assert.Equal("AT",editor.Result);
    }

    [Fact]
    public void OriginalSymbolsAndTwelveCharactersAreAcceptedWhileUnsupportedInputIsRejected()
    {
        var editor=new PokemonNicknameEditor005();
        foreach(char character in "…“”‘'♂♀/-.!?")Assert.True(editor.Type(character));
        Assert.Equal(12,editor.Text.Length);
        Assert.False(editor.Type('A'));
        editor.Delete();
        Assert.False(editor.Type('#'));
        Assert.True(editor.Type('9'));
        editor.Submit();
        Assert.Equal("…“”‘'♂♀/-.!9",editor.Result);
        Assert.False(editor.Type('A'));
        Assert.True(editor.Complete);
    }

    [Fact]
    public void EmptyAndAbandonedInputPreserveTheExistingName()
    {
        var empty=new PokemonNicknameEditor005();
        empty.Type(' ');
        empty.Submit();
        Assert.True(empty.Complete);
        Assert.Null(empty.Result);
        var abandoned=new PokemonNicknameEditor005();
        abandoned.Type('A');
        abandoned.Abandon();
        Assert.Null(abandoned.Result);
    }

    [Fact]
    public void SummaryRenameCommitsOnceAndV3PersistsWithoutChangingIdentityHpPpOrRng()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var random=new Sfc32Random(9);
        var member=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random) with
        {
            OriginalTrainerId=session.GameState.PlayerIdentity!.OriginalTrainerId,
            Origin005=new("HOENN",0,5,16,3,1,50,0,0,false,false),Nickname="OLD"
        };
        session.Party.Add(member);
        session.Party.SelectActive(0);
        var before=session.GameState.RandomState;
        var menus=session.Events!.Menus001!;
        menus.OpenField();
        Press(menus,CampaignMenuCommand001.Confirm);
        Press(menus,CampaignMenuCommand001.Confirm);
        Press(menus,CampaignMenuCommand001.Confirm);
        Assert.True(menus.Snapshot.Summary!.CanRename);
        Press(menus,CampaignMenuCommand001.Confirm);
        Assert.Equal("SummaryRename",menus.Page);
        Assert.Equal("",menus.NicknameEditor005!.Text);
        foreach(char character in "MUDDY♂")Assert.True(menus.NicknameEditor005.Type(character));
        Assert.Equal("OLD",session.Party.Active!.Nickname);
        long revision=menus.Snapshot.Revision;
        menus.NicknameEditor005.Submit();
        Assert.True(menus.SubmitSummaryNickname005(revision));
        Assert.False(menus.SubmitSummaryNickname005(revision));
        Assert.Equal(member with{Nickname="MUDDY♂"},session.Party.Active);
        Assert.Equal(before,session.GameState.RandomState);
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"Nickname005",Guid.NewGuid().ToString("N")));
        Assert.False(store.Save("blocked-menu.json",session).Success);
        Press(menus,CampaignMenuCommand001.Cancel);
        Press(menus,CampaignMenuCommand001.Cancel);
        Press(menus,CampaignMenuCommand001.Cancel);
        Assert.False(menus.IsOpen);
        Assert.True(store.Save("nickname.json",session).Success);
        var restored=store.Load("nickname.json",session);
        Assert.True(restored.Success,restored.Reason);
        Assert.Equal("MUDDY♂",restored.Candidate!.Party.Active!.Nickname);
        Assert.Equal(member.OriginalTrainerId,restored.Candidate.Party.Active.OriginalTrainerId);
        Assert.Equal(member.Origin005,restored.Candidate.Party.Active.Origin005);
        Assert.Equal(before,restored.Candidate.GameState.RandomState);
    }

    private static void Press(CampaignMenuSession001 menus,CampaignMenuCommand001 command)
        =>Assert.True(menus.Handle(menus.Snapshot.Revision,command));
}
