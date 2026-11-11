using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Rollout002Tests
{
    private static PartyPokemon Member(uint identity, SpeciesId species, byte level,
        MoveId[] moves, byte? firstPp = null, ushort? hp = null, ushort ability = 0)
    {
        var mon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);
        var slots = moves.Select((move, index) =>
        {
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, index == 0 && firstPp.HasValue ? firstPp.Value : pp, pp);
        });
        return PartyPokemon.Create(identity, mon, slots, currentHp: hp);
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon opponent)
    {
        var battle = new BattleState(player.Pokemon, opponent.Pokemon,
            player.Moves.Select(m => (MoveId)m.MoveId), opponent.Moves.Select(m => (MoveId)m.MoveId),
            deferVictoryRewards: true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(opponent);
        return battle;
    }

    [Fact]
    public void FiveHitsUseIndependentPowerDamageAndRngVectorsWithOnePp()
    {
        var player = Member(1, SpeciesId.Zigzagoon, 12, [MoveId.Rollout, MoveId.FocusEnergy], firstPp:1);
        var opponent = Member(2, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy]);
        Assert.Equal((ushort)15, player.Pokemon.CalculateStats().Attack);
        Assert.Equal((ushort)80, opponent.Pokemon.CalculateStats().Defense);
        var battle = Singles(player, opponent);
        var random = new Sfc32Random(2);

        // From the source doubling loop and floor operations for this stat pair.
        // SFC32 vectors generated independently with the turn-order prefix and
        // the ordinary accuracy, critical and damage variance samples.
        ushort[] powers = [30, 60, 120, 240, 480];
        uint[] damage = [1, 2, 3, 7, 10];
        Sfc32State[] expected =
        [
            new(1401866078,276486993,3510736341,24,1),
            new(617062320,3262109512,2917056280,30,1),
            new(925493063,4285506783,3125774815,36,1),
            new(753050865,249418677,1865140985,42,1),
            new(4220874263,2890107423,1700487719,48,1),
        ];
        ushort opponentHp = opponent.MaxHp;
        for (int i=0; i<powers.Length; i++)
        {
            var turn = battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy);
            Assert.Equal(new RolloutAction067((byte)(i+1), powers[i], i<4), turn.Player.Rollout);
            Assert.Equal(damage[i], turn.Player.Damage!.Value.Damage);
            opponentHp -= (ushort)damage[i];
            Assert.Equal(opponentHp, turn.OpponentHp);
            Assert.Equal((byte)0, battle.PlayerPp[MoveId.Rollout]);
            Assert.Equal(expected[i], random.Capture());
            Assert.Equal(i<4 ? MoveId.Rollout : (MoveId?)null, battle.RequiredMove(true));
        }
        Assert.True(battle.CanSelectMove(MoveId.FocusEnergy, true));
        Assert.False(battle.CanSelectMove(MoveId.Rollout, true));
    }

    [Fact]
    public void DefenseCurlSetsTheMultiplierEvenAtTheStageCapAndClearsOnSwitch()
    {
        var player = Member(1, SpeciesId.Zigzagoon, 12, [MoveId.DefenseCurl, MoveId.Rollout], ability:99);
        var foe = Member(2, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy, MoveId.Protect]);
        var battle = Singles(player, foe);
        battle.PlayerStages[Stat.Defense] = 12;
        var random = new Sfc32Random(2);
        var curl = battle.ResolveTurn(MoveId.DefenseCurl, ref random, MoveId.FocusEnergy);
        Assert.Equal(SecondaryEffectFailure.StageAtLimit, Assert.Single(curl.Player.SecondaryEffects!).Failure);
        Assert.Equal((byte)39, battle.PlayerPp[MoveId.DefenseCurl]);
        var opening = battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy);
        Assert.Equal(new RolloutAction067(1,60,true), opening.Player.Rollout);
        var blocked = battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.Protect);
        Assert.True(blocked.Player.BlockedByProtection);
        Assert.Equal(new RolloutAction067(2,120,false), blocked.Player.Rollout);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.Rollout]);

        battle.SwitchPlayer(Member(3, SpeciesId.Zigzagoon, 12, [MoveId.Rollout], ability:99));
        Assert.Equal(new RolloutAction067(1,30,true),
            battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy).Player.Rollout);
    }

    [Fact]
    public void RequiredOpponentMoveBypassesOrdinaryMoveChoiceEvenAtZeroPp()
    {
        var player = Member(1, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy]);
        var foe = Member(2, SpeciesId.Zigzagoon, 12, [MoveId.Rollout, MoveId.Tackle], firstPp:1, ability:99);
        var battle = Singles(player, foe);
        var random = new Sfc32Random(2);
        battle.ResolveTurn(MoveId.FocusEnergy, ref random, MoveId.Rollout);
        Assert.Equal((byte)0, battle.OpponentPp[MoveId.Rollout]);
        Assert.Equal(MoveId.Rollout, battle.RequiredMove(false));
        Assert.False(battle.CanSelectMove(MoveId.Tackle, false));
        var continued = battle.ResolveTurn(MoveId.FocusEnergy, ref random);
        Assert.Equal(MoveId.Rollout, continued.Opponent.Move);
        Assert.Equal(new RolloutAction067(2,60,true), continued.Opponent.Rollout);
        Assert.Equal((byte)0, battle.OpponentPp[MoveId.Rollout]);
    }

    [Fact]
    public void LockSurvivesOpposingReplacementAndRejectsAlternateCommandAtomically()
    {
        var player = Member(1, SpeciesId.Zigzagoon, 12, [MoveId.Rollout, MoveId.FocusEnergy], ability:99);
        var foe = Member(2, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy], hp:1);
        var battle = Singles(player, foe);
        var random = new Sfc32Random(2);
        var won = battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy);
        Assert.Equal(BattleStatus.Won, won.Status);
        var next = Member(3, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy]);
        battle.SwitchOpponent(next, forced:true);
        Assert.Equal(MoveId.Rollout, battle.RequiredMove(true));
        var before = random.Capture();
        Assert.Throws<InvalidOperationException>(() => battle.ResolveTurn(MoveId.FocusEnergy, ref random, MoveId.FocusEnergy));
        Assert.Throws<InvalidOperationException>(() => battle.SwitchPlayer(
            Member(4, SpeciesId.Zigzagoon, 12, [MoveId.FocusEnergy])));
        Assert.False(EscapeMechanics.Attempt(battle, 0, true, ref random).ConsumedTurn);
        Assert.Equal(before, random.Capture());
        Assert.Equal(next.MaxHp, battle.OpponentHp);
        Assert.Equal(new RolloutAction067(2,60,true),
            battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy).Player.Rollout);
    }

    [Fact]
    public void InitialMissAndTruantHaveDifferentAtomicBoundaries()
    {
        var foe = Member(2, SpeciesId.Mudkip, 58, [MoveId.FocusEnergy]);
        var player = Member(1, SpeciesId.Zigzagoon, 12, [MoveId.Rollout]);
        var battle = Singles(player, foe);
        var random = new Sfc32Random(25);
        var turn = battle.ResolveTurn(MoveId.Rollout, ref random, MoveId.FocusEnergy);
        Assert.False(turn.Player.Hit);
        Assert.Equal(new RolloutAction067(1,30,false), turn.Player.Rollout);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.Rollout]);
        Assert.Null(battle.RequiredMove(true));
        Assert.Equal(new Sfc32State(2854648258,3300063949,2965174493,22,1),random.Capture());

        var truant = Singles(player with { Pokemon = player.Pokemon with { AbilityId=54 } }, foe);
        var before = random.Capture();
        Assert.Throws<NotSupportedException>(() => truant.ResolveTurn(MoveId.Rollout,ref random,MoveId.FocusEnergy));
        Assert.Equal(before, random.Capture());
        Assert.Equal((byte)20, truant.PlayerPp[MoveId.Rollout]);
        Assert.Null(truant.RequiredMove(true));
    }
}
