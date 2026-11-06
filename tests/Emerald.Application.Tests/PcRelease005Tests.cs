using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PcRelease005Tests
{
    private static PartyPokemon Mon(uint identity,params int[] moves)=>PartyPokemon.Create(identity,
        new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),
        (moves.Length==0?[33]:moves).Select(id=>new MoveState(id,0,20)));
    private static (TraversalSession Session,CampaignItemServices001 Service) New()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);return(s,new(s.GameState));
    }
    [Fact]
    public void LastUsablePartyMailAndMinimumTotalAreDifferentNativeGuards()
    {
        var(s,service)=New();var member=Mon(1);s.Party.Add(member);s.Party.SelectActive(0);
        var owner=s.GameState.CampaignServices005!;var other=Mon(2);owner.Storage.PlaceFromPc005(new(0,0),other);
        var random=s.GameState.RandomState;
        Assert.Equal(new PcReleaseReview005("Blocked","That's your last POKéMON!"),service.ReviewRelease005(0,null,member,"MAP_OLDALE_TOWN_POKEMON_CENTER_1F"));
        Assert.Equal("CameBack",service.ReviewRelease005(null,new(0,0),other,"MAP_OLDALE_TOWN_POKEMON_CENTER_1F").Outcome);
        Assert.False(service.ReleasePokemon005(null,new(0,0),other,"MAP_OLDALE_TOWN_POKEMON_CENTER_1F").Accepted);
        Assert.Same(other,owner.Storage.Get(new(0,0)));
        var letter=Mon(3) with{HeldItem=(ItemId)199};owner.Storage.PlaceFromPc005(new(0,1),letter);
        Assert.Equal(new PcReleaseReview005("Blocked","Please remove the MAIL."),service.ReviewRelease005(null,new(0,1),letter,"MAP_OLDALE_TOWN_POKEMON_CENTER_1F"));
        Assert.Equal(random,s.GameState.RandomState);
    }
    [Theory]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",57,true)]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",291,true)]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",70,false)]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",249,false)]
    [InlineData("MAP_EVER_GRANDE_CITY_POKEMON_LEAGUE_1F",70,true)]
    [InlineData("MAP_EVER_GRANDE_CITY_POKEMON_LEAGUE_2F",249,true)]
    public void SourceRestrictedMovesSearchOtherPartyAndAllBoxes(string map,int move,bool restricted)
    {
        var(s,service)=New();var owner=s.GameState.CampaignServices005!;
        s.Party.Add(Mon(10));s.Party.SelectActive(0);var target=Mon(11,move);owner.Storage.PlaceFromPc005(new(0,0),target);
        owner.Storage.PlaceFromPc005(new(13,29),Mon(12));
        Assert.Equal(restricted?"CameBack":"Allowed",service.ReviewRelease005(null,new(0,0),target,map).Outcome);
        var reserve=owner.Storage.Get(new(13,29))!;
        owner.Storage.ReplaceFromPc005(new(13,29),reserve,Mon(12,move) with{CurrentHp=0});
        // Native known-move checks do not require this boxed reserve to be conscious.
        Assert.Equal("Allowed",service.ReviewRelease005(null,new(0,0),target,map).Outcome);
    }
    [Fact]
    public void EveryRestrictedMoveNeedsAnotherOwnerAndTargetCannotSatisfyItself()
    {
        var(s,service)=New();var owner=s.GameState.CampaignServices005!;
        s.Party.Add(Mon(20,57));s.Party.SelectActive(0);var target=Mon(21,57,291);
        owner.Storage.PlaceFromPc005(new(0,0),target);var reserve=Mon(22);owner.Storage.PlaceFromPc005(new(1,0),reserve);
        Assert.Equal("CameBack",service.ReviewRelease005(null,new(0,0),target,"MAP_OLDALE_TOWN").Outcome);
        owner.Storage.ReplaceFromPc005(new(1,0),reserve,Mon(22,291));
        Assert.Equal("Allowed",service.ReviewRelease005(null,new(0,0),target,"MAP_OLDALE_TOWN").Outcome);
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public void ReleaseReturnsHeldItemOnceAndPreservesOtherPokemonPpAndRandom(bool boxed)
    {
        var(s,service)=New();var owner=s.GameState.CampaignServices005!;var target=Mon(30) with{HeldItem=ItemId.Potion};
        var reserve=Mon(31);s.Party.Add(boxed?reserve:target);s.Party.SelectActive(0);
        if(boxed)owner.Storage.PlaceFromPc005(new(0,0),target);else s.Party.Add(reserve);
        owner.Storage.PlaceFromPc005(new(1,0),Mon(32));var random=s.GameState.RandomState;
        Assert.True(service.ReleasePokemon005(boxed?null:0,boxed?new(0,0):null,target,"MAP_OLDALE_TOWN").Accepted);
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.Potion));Assert.Equal(random,s.GameState.RandomState);
        if(boxed)Assert.Null(owner.Storage.Get(new(0,0)));
        else{Assert.Null(s.Party.Slots[0]);Assert.Same(reserve,s.Party.Slots[1]);s.Party.CompactForPc005();}
        Assert.Same(reserve,s.Party.Active);Assert.Equal((byte)0,s.Party.Active!.Moves[0].CurrentPp);
        Assert.Throws<InvalidOperationException>(()=>service.ReleasePokemon005(boxed?null:0,boxed?new(0,0):null,target,"MAP_OLDALE_TOWN"));
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.Potion));
    }
    [Fact]
    public void FullPhysicalPocketAndStaleReferencesFailAtomically()
    {
        var(s,service)=New();var owner=s.GameState.CampaignServices005!;s.Party.Add(Mon(40));s.Party.SelectActive(0);
        var target=Mon(41) with{HeldItem=ItemId.Potion};owner.Storage.PlaceFromPc005(new(0,0),target);
        owner.Storage.PlaceFromPc005(new(0,1),Mon(42));Assert.True(s.GameState.Inventory.TryAdd(ItemId.Potion,30*999));
        Assert.False(service.ReleasePokemon005(null,new(0,0),target,"MAP_OLDALE_TOWN").Accepted);
        Assert.Same(target,owner.Storage.Get(new(0,0)));Assert.Equal(30*999,s.GameState.Inventory.Count(ItemId.Potion));
        owner.Storage.ReplaceFromPc005(new(0,0),target,target with{HeldItem=null});
        Assert.Throws<InvalidOperationException>(()=>service.ReleasePokemon005(null,new(0,0),target,"MAP_OLDALE_TOWN"));
        Assert.Throws<ArgumentException>(()=>service.ReviewRelease005(null,new(0,0),target,""));
    }
    [Fact]
    public void SourceMenuDefaultsToNoAndCameBackSequenceNeverPurgesThePokemon()
    {
        var(s,_)=New();s.Party.Add(Mon(50));s.Party.SelectActive(0);var owner=s.GameState.CampaignServices005!;
        var member=Mon(51);owner.Storage.PlaceFromPc005(new(0,0),member);var random=s.GameState.RandomState;
        var menu=s.Events!.Menus001!;Assert.False(menu.Execute("release-test","StorageMenu"));
        void Press(CampaignMenuCommand001 c=CampaignMenuCommand001.Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        void Release(){Press();for(int i=0;i<4;i++)Press(CampaignMenuCommand001.Down);Press();}
        Press();Release();Assert.False(menu.Snapshot.Storage!.Release!.Yes);Press();
        Assert.Null(menu.Snapshot.Storage!.Release);Assert.Same(member,owner.Storage.Get(new(0,0)));
        Release();Press(CampaignMenuCommand001.Up);Press();
        Assert.Equal("Shrink",menu.Snapshot.Storage!.Release!.Phase);
        for(int i=1;i<=120;i++){menu.TickSourceUi005();Assert.Equal(256-2*i,menu.Snapshot.Storage!.Release!.ScaleQ8);}
        menu.TickSourceUi005();Assert.Equal("ComeReleased",menu.Snapshot.Storage!.Release!.Phase);
        Assert.Same(member,owner.Storage.Get(new(0,0)));Press();Assert.Equal("Surprise",menu.Snapshot.Storage!.Release!.Phase);
        Press();Assert.Equal("Return",menu.Snapshot.Storage!.Release!.Phase);
        Assert.Equal(16,menu.Snapshot.Storage.Release.ScaleQ8);
        for(int i=1;i<=15;i++){menu.TickSourceUi005();Assert.Equal(16+16*i,menu.Snapshot.Storage!.Release!.ScaleQ8);}
        menu.TickSourceUi005();Assert.Equal("CameBack",menu.Snapshot.Storage!.Release!.Phase);
        Press();Assert.Equal("Worried",menu.Snapshot.Storage!.Release!.Phase);Press();
        Assert.Null(menu.Snapshot.Storage!.Release);Assert.Same(member,owner.Storage.Get(new(0,0)));Assert.Equal(random,s.GameState.RandomState);
    }
    [Fact]
    public void NativeActionOrderAndAcceptedSequenceCommitAtAnimationCompletion()
    {
        var(s,_)=New();s.Party.Add(Mon(60));s.Party.SelectActive(0);var owner=s.GameState.CampaignServices005!;
        var member=Mon(61);owner.Storage.PlaceFromPc005(new(0,0),member);owner.Storage.PlaceFromPc005(new(0,1),Mon(62));
        var menu=s.Events!.Menus001!;Assert.False(menu.Execute("release-test","StorageMenu"));
        void Press(CampaignMenuCommand001 c=CampaignMenuCommand001.Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        Press();Press();Assert.Equal(new[]{"MOVE","SUMMARY","WITHDRAW","MARK","RELEASE","CANCEL"},menu.Snapshot.Storage!.Actions);
        for(int i=0;i<4;i++)Press(CampaignMenuCommand001.Down);Press();Press(CampaignMenuCommand001.Up);Press();
        Press(CampaignMenuCommand001.Cancel);Assert.Equal("Shrink",menu.Snapshot.Storage!.Release!.Phase);
        for(int i=0;i<120;i++)menu.TickSourceUi005();Assert.Same(member,owner.Storage.Get(new(0,0)));
        menu.TickSourceUi005();Assert.Null(owner.Storage.Get(new(0,0)));Assert.Equal("Released",menu.Snapshot.Storage!.Release!.Phase);
        Press();Assert.Equal("Bye",menu.Snapshot.Storage!.Release!.Phase);Press();Assert.Null(menu.Snapshot.Storage!.Release);
        Assert.Equal(1,owner.Storage.Count);
    }
}
