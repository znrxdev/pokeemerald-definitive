using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class EntryItems067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,ItemId? item=null,MoveId move=MoveId.Withdraw,byte level=30,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp) with{Nickname="kept"+id};
    private static BattleState Single(PartyPokemon player,PartyPokemon foe)
    {
        var b=new BattleState(player.Pokemon,foe.Pokemon,player.Moves.Select(m=>(MoveId)m.MoveId),foe.Moves.Select(m=>(MoveId)m.MoveId));b.SwitchPlayer(player);b.SwitchOpponent(foe);return b;
    }
    [Theory]
    [InlineData(0,7,null)] [InlineData(86,8,null)] [InlineData(126,5,null)] [InlineData(128,7,128)] [InlineData(172,7,172)] [InlineData(155,8,155)]
    public void OrbUsesSourceSecondQueueAfterTheFirstEligibleMessageAndNoExtraRng(ushort ability,byte speed,int? response)
    {
        var b=Single(Mon(1,22),Mon(2,ability,ItemId.AdrenalineOrb));var rng=new Sfc32Random(40);var before=rng.Capture();var pp=b.OpponentPp[MoveId.Withdraw];var entry=b.ResolveEntryEvents067(ref rng)!;var item=Assert.Single(entry.Items!);
        Assert.Equal(ItemId.AdrenalineOrb,item.Item);Assert.Equal(1,item.Actor);Assert.Equal(0,item.TriggerActor);Assert.Equal(response,item.AfterAbility is{} a?(int?)a:null);Assert.Equal(speed,b.OpponentStages[Stat.Speed]);Assert.Null(b.OpponentHeldItem);Assert.Equal(before,rng.Capture());Assert.Equal(pp,b.OpponentPp[MoveId.Withdraw]);
        Assert.Null(b.ResolveEntryEvents067(ref rng));Assert.Same(entry,b.LastEntryPhase067);
    }
    [Theory]
    [InlineData(0,0,6)] [InlineData(39,6,6)] [InlineData(52,6,6)] [InlineData(103,6,6)] [InlineData(126,12,6)]
    public void OrbStaysHeldOnFloorBlockedDropKlutzOrContraryCap(ushort ability,byte attack,byte speed)
    {
        var b=Single(Mon(1,22),Mon(2,ability,ItemId.AdrenalineOrb));b.OpponentStages[Stat.Attack]=attack;var rng=new Sfc32Random(0);b.ResolveEntryEvents067(ref rng);Assert.Null(b.LastEntryPhase067!.Items);Assert.Equal(ItemId.AdrenalineOrb,b.OpponentHeldItem);Assert.Equal(speed,b.OpponentStages[Stat.Speed]);
    }
    [Theory]
    [InlineData(0)] [InlineData(155)]
    public void OrbConsumesOnceAtSpeedCapEvenIfSecondQueueCannotRaiseIt(ushort ability)
    {
        var b=Single(Mon(1,22),Mon(2,ability,ItemId.AdrenalineOrb));b.OpponentStages[Stat.Speed]=12;var rng=new Sfc32Random(0);var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Equal(SecondaryEffectFailure.StageAtLimit,Assert.Single(Assert.Single(entry.Items!).Changes).Failure);Assert.Null(b.OpponentHeldItem);Assert.Equal(12,b.OpponentStages[Stat.Speed]);
    }
    [Fact]
    public void SharedOrbGuardSelectsOnlyFirstHolderAcrossAllEntryAbilitiesAndResetsNextBoundary()
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,item:ItemId.AdrenalineOrb),Mon(3,22,species:SpeciesId.Treecko),Mon(4,item:ItemId.AdrenalineOrb)},playerReserves:[Mon(5,22)]);var rng=new Sfc32Random(0);var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(new[]{2,0},entry.Events.Select(e=>e.Actor));Assert.Equal(1,Assert.Single(entry.Items!).Actor);Assert.Null(b.ParticipantSnapshots()[1].Member.HeldItem);Assert.Equal(ItemId.AdrenalineOrb,b.ParticipantSnapshots()[3].Member.HeldItem);Assert.Equal(4,b.ParticipantSnapshots()[3].Stages[Stat.Attack]);
        // Singles switching exercises the same phase-local flag reset.
        var single=Single(Mon(10,22),Mon(11,item:ItemId.AdrenalineOrb));single.ResolveEntryEvents067(ref rng);single.SwitchOpponent(Mon(12,item:ItemId.AdrenalineOrb));Assert.Empty(single.ResolveEntryEvents067(ref rng)!.Events);Assert.Equal(ItemId.AdrenalineOrb,single.OpponentHeldItem);
        single.SwitchPlayer(Mon(13,22));Assert.Single(single.ResolveEntryEvents067(ref rng)!.Items!);Assert.Null(single.OpponentHeldItem);
    }
    [Fact]
    public void WhiteHerbWaitsForAllEntryIntimidatesAndRestoresInRawSpeedOrder()
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,item:ItemId.WhiteHerb,species:SpeciesId.Treecko),Mon(3,22),Mon(4,item:ItemId.WhiteHerb)});var rng=new Sfc32Random(0);var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(2,entry.Events.Count);Assert.Equal(4,entry.Events[1].Targets[0].Change.After);Assert.Equal(entry.RawSpeedOrder.Where(i=>i is 1 or 3),entry.Items!.Select(i=>i.Actor));Assert.All(entry.Items!,i=>{Assert.Equal("Entry",i.Timing);Assert.Equal(4,Assert.Single(i.Changes).Before);Assert.Equal(6,Assert.Single(i.Changes).After);});Assert.Null(b.ParticipantSnapshots()[1].Member.HeldItem);Assert.Null(b.ParticipantSnapshots()[3].Member.HeldItem);Assert.Equal(before,rng.Capture());
    }
    [Theory]
    [InlineData(0)] [InlineData(86)] [InlineData(126)]
    public void WhiteHerbAssignsNeutralDirectlyForEveryNegativeStageAndKeepsPositiveOnes(ushort ability)
    {
        var b=Single(Mon(1),Mon(2,ability,ItemId.WhiteHerb));b.OpponentStages[Stat.Attack]=1;b.OpponentStages[Stat.Speed]=9;b.OpponentStages[Stat.SpecialAttack]=4;b.OpponentAccuracyStages[AccuracyStat.Accuracy]=0;b.OpponentAccuracyStages[AccuracyStat.Evasion]=10;var rng=new Sfc32Random(0);var entry=b.ResolveEntryEvents067(ref rng)!;var item=Assert.Single(entry.Items!);
        Assert.Equal(new Stat?[]{Stat.Attack,Stat.SpecialAttack,null},item.Changes.Select(c=>c.Stat));Assert.All(item.Changes,c=>Assert.Equal(6,c.After));Assert.Equal(9,b.OpponentStages[Stat.Speed]);Assert.Equal(10,b.OpponentAccuracyStages[AccuracyStat.Evasion]);Assert.Null(b.OpponentHeldItem);
    }
    [Theory]
    [InlineData(0)] [InlineData(103)]
    public void WhiteHerbPreservesItemWithoutLossOrWhenKlutzDisablesIt(ushort ability)
    {
        var b=Single(Mon(1),Mon(2,ability,ItemId.WhiteHerb));if(ability==103)b.OpponentStages[Stat.Attack]=2;var rng=new Sfc32Random(0);Assert.Null(b.ResolveEntryEvents067(ref rng)!.Items);Assert.Equal(ItemId.WhiteHerb,b.OpponentHeldItem);
    }
    [Fact]
    public void MoveEndHerbRestoresWholeGroupAfterDefiantAndDoesNotTriggerOrbOutsideIntimidate()
    {
        var b=Single(Mon(1,move:MoveId.NobleRoar,level:100),Mon(2,128,ItemId.WhiteHerb));var rng=new Sfc32Random(40);var turn=b.ResolveTurn(MoveId.NobleRoar,ref rng,MoveId.Withdraw);var item=Assert.Single(turn.Player.StatItems!);Assert.Equal("MoveEnd",item.Timing);Assert.Equal(Stat.SpecialAttack,Assert.Single(item.Changes).Stat);Assert.Equal(9,b.OpponentStages[Stat.Attack]);Assert.Equal(6,b.OpponentStages[Stat.SpecialAttack]);Assert.Null(b.OpponentHeldItem);
        var orb=Single(Mon(3,move:MoveId.NobleRoar,level:100),Mon(4,128,ItemId.AdrenalineOrb));orb.ResolveTurn(MoveId.NobleRoar,ref rng,MoveId.Withdraw);Assert.Equal(ItemId.AdrenalineOrb,orb.OpponentHeldItem);Assert.Equal(6,orb.OpponentStages[Stat.Speed]);
    }
    [Fact]
    public void MoveEndWhiteHerbAddsNoRandomDrawsAndRunsOnlyOnceAcrossManyTurns()
    {
        var a=Single(Mon(1,move:MoveId.NobleRoar,level:100),Mon(2,item:ItemId.WhiteHerb));var b=Single(Mon(1,move:MoveId.NobleRoar,level:100),Mon(2));var rng=new Sfc32Random(40);var oracle=rng;
        var first=a.ResolveTurn(MoveId.NobleRoar,ref rng,MoveId.Withdraw);b.ResolveTurn(MoveId.NobleRoar,ref oracle,MoveId.Withdraw);Assert.Equal(oracle.Capture(),rng.Capture());Assert.Single(first.Player.StatItems!);
        var next=a.ResolveTurn(MoveId.NobleRoar,ref rng,MoveId.Withdraw);Assert.Null(next.Player.StatItems);Assert.Equal(5,a.OpponentStages[Stat.Attack]);Assert.Equal(5,a.OpponentStages[Stat.SpecialAttack]);
    }
    [Fact]
    public void LethalDamageCannotConsumeFaintedHoldersHerb()
    {
        var b=Single(Mon(1,move:MoveId.ExtremeSpeed,level:100),Mon(2,item:ItemId.WhiteHerb,hp:1));var rng=new Sfc32Random(40);b.ResolveEntryEvents067(ref rng);b.OpponentStages[Stat.Attack]=3;var turn=b.ResolveTurn(MoveId.ExtremeSpeed,ref rng,MoveId.Withdraw);Assert.Equal(BattleStatus.Won,turn.Status);Assert.Equal(ItemId.WhiteHerb,b.OpponentHeldItem);Assert.Null(turn.Player.StatItems);
    }
    [Fact]
    public void SpreadDropsRestoreBothHoldersAtOneSharedMoveEndBoundary()
    {
        var b=new BattleState(new[]{Mon(1,move:MoveId.StruggleBug),Mon(2,item:ItemId.WhiteHerb),Mon(3),Mon(4,item:ItemId.WhiteHerb)});var rng=new Sfc32Random(40);var turn=b.ResolveDoublesTurn([new(0,MoveId.StruggleBug,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(2,action.StatItems!.Count);Assert.All(action.StatItems!,i=>Assert.Equal(Stat.SpecialAttack,Assert.Single(i.Changes).Stat));Assert.All(new[]{1,3},i=>{Assert.Equal(6,turn.Participants[i].Stages[Stat.SpecialAttack]);Assert.Null(turn.Participants[i].Member.HeldItem);});Assert.All(action.SpreadEffects!,t=>Assert.Equal(5,Assert.Single(t.Effects).Changes!.Single().After));
    }
}
