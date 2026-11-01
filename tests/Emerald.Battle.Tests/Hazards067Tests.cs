using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class Hazards067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ItemId? item=null,byte level=30,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp,heldItem:item);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {
        var battle=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));battle.SwitchPlayer(a);battle.SwitchOpponent(b);return battle;
    }
    private static DoublesMoveChoice067[] Choices(BattleState b)=>b.ParticipantSnapshots().Where(p=>!p.Member.IsFainted).Select(p=>new DoublesMoveChoice067(p.Id,p.Id==0?MoveId.Spikes:MoveId.Withdraw,p.Id==0?1:p.Id)).ToArray();
    [Fact]
    public void SpikesUsesOpposingFieldSourceCapAndFailureStillConsumesPpWithoutAccuracyDraw()
    {
        var b=Single(Mon(1,MoveId.Spikes),Mon(2));var rng=new Sfc32Random(40);for(int i=1;i<=4;i++)
        {
            var turn=b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);Assert.Equal(Math.Min(i,3),b.SpikesLayers067(1));Assert.Equal(0,b.SpikesLayers067(0));Assert.Null(turn.Player.Accuracy);Assert.Equal(i<=3,turn.Player.Hazard!.Applied);Assert.Equal(20-i,b.PlayerPp[MoveId.Spikes]);
        }
    }
    [Fact]
    public void LayerFractionsFloorAndMinimumMatchIndependentIntegerVectors()
    {
        foreach(byte layers in new byte[]{1,2,3})for(ushort hp=1;hp<=512;hp++)Assert.Equal(Math.Max(1,hp/(layers==1?8:layers==2?6:4)),SourceHazardRules067.Damage(hp,layers));
    }
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void OnlyNewEntrantsTakeLayerDamageOnceWithNoPpOrRngCost(byte layers)
    {
        var b=Single(Mon(1,MoveId.Spikes),Mon(2));var rng=new Sfc32Random(40);for(int i=0;i<layers;i++)b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);
        var member=Mon(3);var hp=member.CurrentHp;b.SwitchOpponent(member);var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;var hazard=Assert.Single(entry.Hazards!);
        Assert.Equal(hp-Math.Max(1,hp/(layers==1?8:layers==2?6:4)),b.OpponentHp);Assert.Equal(before,rng.Capture());Assert.Equal(before,entry.After);Assert.Equal(hazard.HpAfter,b.OpponentHp);Assert.Equal(40,b.OpponentPp[MoveId.Withdraw]);Assert.Null(b.ResolveEntryEvents067(ref rng));Assert.Equal(hazard.HpAfter,b.OpponentHp);
    }
    [Theory]
    [InlineData(98,null,SpeciesId.Mudkip,"MagicGuard")] [InlineData(26,null,SpeciesId.Mudkip,"Ungrounded")] [InlineData(313,null,SpeciesId.Mudkip,"Ungrounded")] [InlineData(0,ItemId.HeavyDutyBoots,SpeciesId.Mudkip,"HeavyDutyBoots")] [InlineData(0,null,SpeciesId.Wingull,"Ungrounded")]
    public void SourceGroundingGuardAndBootsPreventDamage(ushort ability,ItemId? item,SpeciesId species,string reason)
    {
        var b=Single(Mon(1,MoveId.Spikes),Mon(2));var rng=new Sfc32Random(40);b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);var incoming=Mon(3,ability:ability,item:item,species:species);b.SwitchOpponent(incoming);var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Equal(incoming.CurrentHp,b.OpponentHp);Assert.Equal(reason,Assert.Single(entry.Hazards!).Reason);Assert.Equal(item,b.OpponentHeldItem);
    }
    [Fact]
    public void KlutzDisablesBootsAndSturdyDoesNotPreventPassiveEntryKnockoutOrDrawSurvivalRng()
    {
        var b=Single(Mon(1,MoveId.Spikes),Mon(2));var rng=new Sfc32Random(40);b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);b.SwitchOpponent(Mon(3,ability:103,item:ItemId.HeavyDutyBoots));var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Equal("Applied",Assert.Single(entry.Hazards!).Reason);Assert.True(b.OpponentHp<Mon(3).MaxHp);Assert.Equal(ItemId.HeavyDutyBoots,b.OpponentHeldItem);
        b.SwitchOpponent(Mon(4,ability:5,hp:1));var before=rng.Capture();b.ResolveEntryEvents067(ref rng);Assert.Equal(0,b.OpponentHp);Assert.Equal(BattleStatus.Won,b.Status);Assert.Equal(before,rng.Capture());
    }
    [Fact]
    public void EntryKnockoutPrecedesIntimidateAndDoesNotConsumeTheFaintedHoldersHerb()
    {
        var b=Single(Mon(1,MoveId.Spikes),Mon(2));var rng=new Sfc32Random(40);b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);b.SwitchOpponent(Mon(3,ability:22,item:ItemId.WhiteHerb,hp:1));var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(0,b.OpponentHp);Assert.Empty(entry.Events);Assert.Null(entry.Items);Assert.Equal(6,b.PlayerStages[Stat.Attack]);Assert.Equal(ItemId.WhiteHerb,b.OpponentHeldItem);Assert.Equal(before,rng.Capture());
    }
    [Fact]
    public void BothPressureFoesChargePpForOneFieldPlacementAndNoExtraTargetExecution()
    {
        var b=new BattleState(new[]{Mon(1,MoveId.Spikes),Mon(2,ability:46),Mon(3),Mon(4,ability:46)});var rng=new Sfc32Random(40);var turn=b.ResolveDoublesTurn(Choices(b),ref rng);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(17,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(1,b.SpikesLayers067(1));Assert.NotNull(action.Hazard);Assert.Null(action.Accuracy);Assert.Null(action.SpreadTargets);Assert.Equal(4,turn.Actions.Count);
    }
    [Theory]
    [InlineData(156)] [InlineData(256)]
    public void UnimplementedReflectionOrSuppressionRejectsWholeChoiceSetBeforeRngOrPp(ushort ability)
    {
        var b=new BattleState(new[]{Mon(1,MoveId.Spikes),Mon(2,ability:ability),Mon(3),Mon(4)});var rng=new Sfc32Random(40);var before=rng.Capture();var state=JsonSerializer.Serialize(b.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>b.ResolveDoublesTurn(Choices(b),ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(state,JsonSerializer.Serialize(b.ParticipantSnapshots()));Assert.Equal(0,b.SpikesLayers067(1));
    }
    [Theory]
    [InlineData(193)] [InlineData(194)]
    public void UnsupportedEmergencyEntryCannotCommitOneOfTwoReplacements(ushort ability)
    {
        var b=new BattleState(new[]{Mon(1,MoveId.Spikes),Mon(2,hp:1) with{Status=new(PrimaryStatusCondition.Poison)},Mon(3),Mon(4,hp:1) with{Status=new(PrimaryStatusCondition.Poison)}},opponentReserves:[Mon(6,ability:ability),Mon(8)]);var rng=new Sfc32Random(40);b.ResolveDoublesTurn(Choices(b),ref rng);var before=rng.Capture();var state=JsonSerializer.Serialize(b.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>b.ReplaceDoublesFainted([new(1,6),new(3,8)]));Assert.Equal(state,JsonSerializer.Serialize(b.ParticipantSnapshots()));Assert.Equal(before,rng.Capture());Assert.Equal(2,b.DoublesReserveMembers(1).Count);
    }
}
