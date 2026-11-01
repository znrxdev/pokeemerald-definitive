using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class StickyWeb067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,ItemId? item=null,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)MoveId.StickyWeb,20,20),new((int)MoveId.StealthRock,20,20),new((int)MoveId.Withdraw,40,40)],heldItem:item,currentHp:hp);
    private static BattleState Field(bool web=true)
    {
        var a=Mon(1);var b=Mon(2);var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),[MoveId.Withdraw]);s.SwitchPlayer(a);s.SwitchOpponent(b);var rng=new Sfc32Random(40);if(web)s.ResolveTurn(MoveId.StickyWeb,ref rng,MoveId.Withdraw);return s;
    }
    [Fact] public void CapOnceAndNoForcePressureUnlikeOtherHazards()
    {
        var s=new BattleState(new[]{Mon(1),Mon(2,46),Mon(3),Mon(4,46)});var rng=new Sfc32Random(40);
        DoublesMoveChoice067[] choices=[new(0,MoveId.StickyWeb,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)];var first=s.ResolveDoublesTurn(choices,ref rng);var second=s.ResolveDoublesTurn(choices,ref rng);
        Assert.True(first.Actions.Single(a=>a.Actor==0).Result.Hazard!.Applied);Assert.False(second.Actions.Single(a=>a.Actor==0).Result.Hazard!.Applied);Assert.Equal(18,s.ParticipantSnapshots()[0].Member.Moves[0].CurrentPp);Assert.True(s.HasStickyWeb067(1));Assert.False(s.HasStickyWeb067(0));
    }
    [Theory] [InlineData(0,5)] [InlineData(98,5)] [InlineData(126,7)] [InlineData(86,4)]
    public void SharedStatModifiersAndMagicGuardNonDamageRule(ushort ability,byte after)
    {
        var s=Field();var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,ability));var before=rng.Capture();var e=s.ResolveEntryEvents067(ref rng)!;var hazard=Assert.Single(e.Hazards!);Assert.Equal(after,s.OpponentStages[Stat.Speed]);Assert.Equal(before,rng.Capture());Assert.Equal("Applied",hazard.Reason);Assert.Equal(hazard.HpBefore,hazard.HpAfter);
    }
    [Theory] [InlineData(29)] [InlineData(73)] [InlineData(230)] [InlineData(240)]
    public void SourceStatBlockersAndGen9MirrorArmorPreventWithoutReflection(ushort ability)
    {
        var s=Field();var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,ability));var e=s.ResolveEntryEvents067(ref rng)!;Assert.Equal("AbilityBlocked",Assert.Single(e.Hazards!).Reason);Assert.Equal(6,s.OpponentStages[Stat.Speed]);Assert.Equal(6,s.PlayerStages[Stat.Speed]);Assert.Null(e.Hazards![0].Reactions);
    }
    [Theory] [InlineData(0,6)] [InlineData(103,5)]
    public void ClearAmuletMustBeActiveToBlockWeb(ushort ability,byte speed)
    {
        var s=Field();s.SwitchOpponent(Mon(3,ability,ItemId.ClearAmulet));var rng=new Sfc32Random(40);s.ResolveEntryEvents067(ref rng);Assert.Equal(speed,s.OpponentStages[Stat.Speed]);Assert.Equal(ItemId.ClearAmulet,s.OpponentHeldItem);
    }
    [Theory] [InlineData(26,SpeciesId.Mudkip)] [InlineData(313,SpeciesId.Mudkip)] [InlineData(0,SpeciesId.Wingull)]
    public void GroundingAndBootsProtect(ushort ability,SpeciesId species)
    {
        var s=Field();var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,ability,species:species));Assert.Equal("Ungrounded",Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);s.SwitchOpponent(Mon(4,item:ItemId.HeavyDutyBoots));Assert.Equal("HeavyDutyBoots",Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);Assert.Equal(6,s.OpponentStages[Stat.Speed]);
    }
    [Theory] [InlineData(128,Stat.Attack)] [InlineData(172,Stat.SpecialAttack)]
    public void Gen9DefiantCompetitiveReactToWebSelfContextWithoutExtraRng(ushort ability,Stat boosted)
    {
        var s=Field();s.SwitchOpponent(Mon(3,ability));var rng=new Sfc32Random(40);var before=rng.Capture();var e=s.ResolveEntryEvents067(ref rng)!;var reaction=Assert.Single(Assert.Single(e.Hazards!).Reactions!);Assert.Equal(1,reaction.Actor);Assert.Equal(1,reaction.Target);Assert.Equal(8,s.OpponentStages[boosted]);Assert.Equal(5,s.OpponentStages[Stat.Speed]);Assert.Equal(before,e.After);
    }
    [Fact] public void WhiteHerbFollowsWebAndCompetitiveAndConsumesOnlyOnce()
    {
        var s=Field();s.SwitchOpponent(Mon(3,172,ItemId.WhiteHerb));var rng=new Sfc32Random(40);var e=s.ResolveEntryEvents067(ref rng)!;Assert.Equal(5,e.Hazards!.Single().StatChange!.After);Assert.Equal(8,s.OpponentStages[Stat.SpecialAttack]);Assert.Equal(6,s.OpponentStages[Stat.Speed]);Assert.Equal(ItemId.WhiteHerb,Assert.Single(e.Items!).Item);Assert.Null(s.OpponentHeldItem);Assert.Null(s.ResolveEntryEvents067(ref rng));
    }
    [Fact] public void IntimidateFollowsEntrantWebAndHerbFollowsBothInOnePhase()
    {
        var s=Field();s.SwitchOpponent(Mon(3,22,ItemId.WhiteHerb));var rng=new Sfc32Random(40);var e=s.ResolveEntryEvents067(ref rng)!;Assert.Equal("StickyWeb",e.Hazards!.Single().Hazard);Assert.Equal(1,Assert.Single(e.Events).Actor);Assert.Equal(5,s.PlayerStages[Stat.Attack]);Assert.Equal(6,s.OpponentStages[Stat.Speed]);Assert.Equal("Entry",Assert.Single(e.Items!).Timing);Assert.Equal(e.Before,e.After);
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public void PlacementOrderControlsWhetherWebActsBeforeLethalRock(bool webFirst)
    {
        var s=Field(false);var rng=new Sfc32Random(40);s.ResolveTurn(webFirst?MoveId.StickyWeb:MoveId.StealthRock,ref rng,MoveId.Withdraw);s.ResolveTurn(webFirst?MoveId.StealthRock:MoveId.StickyWeb,ref rng,MoveId.Withdraw);s.SwitchOpponent(Mon(3,128,hp:1));var e=s.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(webFirst?2:1,e.Hazards!.Count);Assert.Equal(webFirst?8:6,s.OpponentStages[Stat.Attack]);Assert.Equal(0,s.OpponentHp);Assert.Empty(e.Events);
    }
    [Fact] public void StageAtMinimumCannotTriggerDefiantAndAtCapDoesNotOverflow()
    {
        var s=Field();var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,128));s.OpponentStages[Stat.Speed]=0;var e=s.ResolveEntryEvents067(ref rng)!;Assert.Equal("StageAtLimit",e.Hazards!.Single().Reason);Assert.Null(e.Hazards![0].Reactions);
        s.SwitchOpponent(Mon(4,172));s.OpponentStages[Stat.SpecialAttack]=12;e=s.ResolveEntryEvents067(ref rng)!;Assert.Null(e.Hazards!.Single().Reactions);Assert.Equal(12,s.OpponentStages[Stat.SpecialAttack]);
    }
    [Theory] [InlineData(166)] [InlineData(290)]
    public void UnsupportedAlliedProtectionOrBoostCopyRejectsAtomically(ushort ability)
    {
        var s=Field();var before=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.SwitchOpponent(Mon(3,ability)));Assert.Equal(before,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}
