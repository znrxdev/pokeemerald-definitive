using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class EntryEvents067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,MoveId move=MoveId.WorkUp,byte level=30,SpeciesId species=SpeciesId.Mudkip,ItemId? item=null,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    [Fact]
    public void InitialEntryAffectsBothLivingFoesOnceWithoutChangingPpHpOrRng()
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2),Mon(3),Mon(4)});var rng=new Sfc32Random(40);var before=rng.Capture();var members=JsonSerializer.Serialize(b.ParticipantSnapshots().Select(p=>p.Member));
        var entry=b.ResolveEntryEvents067(ref rng)!;var effect=Assert.Single(entry.Events);Assert.Equal(0,effect.Actor);Assert.Equal(new[]{1,3},effect.Targets.Select(t=>t.Target));Assert.All(effect.Targets,t=>Assert.Equal(5,t.Change.After));
        Assert.Equal(6,b.ParticipantSnapshots()[2].Stages[Stat.Attack]);Assert.Equal(before,entry.Before);Assert.Equal(before,entry.After);Assert.Equal(before,rng.Capture());Assert.Equal(members,JsonSerializer.Serialize(b.ParticipantSnapshots().Select(p=>p.Member)));
        Assert.Null(b.ResolveEntryEvents067(ref rng));Assert.Same(entry,b.LastEntryPhase067);Assert.Equal(5,b.ParticipantSnapshots()[1].Stages[Stat.Attack]);
    }
    [Fact]
    public void FasterEntryAbilityRunsFirstAndEqualSpeedsKeepSourcePositionOrderWithoutTieDraw()
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2),Mon(3,22,species:SpeciesId.Treecko),Mon(4)});var rng=new Sfc32Random(9);var before=rng.Capture();
        var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Equal(new[]{2,0},entry.Events.Select(e=>e.Actor));Assert.Equal(4,b.ParticipantSnapshots()[1].Stages[Stat.Attack]);Assert.Equal(before,rng.Capture());
        var equal=new BattleState(new[]{Mon(1,22),Mon(2),Mon(3,22),Mon(4)});var tie=equal.ResolveEntryEvents067(ref rng)!;Assert.Equal(new[]{0,1,2,3},tie.SpeedOrder);Assert.Equal(new[]{0,2},tie.Events.Select(e=>e.Actor));Assert.Equal(before,rng.Capture());
    }
    [Fact]
    public void EffectiveAndRawSpeedOrdersRemainDistinctAndEntryIgnoresActionPriority()
    {
        var fast=Mon(1,22,MoveId.ExtremeSpeed,species:SpeciesId.Treecko) with{Status=new(PrimaryStatusCondition.Paralysis)};
        var b=new BattleState(new[]{fast,Mon(2),Mon(3),Mon(4,22)});var rng=new Sfc32Random(4);var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(0,entry.RawSpeedOrder[0]);Assert.Equal(0,entry.SpeedOrder[^1]);Assert.Equal(new[]{3,0},entry.Events.Select(e=>e.Actor));
    }
    [Theory]
    [InlineData(39)] [InlineData(113)] [InlineData(20)] [InlineData(12)]
    public void GenEightSpecificIntimidateBlockersPrecedeClearAmulet(ushort ability)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,ability,item:ItemId.ClearAmulet),Mon(3),Mon(4)});var rng=new Sfc32Random(0);var effect=b.ResolveEntryEvents067(ref rng)!.Events.Single().Targets.Single(t=>t.Target==1);
        Assert.Equal(SecondaryEffectFailure.AbilityBlocked,effect.Change.Failure);Assert.Equal(6,effect.Change.After);
    }
    [Theory]
    [InlineData(0,5)] [InlineData(86,4)] [InlineData(126,7)] [InlineData(29,6)] [InlineData(73,6)] [InlineData(230,6)] [InlineData(52,6)]
    public void EntryReusesSharedStatRulesForSimpleContraryAndOrdinaryAttackBlockers(ushort ability,byte expected)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,ability),Mon(3),Mon(4)});var rng=new Sfc32Random(0);b.ResolveEntryEvents067(ref rng);Assert.Equal(expected,b.ParticipantSnapshots()[1].Stages[Stat.Attack]);
    }
    [Fact]
    public void ClearAmuletBlocksOrdinaryEntryAndStageFloorDoesNotWrap()
    {
        var b=new BattleState(Mon(1,22).Pokemon,Mon(2,item:ItemId.ClearAmulet).Pokemon,[MoveId.WorkUp],[MoveId.WorkUp]);var rng=new Sfc32Random(0);b.SwitchOpponent(Mon(2,item:ItemId.ClearAmulet));b.ResolveEntryEvents067(ref rng);
        Assert.Equal(SecondaryEffectFailure.ItemBlocked,b.LastEntryPhase067!.Events.Single().Targets.Single().Change.Failure);Assert.Equal(6,b.OpponentStages[Stat.Attack]);
        b.SwitchOpponent(Mon(2));b.OpponentStages[Stat.Attack]=0;b.SwitchPlayer(Mon(1,22));b.ResolveEntryEvents067(ref rng);Assert.Equal(0,b.OpponentStages[Stat.Attack]);Assert.Equal(SecondaryEffectFailure.StageAtLimit,b.LastEntryPhase067!.Events.Single().Targets.Single().Change.Failure);
    }
    [Theory]
    [InlineData(240)] [InlineData(166)] [InlineData(256)] [InlineData(290)]
    public void UnsupportedEntryReactionOrSuppressionIsRejectedBeforeAnyStatOrRngMutation(ushort ability)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,ability),Mon(3),Mon(4)});var rng=new Sfc32Random(0);var before=rng.Capture();var state=JsonSerializer.Serialize(b.ParticipantSnapshots());
        Assert.Throws<NotSupportedException>(()=>b.ResolveEntryEvents067(ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(state,JsonSerializer.Serialize(b.ParticipantSnapshots()));Assert.True(b.RequiresEntryEvents067);Assert.Null(b.LastEntryPhase067);
    }
    [Theory]
    [InlineData(769)] [InlineData(509)]
    public void UnimplementedEntryReactionItemIsNotSilentlyIgnored(ushort item)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,item:(ItemId)item),Mon(3),Mon(4)});var rng=new Sfc32Random(0);Assert.Throws<NotSupportedException>(()=>b.ResolveEntryEvents067(ref rng));Assert.All(b.ParticipantSnapshots(),p=>Assert.Equal(6,p.Stages[Stat.Attack]));
    }
    [Fact]
    public void SingleTurnUsesSameEntryPhaseBeforeDamageAndNewOpposingEntryDoesNotReactivateStayingIntimidate()
    {
        var b=new BattleState(Mon(1,22,MoveId.Tackle).Pokemon,Mon(2,move:MoveId.Tackle).Pokemon,[MoveId.Tackle],[MoveId.Tackle]);var rng=new Sfc32Random(40);
        b.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Tackle);var entry=b.LastEntryPhase067!;Assert.Equal(5,b.OpponentStages[Stat.Attack]);Assert.Equal(entry.Before,entry.After);
        b.SwitchOpponent(Mon(5,move:MoveId.Tackle));Assert.Equal(6,b.OpponentStages[Stat.Attack]);var before=rng.Capture();var next=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(new[]{1},next.Entrants);Assert.Empty(next.Events);Assert.Equal(6,b.OpponentStages[Stat.Attack]);Assert.Equal(before,rng.Capture());
        b.SwitchPlayer(Mon(6,22,MoveId.Tackle));b.ResolveEntryEvents067(ref rng);Assert.Equal(5,b.OpponentStages[Stat.Attack]);
    }
    [Fact]
    public void UnsupportedReplacementContextDoesNotCommitHalfOfABilateralPlan()
    {
        var b=new BattleState(new[]{Mon(1,240,MoveId.DazzlingGleam,100),Mon(2,hp:1),Mon(3),Mon(4,hp:1)},opponentReserves:[Mon(6,22),Mon(8)]);var rng=new Sfc32Random(40);
        b.ResolveDoublesTurn([new(0,MoveId.DazzlingGleam,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)],ref rng);var before=JsonSerializer.Serialize(b.ParticipantSnapshots());var random=rng.Capture();
        Assert.Throws<NotSupportedException>(()=>b.ReplaceDoublesFainted([new(1,6),new(3,8)]));Assert.Equal(before,JsonSerializer.Serialize(b.ParticipantSnapshots()));Assert.Equal(random,rng.Capture());Assert.Equal(2,b.DoublesReserveMembers(1).Count);Assert.Equal(new[]{1,3},b.PendingDoublesReplacementActors());
    }
}
