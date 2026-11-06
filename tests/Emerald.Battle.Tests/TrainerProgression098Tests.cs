using Emerald.Core;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class TrainerProgression098Tests
{
    private static PartyPokemon Member(uint id,byte level,ushort hpEv=0)
    {
        var pokemon=new PersistentPokemon(SpeciesId.Treecko,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(hpEv,0,0,0,0,0),0);
        return PartyPokemon.Create(id,pokemon,[new((int)MoveId.QuickAttack,30,30)]);
    }
    private static TrainerBattleSession Rick(PartyState players,IEnumerable<LevelUpMove>? learnset=null)
        =>new(players,"TRAINER_RICK",SourceTrainerRick067.GenerateFromVerifiedLocalState(new Sfc32Random(1).Capture()),new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove),learnset);
    [Fact]public void SourceRickAwardsScaledExpAndCappedEvOnceWithoutDrawingAdditionalRng()
    {
        var party=new PartyState([Member(100,30,251)]);party.SelectActive(0);var session=Rick(party);var random=new Sfc32Random(1);
        session.ResolveTurn(MoveId.QuickAttack,ref random);session.ResolveTurn(MoveId.QuickAttack,ref random);
        Assert.Equal(TrainerBattlePhase.Won,session.Phase);
        // floor(floor(44*4915/4096)*343/3210)+1=6 per Wurmple.
        Assert.Equal(21772u,party.Active!.Pokemon.Experience);Assert.Equal((ushort)252,party.Active.Pokemon.EVs.Hp);Assert.Equal(28,party.Active.Moves[0].CurrentPp);
        Assert.Equal(new[]{6u,6u},session.ExperienceAwards098.Select(a=>a.Experience));Assert.All(session.ExperienceAwards098,a=>Assert.Equal(0,a.PlayerSlot));
        Assert.Equal(new Sfc32State(1939708072,1841409568,119490306,29,1),random.Capture());var before=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.QuickAttack,ref random));Assert.Equal(before,random.Capture());
    }
    [Fact]public void MaxLevelStillReceivesEvButZeroExpAndNoExtraRewardOrLearning()
    {
        var party=new PartyState([Member(100,100)]);party.SelectActive(0);var session=Rick(party);var random=new Sfc32Random(1);uint exp=party.Active!.Pokemon.Experience;
        session.ResolveTurn(MoveId.QuickAttack,ref random);session.ResolveTurn(MoveId.QuickAttack,ref random);
        Assert.Equal(TrainerBattlePhase.Won,session.Phase);Assert.Equal(exp,party.Active!.Pokemon.Experience);Assert.Equal((ushort)2,party.Active.Pokemon.EVs.Hp);Assert.All(session.ExperienceAwards098,a=>Assert.Equal(0u,a.Experience));Assert.False(session.HasPendingMoveLearning);
    }
    [Fact]public void Gen9HeldShareAwardsAnUnsentMemberOnlyOncePerDefeat()
    {
        var reserve=Member(101,30) with{HeldItem=ItemId.ExpShare};
        var fainted=Member(102,30) with{HeldItem=ItemId.ExpShare,CurrentHp=0};
        var party=new PartyState([Member(100,30) with{HeldItem=ItemId.ExpShare},reserve,fainted,Member(103,30)]);
        party.SelectActive(0);
        var session=Rick(party);var random=new Sfc32Random(1);
        session.ResolveTurn(MoveId.QuickAttack,ref random);session.ResolveTurn(MoveId.QuickAttack,ref random);
        // Wurmple's base 44 is halved before the unevolved and level factors.
        // floor(floor(22*4915/4096)*343/3210)+1 = 3.
        Assert.Equal(new[]{(0,6u),(1,3u),(0,6u),(1,3u)},
            session.ExperienceAwards098.Select(a=>(a.PlayerSlot,a.Experience)));
        Assert.Equal(reserve.Pokemon.Experience+6,party.Slots[1]!.Pokemon.Experience);
        Assert.Equal(reserve.HeldItem,party.Slots[1]!.HeldItem);
        Assert.Equal(fainted,party.Slots[2]);
        Assert.Equal(Member(103,30).Pokemon,party.Slots[3]!.Pokemon);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void UnavailableInactiveLearnMoveBlocksAllRecipientRewardsBeforeCommittingAnyExpOrEv(bool fullMoves)
    {
        var inactive=Member(101,5);inactive=inactive with{Pokemon=inactive.Pokemon with{Experience=ExperienceTables.For(GrowthRate.MediumSlow,6)-1}};
        if(fullMoves)inactive=inactive with{Moves=[new((int)MoveId.QuickAttack,30,30),new((int)MoveId.Pound,35,35),new((int)MoveId.Growl,40,40),new((int)MoveId.Leer,30,30)]};
        var party=new PartyState([Member(100,30),inactive]);party.SelectActive(0);var session=Rick(party,[new(6,(MoveId)65535)]);var random=new Sfc32Random(1);
        session.SwitchPlayer(1,ref random);session.SwitchPlayer(0,ref random);
        var before=party.Slots.Select(m=>m?.Pokemon).ToArray();var pp=party.Active!.Moves[0].CurrentPp;session.ResolveTurn(MoveId.QuickAttack,ref random);
        Assert.Equal(BattleStatus.Won,session.Battle.Status);Assert.Equal(TrainerBattlePhase.AwaitingProgression,session.Phase);Assert.NotNull(session.ProgressionGap);
        Assert.Equal(before,party.Slots.Select(m=>m?.Pokemon).ToArray());Assert.Equal(pp-1,party.Active!.Moves[0].CurrentPp);Assert.Empty(session.ExperienceAwards098);Assert.Empty(session.ExperienceAwardedByTrainerSlot);Assert.Empty(session.PendingInactiveMoveLearning);
        var stopped=random.Capture();Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.QuickAttack,ref random));Assert.Equal(stopped,random.Capture());
    }
}
