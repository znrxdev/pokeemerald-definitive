using Emerald.Core;
using Xunit;
namespace Emerald.Battle.Tests;
public sealed class EffectSporeBoundary099Tests
{
    private static BattleState Battle(SpeciesId actor,MoveId move,ushort ability=0,ItemId? item=null)
    {
        PartyPokemon Member(uint id,SpeciesId species,byte level,MoveId selected,ushort skill,ItemId? held=null)=>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),skill),[new((int)selected,MoveCatalog.Get(selected).Pp,MoveCatalog.Get(selected).Pp)],heldItem:held);
        var player=Member(1,actor,30,move,ability,item);var foe=Member(2,SpeciesId.Shroomish,4,MoveId.Tackle,27);
        var battle=new BattleState(player.Pokemon,foe.Pokemon,[move],[MoveId.Tackle],deferVictoryRewards:true);battle.SwitchPlayer(player);battle.SwitchOpponent(foe);return battle;
    }
    [Theory][InlineData(null,0)][InlineData(ItemId.SafetyGoggles,103)][InlineData(ItemId.ProtectivePads,103)]
    public void FormerM99EligibleBoundaryIsReplacedBySourceReaction101(ItemId? item,int ability)
    {
        var battle=Battle(SpeciesId.Mudkip,MoveId.Tackle,(ushort)ability,item);var random=new Sfc32Random(1);var before=random.Capture();ushort player=battle.PlayerHp,foe=battle.OpponentHp;byte pp=battle.PlayerPp[MoveId.Tackle];
        var turn=battle.ResolveTurn(MoveId.Tackle,ref random);var reaction=Assert.Single(turn.Player.ContactReactions!);
        // Independent source SFC seed1: sixth draw completes damage; seventh=3926,
        // floor(100*3926/65536)=5 selects poison without a second chance draw.
        Assert.Equal("Applied",reaction.Reason);Assert.Equal(PrimaryStatusCondition.Poison,battle.PlayerPersistentStatus.Condition);Assert.Equal(24u,random.Capture().Counter);Assert.Equal((byte)(pp-1),battle.PlayerPp[MoveId.Tackle]);Assert.Equal(0,battle.OpponentHp);Assert.Equal(player,battle.PlayerHp);Assert.Equal(before.Counter+7,random.Capture().Counter); // No residual phase after the winning KO.
    }
    [Theory]
    [InlineData(SpeciesId.Treecko,MoveId.QuickAttack,0,null)]
    [InlineData(SpeciesId.Mudkip,MoveId.WaterGun,0,null)]
    [InlineData(SpeciesId.Mudkip,MoveId.Tackle,203,null)]
    [InlineData(SpeciesId.Mudkip,MoveId.Tackle,0,ItemId.SafetyGoggles)]
    [InlineData(SpeciesId.Mudkip,MoveId.Tackle,0,ItemId.ProtectivePads)]
    public void VerifiedNoContactOrPowderAvoidanceDoesNotAcquireAnArtificialRestriction(SpeciesId species,MoveId move,int ability,ItemId? item)
    {
        var battle=Battle(species,move,(ushort)ability,item);var random=new Sfc32Random(1);var result=battle.ResolveTurn(move,ref random);
        Assert.Equal(BattleStatus.Won,result.Status);Assert.Equal(PrimaryStatusCondition.None,battle.PlayerPersistentStatus.Condition);Assert.Equal(23u,random.Capture().Counter);
    }
}
