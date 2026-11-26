using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BideTests
{
    private static PartyPokemon Member(uint personality, SpeciesId species, byte level, MoveId[] moves,
        ushort ability = 0, byte? bidePp = null, ushort? hp = null, PrimaryStatusCondition condition = PrimaryStatusCondition.None)
    {
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);
        return PartyPokemon.Create(personality, pokemon, moves.Select(id =>
        {
            byte maximum = MoveCatalog.Get(id).Pp;
            return new MoveState((int)id, id == MoveId.Bide && bidePp.HasValue ? bidePp.Value : maximum, maximum);
        }), currentHp: hp) with { Status = new(condition) };
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon opponent)
    {
        var battle = new BattleState(player.Pokemon, opponent.Pokemon, player.Moves.Select(m => (MoveId)m.MoveId),
            opponent.Moves.Select(m => (MoveId)m.MoveId), deferVictoryRewards: true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(opponent);
        return battle;
    }

    [Fact]
    public void BideRetaliatesWithDoubleTheTakenDamageAndRunsAtZeroPpAfterItsFirstUse()
    {
        var user = Member(1, SpeciesId.Mudkip, 35, [MoveId.Bide, MoveId.Tackle], bidePp: 1);
        var foe = Member(2, SpeciesId.Poochyena, 25, [MoveId.Tackle], ability: 46);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(19);
        Assert.Equal(15, SourceProgressionRules067.Learnset(SpeciesId.Mudkip).Single(move => move.Move == MoveId.Bide).Level);

        var first = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        Assert.Equal(new BideAction(BidePhase.Setup, 0), first.Player.Bide);
        Assert.Equal(0, battle.PlayerPp[MoveId.Bide]); // self-target initial move against Pressure
        Assert.Equal(MoveId.Bide, battle.RequiredMove(true));
        Assert.False(battle.PlayerAirborne002);
        Assert.Equal(new[] { MoveId.Bide }, battle.PlayerActionMoves);
        var before = random.Capture();
        Assert.Throws<InvalidOperationException>(() => battle.ResolveTurn(MoveId.Tackle, ref random, MoveId.Tackle));
        Assert.Throws<InvalidOperationException>(() => battle.ValidateVoluntarySwitch002());
        Assert.Equal(before, random.Capture());

        var second = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        Assert.Equal((uint)(user.CurrentHp - first.PlayerHp), second.Player.Bide!.StoredDamage);
        Assert.Equal(BidePhase.Storing, second.Player.Bide.Phase);

        uint taken = (uint)(user.CurrentHp - second.PlayerHp);
        var third = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        Assert.Equal(new BideAction(BidePhase.Released, taken, 1, foe.CurrentHp), third.Player.Bide);
        Assert.Equal(taken * 2, third.Player.Damage!.Value.Damage);
        Assert.Null(third.Player.Critical);
        Assert.Null(third.Player.Accuracy);
        Assert.Equal(100, third.Player.Damage.Value.RollPercent);
        Assert.Equal(foe.CurrentHp - taken * 2, (long)third.OpponentHp);
        Assert.Null(battle.RequiredMove(true));
        Assert.Equal(0, battle.PlayerPp[MoveId.Bide]);
    }

    [Theory]
    [InlineData(SpeciesId.Nosepass, MoveId.Tackle, false, false)]
    [InlineData(SpeciesId.Duskull, MoveId.Tackle, false, true)]
    [InlineData(SpeciesId.Nosepass, MoveId.Protect, true, false)]
    public void ReleasePassesThroughResistanceButChecksImmunityAndProtect(SpeciesId species, MoveId response,
        bool protectedMove, bool immune)
    {
        var battle = Singles(Member(1, SpeciesId.Mudkip, 41, [MoveId.Bide]),
            Member(2, species, 27, [MoveId.Tackle, MoveId.Protect]));
        var random = new Sfc32Random(11);
        battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        var third = battle.ResolveTurn(MoveId.Bide, ref random, response).Player;

        Assert.Equal(BidePhase.Released, third.Bide!.Phase);
        Assert.Equal(protectedMove, third.BlockedByProtection);
        Assert.Equal(immune, third.Damage is { TypeMultiplier: 0 });
        Assert.Null(battle.RequiredMove(true));
        if (protectedMove) Assert.Null(third.Damage);
        else if (!immune)
        {
            Assert.Equal(1, third.Damage!.Value.TypeMultiplier);
            Assert.Equal(third.Bide.StoredDamage * 2, third.Damage.Value.Damage);
        }
    }

    [Fact]
    public void PoisonResidualDoesNotChargeBideOrSpendAdditionalRng()
    {
        var battle = Singles(Member(1, SpeciesId.Mudkip, 25, [MoveId.Bide], condition: PrimaryStatusCondition.Poison),
            Member(2, SpeciesId.Nosepass, 18, [MoveId.FocusEnergy]));
        var random = new Sfc32Random(12);
        var first = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FocusEnergy);
        var second = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FocusEnergy);
        Assert.True(second.PlayerHp < first.PlayerHp);
        Assert.Equal(0u, second.Player.Bide!.StoredDamage);
        var third = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FocusEnergy);
        Assert.Equal(new BideAction(BidePhase.NoEnergy, 0), third.Player.Bide);
        Assert.Null(third.Player.Damage);
        Assert.Null(battle.RequiredMove(true));
        Assert.Equal(9, battle.PlayerPp[MoveId.Bide]);
        // One initial tie, three action-order preparations and a final tie for each turn.
        Assert.Equal(10u, random.Capture().Counter - new Sfc32Random(12).Capture().Counter);
    }

    [Fact]
    public void ADirectHitThatCannotReduceHpDoesNotChargeBide()
    {
        var battle = Singles(Member(1, SpeciesId.Mudkip, 25, [MoveId.Bide], hp: 1),
            Member(2, SpeciesId.Poochyena, 19, [MoveId.FalseSwipe]));
        var random = new Sfc32Random(7);
        var setup = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FalseSwipe);
        var storing = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FalseSwipe);
        var release = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.FalseSwipe);

        Assert.All(new[] { setup, storing }, turn =>
        {
            Assert.True(turn.Opponent.Hit);
            Assert.Equal(1, turn.PlayerHp);
            Assert.Equal(0u, turn.Opponent.Damage!.Value.Damage);
        });
        Assert.Equal(BidePhase.NoEnergy, release.Player.Bide!.Phase);
        Assert.Null(release.Player.Damage);
        Assert.Null(battle.RequiredMove(true));
    }

    [Fact]
    public void FlinchEndsTheCommitmentAndASecondBideDoesNotInheritDamage()
    {
        var battle = Singles(Member(1, SpeciesId.Mudkip, 35, [MoveId.Bide, MoveId.Tackle]),
            Member(2, SpeciesId.Wurmple, 20, [MoveId.Tackle, MoveId.StringShot]));
        var random = new Sfc32Random(13);
        battle.ResolveTurn(MoveId.Bide, ref random, MoveId.Tackle);
        battle.PlayerVolatile.TryApplyFlinch(false);
        var second = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.StringShot);
        Assert.True(second.Player.PreventedByFlinch);
        Assert.Null(battle.RequiredMove(true));
        Assert.Equal(9, battle.PlayerPp[MoveId.Bide]);

        var restart = battle.ResolveTurn(MoveId.Bide, ref random, MoveId.StringShot);
        Assert.Equal(new BideAction(BidePhase.Setup, 0), restart.Player.Bide);
        battle.ResolveTurn(MoveId.Bide, ref random, MoveId.StringShot);
        Assert.Equal(BidePhase.NoEnergy, battle.ResolveTurn(MoveId.Bide, ref random, MoveId.StringShot).Player.Bide!.Phase);
        Assert.Equal(8, battle.PlayerPp[MoveId.Bide]);
    }

    [Fact]
    public void TrainerSideCanUseTheSameContinuationAndPriorityBlockAppliesOnlyOnRelease()
    {
        var battle = Singles(Member(1, SpeciesId.Wurmple, 23, [MoveId.Tackle], ability: 219),
            Member(2, SpeciesId.Mudkip, 35, [MoveId.Bide], bidePp: 1));
        var random = new Sfc32Random(17);
        var first = battle.ResolveTurn(MoveId.Tackle, ref random, MoveId.Bide);
        var second = battle.ResolveTurn(MoveId.Tackle, ref random);
        var third = battle.ResolveTurn(MoveId.Tackle, ref random);

        Assert.Equal(BidePhase.Setup, first.Opponent.Bide!.Phase);
        Assert.Equal(BidePhase.Storing, second.Opponent.Bide!.Phase);
        Assert.Equal(BidePhase.Released, third.Opponent.Bide!.Phase);
        Assert.Equal(0, third.Opponent.Bide.Blocker);
        Assert.Equal((ushort)219, third.Opponent.Bide.BlockingAbility);
        Assert.Null(third.Opponent.Damage);
        Assert.Null(battle.RequiredMove(false));
        Assert.Equal(0, battle.OpponentPp[MoveId.Bide]);
    }

    [Fact]
    public void DoublesReleaseTargetsTheLastAttackerEvenWhenThatAttackerIsAnAlly()
    {
        PartyPokemon[] party = [
            Member(1, SpeciesId.Mudkip, 38, [MoveId.Bide, MoveId.Tackle]),
            Member(2, SpeciesId.Poochyena, 23, [MoveId.Tackle, MoveId.FocusEnergy]),
            Member(3, SpeciesId.Wurmple, 10, [MoveId.Tackle, MoveId.StringShot]),
            Member(4, SpeciesId.Treecko, 25, [MoveId.FocusEnergy]),
        ];
        var reserve = Member(5, SpeciesId.Mudkip, 10, [MoveId.Tackle]);
        var battle = new BattleState(party, playerReserves: [reserve]);
        var random = new Sfc32Random(30);
        var first = battle.ResolveDoublesTurn([new(0,MoveId.Bide,0),new(1,MoveId.Tackle,0),
            new(2,MoveId.Tackle,0),new(3,MoveId.FocusEnergy,3)], ref random);
        Assert.Equal(BidePhase.Setup, first.Actions.First().Result.Bide!.Phase);
        Assert.Equal(new[] { MoveId.Bide }, battle.LegalDoublesMoves(0));
        Assert.Equal(new[] { 0 }, battle.LegalDoublesTargets(0, MoveId.Bide));
        Assert.False(battle.CanSelectDoublesSwitch067(0, reserve.Personality));

        var second = battle.ResolveDoublesTurn([new(0,MoveId.Bide,0),new(1,MoveId.Tackle,0),
            new(2,MoveId.Tackle,0),new(3,MoveId.FocusEnergy,3)], ref random);
        var third = battle.ResolveDoublesTurn([new(0,MoveId.Bide,0),new(1,MoveId.FocusEnergy,1),
            new(2,MoveId.Tackle,0),new(3,MoveId.FocusEnergy,3)], ref random);
        var release = Assert.Single(third.Actions, action => action.Actor == 0);
        uint loss = (uint)(party[0].CurrentHp - second.Participants[0].Member.CurrentHp);
        Assert.Equal(2, release.ActualTarget);
        Assert.Equal(loss, release.Result.Bide!.StoredDamage);
        Assert.Equal(loss * 2, release.Result.Damage!.Value.Damage);
        Assert.Equal(second.Participants[1].Member.CurrentHp, third.Participants[1].Member.CurrentHp);
        Assert.Equal(Math.Max(0, second.Participants[2].Member.CurrentHp - (long)(loss * 2)),
            (long)third.Participants[2].Member.CurrentHp);
        Assert.Equal(9, third.Participants[0].Member.Moves[0].CurrentPp);
    }

    [Fact]
    public void DoublesReleaseChoosesAnOpponentWhenItsLastAlliedAttackerFaints()
    {
        var ally = Member(3, SpeciesId.Wurmple, 10, [MoveId.Tackle], condition: PrimaryStatusCondition.Poison);
        ally = ally with { CurrentHp = (ushort)(2 * Math.Max(1, ally.MaxHp / 8)) };
        PartyPokemon[] party = [
            Member(1, SpeciesId.Mudkip, 42, [MoveId.Bide]),
            Member(2, SpeciesId.Poochyena, 27, [MoveId.FocusEnergy]),
            ally,
            Member(4, SpeciesId.Treecko, 27, [MoveId.FocusEnergy]),
        ];
        var battle = new BattleState(party);
        var random = new Sfc32Random(8);
        DoublesMoveChoice067[] both = [new(0,MoveId.Bide,0),new(1,MoveId.FocusEnergy,1),
            new(2,MoveId.Tackle,0),new(3,MoveId.FocusEnergy,3)];
        battle.ResolveDoublesTurn(both, ref random);
        var second = battle.ResolveDoublesTurn(both, ref random);
        Assert.True(second.Participants[2].Member.IsFainted);

        var third = battle.ResolveDoublesTurn([new(0,MoveId.Bide,0),new(1,MoveId.FocusEnergy,1),
            new(3,MoveId.FocusEnergy,3)], ref random);
        var release = Assert.Single(third.Actions, action => action.Actor == 0);
        Assert.Contains(release.ActualTarget, new[] { 1, 3 });
        Assert.Equal((uint)(party[0].CurrentHp - second.Participants[0].Member.CurrentHp), release.Result.Bide!.StoredDamage);
        Assert.Equal(release.Result.Bide.StoredDamage * 2, release.Result.Damage!.Value.Damage);
        Assert.True(third.Participants[release.ActualTarget].Member.CurrentHp < party[release.ActualTarget].CurrentHp);
    }
}
