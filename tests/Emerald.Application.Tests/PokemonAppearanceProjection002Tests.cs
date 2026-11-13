using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonAppearanceProjection002Tests
{
    private static PartyPokemon Member(SpeciesId species,uint pid,bool modifier=false)=>
        PartyPokemon.Create(pid,new(species,5,136,NatureId.Hardy,default,default,0),[new((int)MoveId.Tackle,35,35)]) with
        {OriginalTrainerId=0x12340042,Origin005=new("HOENN",0,5,16,3,1,50,0,0,false,modifier)};

    [Theory][InlineData(false,true)][InlineData(true,false)]
    public void WildMenuProjectsBothRealOwnersWithoutAnExtraRandomDraw(bool modifier,bool expected)
    {
        var state=new ApplicationGameState(new([Member(SpeciesId.Treecko,0x12340042)]),new Sfc32Random(41).Capture());
        state.Party.SelectActive(0);
        var opponent=Member(SpeciesId.Zigzagoon,0x12340042,modifier);
        var session=new EncounterBattleSession067("appearance",state,opponent,new(0,0),captureAllowed:false);
        var menu=new EncounterBattleMenu067(session);var random=state.RandomState;
        for(int i=0;i<3;i++)
        {
            Assert.True(menu.Snapshot.PlayerShiny002);
            Assert.Equal(expected,menu.Snapshot.OpponentShiny002);
        }
        Assert.Equal(random,state.RandomState);
        Assert.Equal(opponent.Personality,menu.Snapshot.OpponentIdentity003);
    }

    [Fact]
    public void FreshWallyMonsUseTheirKnownZeroModifierWithoutInventingPlayerOrigins()
    {
        var state=new ApplicationGameState(new([Member(SpeciesId.Treecko,77)]),new Sfc32Random(0).Capture());
        state.InitializeExplicitDiagnosticIdentity(947923937); // independent Wally seed0 Zigzagoon PID
        state.CampaignServices005=new(state.Party){Acquisition006=CampaignAcquisitionState006.Fresh()};
        var scenario=new WallyTutorialSession002(state);
        scenario.SavePlayerParty("source");scenario.LoadWallyZigzagoon("source");scenario.StartBattle("source");
        var random=state.RandomState;var snapshot=scenario.Snapshot!;
        Assert.Equal(947923937u,snapshot.PlayerIdentity003);
        Assert.True(snapshot.PlayerShiny002);Assert.False(snapshot.OpponentShiny002);
        Assert.Equal(random,state.RandomState);Assert.NotNull(scenario.Snapshot);
        Assert.Equal(random,state.RandomState);
    }

    [Fact]
    public void SwitchingTheActiveMemberChangesPaletteBeforeSendoutWithoutChangingTheOldClip()
    {
        var random=new Sfc32Random(7).Capture();
        var before=new CampaignBattleSnapshot("appearance",1,"Actions",0,true,0,0,"",SpeciesId.Treecko,
            SpeciesId.Zigzagoon,5,5,20,20,20,20,[],null,random)
            {PlayerIdentity003=1,OpponentIdentity003=2,PlayerShiny002=false,OpponentShiny002=true};
        var after=before with{Revision=2,PlayerIdentity003=3,PlayerShiny002=true};
        var visual=new BattleVisualPlayback003();visual.Observe(before,false);visual.CompleteForTest();
        visual.Commit(before,after,null);
        var sendout=Assert.Single(visual.Pending,clip=>clip.Kind==BattleVisualKind003.SendOut&&clip.Actor==0);
        Assert.False(sendout.Before.PlayerShiny002);Assert.True(sendout.After.PlayerShiny002);
        Assert.False(before.PlayerShiny002);Assert.True(sendout.After.OpponentShiny002);
        while(visual.Sample.Event?.Kind!=BattleVisualKind003.SendOut)visual.Advance();
        Assert.True(visual.Sample.Snapshot!.PlayerShiny002);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
        Assert.Equal(random,visual.Sample.Snapshot!.RandomState);
    }

    [Fact]
    public void OriginalFemaleVariantsAreSelectedAndOtherSpeciesKeepTheirMaleGeometry()
    {
        Assert.EndsWith("118-front-female-shiny.png",SourceBattleAppearance002.ShinyResource((SpeciesId)118,false,BattleDisplayGender001.Female));
        Assert.EndsWith("118-back-female-shiny.png",SourceBattleAppearance002.ShinyResource((SpeciesId)118,true,BattleDisplayGender001.Female));
        Assert.EndsWith("252-front-shiny.png",SourceBattleAppearance002.ShinyResource(SpeciesId.Treecko,false,BattleDisplayGender001.Female));
        Assert.Throws<NotSupportedException>(()=>SourceBattleAppearance002.ShinyResource((SpeciesId)9999,false,BattleDisplayGender001.Male));
    }
}
