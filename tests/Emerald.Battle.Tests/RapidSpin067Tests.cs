using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class RapidSpin067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)MoveId.RapidSpin,40,40),new((int)MoveId.Withdraw,40,40),new((int)MoveId.Spikes,20,20),new((int)MoveId.StealthRock,20,20)],heldItem:item,currentHp:hp);
    private static BattleState Field(bool hazards=true,ushort ability=0)
    {
        var a=Mon(1,ability);var b=hazards?Mon(2) with{Moves=new[]{MoveId.Spikes,MoveId.StealthRock,MoveId.ToxicSpikes,MoveId.StickyWeb}.Select(m=>new MoveState((int)m,20,20)).ToArray()}:Mon(2);
        var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);var rng=new Sfc32Random(40);
        foreach(var move in new[]{MoveId.StealthRock,MoveId.ToxicSpikes,MoveId.ToxicSpikes,MoveId.StickyWeb,MoveId.Spikes,MoveId.Spikes,MoveId.Spikes})s.ResolveTurn(MoveId.Withdraw,ref rng,hazards?move:MoveId.Withdraw);return s;
    }
    [Fact] public void RemovesAllOwnHazardsInNativeEnumOrderAndResetsLayersWithoutExtraRandom()
    {
        var s=Field();var control=Field(false);s.SwitchOpponent(Mon(2));control.SwitchOpponent(Mon(2));var rng=new Sfc32Random(40);var other=new Sfc32Random(40);var damage=s.ResolveTurn(MoveId.RapidSpin,ref rng,MoveId.Withdraw);var expected=control.ResolveTurn(MoveId.RapidSpin,ref other,MoveId.Withdraw);
        Assert.Equal(expected.Player.Damage,damage.Player.Damage);Assert.Equal(other.Capture(),rng.Capture());Assert.Equal(0,s.SpikesLayers067(0));Assert.Equal(0,s.ToxicSpikesLayers067(0));Assert.False(s.HasStealthRock067(0));Assert.False(s.HasStickyWeb067(0));Assert.Equal(7,s.PlayerStages[Stat.Speed]);Assert.Equal(39,s.PlayerPp[MoveId.RapidSpin]);
        var entrant=Mon(5);s.SwitchPlayer(entrant);Assert.Null(s.ResolveEntryEvents067(ref rng)!.Hazards);
    }
    [Fact] public void CleanupTraceUsesEnumOrderRatherThanPlacementAndDoesNotTouchOpposingSide()
    {
        var s=Field();var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.Spikes,ref rng,MoveId.StickyWeb);
        // Opponent is faster: its additional layer is present before Spin clears.
        s.PlayerStages[Stat.Speed]=0;var turn=s.ResolveTurn(MoveId.RapidSpin,ref rng,MoveId.Spikes);
        Assert.Equal(new[]{"Spikes","StickyWeb","ToxicSpikes","StealthRock"},turn.Player.RemovedHazards!.Select(h=>h.Hazard));Assert.Equal(new byte[]{3,1,2,1},turn.Player.RemovedHazards!.Select(h=>h.Layers));Assert.All(turn.Player.RemovedHazards!,h=>Assert.Equal(0,h.Side));Assert.Equal(1,s.SpikesLayers067(1));Assert.Equal(0,s.SpikesLayers067(0));
    }
    [Theory] [InlineData(0,7)] [InlineData(86,8)] [InlineData(126,5)]
    public void SpeedUsesSharedGuaranteedSelfAdditionalEffect(ushort ability,byte expected)
    {
        var s=Field(ability:ability);var rng=new Sfc32Random(40);s.UseMove(MoveId.RapidSpin,rng);Assert.Equal(expected,s.PlayerStages[Stat.Speed]);Assert.Single(s.LastSecondaryEffects);Assert.True(s.LastSecondaryEffects[0].Applied);Assert.Equal(0,s.SpikesLayers067(0));Assert.Equal(50,MoveCatalog.Get(MoveId.RapidSpin).Power);
    }
    [Fact] public void SpeedCapCannotPreventCleanupAndContraryHerbRestoresAfterSpin()
    {
        var s=Field();var rng=new Sfc32Random(40);s.PlayerStages[Stat.Speed]=12;s.UseMove(MoveId.RapidSpin,rng);Assert.Equal(12,s.PlayerStages[Stat.Speed]);Assert.Equal(0,s.ToxicSpikesLayers067(0));Assert.False(s.LastSecondaryEffects.Single().Applied);
        var contrary=Field(ability:126);contrary.SwitchPlayer(Mon(9,126,item:ItemId.WhiteHerb));contrary.ResolveEntryEvents067(ref rng); // Web raises Speed here; then Spin lowers it.
        contrary.PlayerStages[Stat.Speed]=6;var t=contrary.ResolveTurn(MoveId.RapidSpin,ref rng,MoveId.Spikes);Assert.Equal(6,contrary.PlayerStages[Stat.Speed]);Assert.Null(contrary.PlayerHeldItem);Assert.Single(t.Player.StatItems!);Assert.Equal(5,t.Player.SecondaryEffects!.Single().Changes!.Single().After);
    }
    [Fact] public void RealGhostTargetPreventsDamageBoostCleanupAndAccuracyCriticalRandom()
    {
        var s=Field();var control=Field();s.SwitchOpponent(Mon(3,species:SpeciesId.Duskull));control.SwitchOpponent(Mon(3,species:SpeciesId.Duskull));var rng=new Sfc32Random(40);var other=new Sfc32Random(40);var hp=s.OpponentHp;var turn=s.ResolveTurn(MoveId.RapidSpin,ref rng,MoveId.Withdraw);control.ResolveTurn(MoveId.Withdraw,ref other,MoveId.Withdraw);
        Assert.Equal(hp,s.OpponentHp);Assert.Equal(6,s.PlayerStages[Stat.Speed]);Assert.Equal(3,s.SpikesLayers067(0));Assert.True(s.HasStickyWeb067(0));Assert.Equal(other.Capture(),rng.Capture());Assert.Equal(39,s.PlayerPp[MoveId.RapidSpin]);Assert.Null(turn.Player.SecondaryEffects);Assert.Null(turn.Player.Accuracy);Assert.Null(turn.Player.Critical);Assert.Null(turn.Player.RemovedHazards);
    }
    [Fact] public void MissConsumesPpButCannotBoostOrRemoveHazards()
    {
        bool found=false;
        for(uint seed=0;seed<32&&!found;seed++)
        {
            var s=Field();s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;s.OpponentAccuracyStages[AccuracyStat.Evasion]=12;var rng=new Sfc32Random(seed);var result=s.UseMove(MoveId.RapidSpin,rng);if(result.Damage!=0)continue;found=true;
            Assert.Equal(6,s.PlayerStages[Stat.Speed]);Assert.Equal(3,s.SpikesLayers067(0));Assert.Equal(39,s.PlayerPp[MoveId.RapidSpin]);Assert.Empty(s.LastSecondaryEffects);
        }
        Assert.True(found);
    }
    [Fact] public void SleepCancelsBeforePpAndCleanup()
    {
        var s=Field();s.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,SleepTurns:3));var rng=new Sfc32Random(40);s.UseMove(MoveId.RapidSpin,rng);Assert.Equal(40,s.PlayerPp[MoveId.RapidSpin]);Assert.True(s.HasStealthRock067(0));Assert.Equal(6,s.PlayerStages[Stat.Speed]);
    }
    [Fact] public void CleanupWorksWhenTargetFaintsAndFollowingNewPlacementStartsFresh()
    {
        var s=Field();var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,hp:1));s.ResolveEntryEvents067(ref rng);s.UseMove(MoveId.RapidSpin,rng);Assert.Equal(BattleStatus.Won,s.Status);Assert.Equal(0,s.SpikesLayers067(0));s.SwitchOpponent(Mon(4) with{Moves=[new((int)MoveId.Spikes,20,20)]},forced:true);s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Spikes);Assert.Equal(1,s.SpikesLayers067(0));Assert.False(s.HasStickyWeb067(0));
    }
    [Fact] public void GhostOriginalEvProfileIsNotBasedOnLegacyDefenseYield()
    {
        var yield=SourceProgressionRules067.Yield(SpeciesId.Duskull);Assert.Equal(new EffortValues(0,0,0,0,0,1),yield);Assert.NotEmpty(SourceProgressionRules067.Learnset(SpeciesId.Duskull));
    }
}
