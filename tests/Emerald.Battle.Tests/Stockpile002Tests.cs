using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Stockpile002Tests
{
    private static PartyPokemon Member(uint id, byte level, MoveId[] moves, ushort? hp=null,
        ushort ability=0, ItemId? item=null, SpeciesId species=SpeciesId.Zigzagoon)
    {
        var mon = new PersistentPokemon(species,level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,
            new(29,31,31,31,31,31),new(),ability);
        return PartyPokemon.Create(id,mon,
            moves.Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),
            currentHp:hp,heldItem:item);
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon foe)
    {
        var battle = new BattleState(player.Pokemon,foe.Pokemon,player.Moves.Select(m=>(MoveId)m.MoveId),
            foe.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(foe);
        return battle;
    }

    [Fact]
    public void ThreeStacksAndTheFailedFourthConsumePpWithoutAdditionalRng()
    {
        var battle = Singles(Member(1,58,[MoveId.Stockpile]),Member(2,58,[MoveId.FocusEnergy],ability:46));
        var random = new Sfc32Random(2);
        for(byte i=1;i<=3;i++)
        {
            var turn = battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
            var effect = Assert.IsType<StockpileEffect067>(turn.Player.Stockpile);
            Assert.True(effect.Succeeded);
            Assert.Equal(i,effect.After);
            Assert.Equal((byte)(6+i),battle.PlayerStages[Stat.Defense]);
            Assert.Equal((byte)(6+i),battle.PlayerStages[Stat.SpecialDefense]);
            Assert.Equal((byte)(20-i),battle.PlayerPp[MoveId.Stockpile]); // self target ignores Pressure
            Assert.Equal((uint)(18+3*i),random.Capture().Counter);
        }
        var failed = battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        Assert.False(failed.Player.Hit);
        Assert.False(failed.Player.Stockpile!.Succeeded);
        Assert.Equal((byte)3,failed.Player.Stockpile.After);
        Assert.Equal((byte)16,battle.PlayerPp[MoveId.Stockpile]);
        Assert.Equal((byte)9,battle.PlayerStages[Stat.Defense]);
        Assert.Equal(30u,random.Capture().Counter);
    }

    [Theory]
    [InlineData(1,32,33)]
    [InlineData(2,64,65)]
    [InlineData(3,128,128)]
    public void SwallowUsesTheSourceFractionAndRemovesBothOwnedDefenseChanges(byte stacks, ushort requested, ushort hp)
    {
        var battle = Singles(Member(1,58,[MoveId.Stockpile,MoveId.Swallow],hp:1),
            Member(2,40,[MoveId.FocusEnergy]));
        Assert.Equal((ushort)128,battle.Player.CalculateStats().Hp);
        var random = new Sfc32Random(2);
        for(int i=0;i<stacks;i++)battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        var turn = battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.Equal(hp,turn.PlayerHp);
        Assert.Equal(new MoveRecovery067(0,1,hp,requested,(ushort)(hp-1),"Swallow"),turn.Player.Recovery);
        Assert.True(turn.Player.Stockpile!.Consumed);
        Assert.Equal(stacks,turn.Player.Stockpile.Before);
        Assert.Equal((byte)0,turn.Player.Stockpile.After);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.Defense]);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Equal((byte)9,battle.PlayerPp[MoveId.Swallow]);
        Assert.Equal((uint)(21+stacks*3),random.Capture().Counter);
    }

    [Fact]
    public void FullHpSwallowStillConsumesItsStackAndOnlyTheRecordedBoost()
    {
        var battle = Singles(Member(1,58,[MoveId.Stockpile,MoveId.Swallow,MoveId.CosmicPower]),
            Member(2,40,[MoveId.FocusEnergy]));
        battle.PlayerStages[Stat.Defense]=12;
        battle.PlayerStages[Stat.SpecialDefense]=11;
        var random = new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        var consumed = battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.False(consumed.Player.Hit);
        Assert.True(consumed.Player.Stockpile!.Consumed);
        Assert.Equal(0,consumed.Player.Recovery!.Restored);
        Assert.Equal((byte)12,battle.PlayerStages[Stat.Defense]);
        Assert.Equal((byte)11,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Single(consumed.Player.Stockpile.Changes);
        var empty = battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.False(empty.Player.Stockpile!.Succeeded);
        Assert.False(empty.Player.Stockpile.Consumed);
        Assert.Null(empty.Player.Recovery);
    }

    [Theory]
    [InlineData(MoveId.Protect,false)]
    [InlineData(MoveId.FocusEnergy,true)]
    public void SpitUpConsumesOnProtectionOrGhostImmunityWithoutDamage(MoveId move, bool ghost)
    {
        var target=Member(2,58,ghost?[MoveId.FocusEnergy]:[MoveId.FocusEnergy,move],species:ghost?(SpeciesId)355:SpeciesId.Zigzagoon);
        var battle=Singles(Member(1,40,[MoveId.Stockpile,MoveId.SpitUp]),target);
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        var turn=battle.ResolveTurn(MoveId.SpitUp,ref random,move);
        Assert.True(turn.Player.Stockpile!.Consumed);
        Assert.Equal(ghost?0.0:1.0,turn.Player.Damage?.TypeMultiplier??1);
        Assert.Equal(!ghost,turn.Player.BlockedByProtection);
        Assert.Equal(target.MaxHp,turn.OpponentHp);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.Defense]);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Equal((byte)9,battle.PlayerPp[MoveId.SpitUp]);
    }

    [Fact]
    public void IndependentDamageAndRngSurviveTheStockpilePowerOverride()
    {
        var player=Member(1,20,[MoveId.Stockpile,MoveId.SpitUp]);
        var foe=Member(2,58,[MoveId.FocusEnergy]);
        Assert.Equal((ushort)23,player.Pokemon.CalculateStats().SpecialAttack);
        Assert.Equal((ushort)70,foe.Pokemon.CalculateStats().SpecialDefense);
        var battle=Singles(player,foe);
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        var turn=battle.ResolveTurn(MoveId.SpitUp,ref random,MoveId.FocusEnergy);
        // Base floor(100*23*10/70/50)+2 = 8, variance 94%, STAB 1.5.
        Assert.Equal(10u,turn.Player.Damage!.Value.Damage);
        Assert.Equal((byte)94,turn.Player.Damage.Value.RollPercent);
        Assert.Equal(new Sfc32State(1533272927,350364353,3404006219,26,1),random.Capture());
        Assert.True(turn.Player.Stockpile!.Consumed);
        var empty=battle.ResolveTurn(MoveId.SpitUp,ref random,MoveId.FocusEnergy);
        Assert.False(empty.Player.Hit);
        Assert.Null(empty.Player.Damage);
        Assert.False(empty.Player.Stockpile!.Consumed);
    }

    [Fact]
    public void FlinchKeepsTheChargesAndSwitchingClearsThem()
    {
        var battle=Singles(Member(1,40,[MoveId.Stockpile,MoveId.Swallow],hp:10),
            Member(2,58,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        battle.PlayerVolatile.TryApplyFlinch(false);
        var flinch=battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.True(flinch.Player.PreventedByFlinch);
        Assert.Null(flinch.Player.Stockpile);
        Assert.Equal((byte)10,battle.PlayerPp[MoveId.Swallow]);
        Assert.True(battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy).Player.Stockpile!.Consumed);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        battle.SwitchPlayer(Member(3,40,[MoveId.Swallow],hp:10));
        var after=battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.False(after.Player.Stockpile!.Succeeded);
        Assert.Equal((ushort)10,after.PlayerHp);
    }

    [Theory]
    [InlineData(86,8,6)]
    [InlineData(126,5,5)]
    public void SimpleAndContraryShareTheActualStatChangeAndConsumption(ushort ability, byte boosted, byte after)
    {
        var battle=Singles(Member(1,58,[MoveId.Stockpile,MoveId.Swallow],hp:10,ability:ability),
            Member(2,40,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        Assert.Equal(boosted,battle.PlayerStages[Stat.Defense]);
        Assert.Equal(boosted,battle.PlayerStages[Stat.SpecialDefense]);
        var turn=battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.True(turn.Player.Stockpile!.Consumed);
        Assert.Equal(after,battle.PlayerStages[Stat.Defense]);
        Assert.Equal(after,battle.PlayerStages[Stat.SpecialDefense]);
    }

    [Fact]
    public void ConsumingStockpileLeavesUnrelatedBoostsAndLetsWhiteHerbReactToTheActualDrop()
    {
        var battle=Singles(Member(1,58,[MoveId.Stockpile,MoveId.CosmicPower,MoveId.Swallow],hp:20,item:ItemId.WhiteHerb),
            Member(2,40,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        battle.ResolveTurn(MoveId.CosmicPower,ref random,MoveId.FocusEnergy);
        var swallow=battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        Assert.Equal((byte)7,battle.PlayerStages[Stat.Defense]);
        Assert.Equal((byte)7,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Equal(ItemId.WhiteHerb,battle.PlayerHeldItem);

        battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
        // A separately confirmed loss can lower the current stage below the
        // stored Stockpile counter. Consumption must apply its own later drop.
        battle.PlayerStages[Stat.Defense]=6;
        var afterLoss=battle.ResolveTurn(MoveId.Swallow,ref random,MoveId.FocusEnergy);
        var item=Assert.Single(afterLoss.Player.StatItems!);
        Assert.Equal(ItemId.WhiteHerb,item.Item);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.Defense]);
        Assert.Equal((byte)7,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Null(battle.PlayerHeldItem);
        Assert.True(afterLoss.Player.Stockpile!.Consumed);
    }

    [Fact]
    public void FourActiveOwnersKeepTheirOwnStacksAndChoices()
    {
        var moves=new[]{MoveId.Stockpile,MoveId.Swallow,MoveId.SpitUp};
        var battle=new BattleState([Member(1,58,moves,hp:60),Member(2,52,moves,hp:60),
            Member(3,40,moves,hp:40),Member(4,34,moves,hp:40)]);
        var random=new Sfc32Random(2);
        var first=battle.ResolveDoublesTurn(Enumerable.Range(0,4)
            .Select(id=>new DoublesMoveChoice067(id,MoveId.Stockpile,id)).ToArray(),ref random);
        Assert.All(first.Actions,action=>Assert.Equal((byte)1,action.Result.Stockpile!.After));
        var next=battle.ResolveDoublesTurn([new(0,MoveId.Swallow,0),new(1,MoveId.Stockpile,1),
            new(2,MoveId.SpitUp,3),new(3,MoveId.Swallow,3)],ref random);
        Assert.Equal((byte)2,Assert.Single(next.Actions,action=>action.Actor==1).Result.Stockpile!.After);
        Assert.True(Assert.Single(next.Actions,action=>action.Actor==0).Result.Stockpile!.Consumed);
        Assert.True(Assert.Single(next.Actions,action=>action.Actor==2).Result.Stockpile!.Consumed);
        Assert.Equal((byte)8,next.Participants[1].Stages[Stat.Defense]);
        Assert.Equal((byte)6,next.Participants[0].Stages[Stat.Defense]);
    }
}
