using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class KnockoutAbilityTests
{
    private const ushort Moxie = SourceSpeciesAbilityRules110.Moxie;
    private static readonly SpeciesId Mightyena = (SpeciesId)262;

    private static PartyPokemon Member(uint id, MoveId move = MoveId.Withdraw, ushort? hp = null,
        ushort ability = 0, byte level = 30, SpeciesId species = SpeciesId.Mudkip)
    {
        var experience = ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level);
        var pokemon = new PersistentPokemon(species, level, experience, NatureId.Hardy,
            IndividualValues.Max, new(), ability);
        byte pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(id, pokemon, [new((int)move, pp, pp)], currentHp: hp);
    }

    private sealed class WithdrawPolicy : ITrainerActionPolicy
    {
        public MoveId SelectMove(BattleState battle) => MoveId.Withdraw;
    }

    private static TrainerBattleSession TrainerDuel(MoveId move, ushort? targetHp, bool reserve)
    {
        var player = new PartyState([Member(1, move, ability: Moxie, species: Mightyena)]);
        var foe = Member(2, hp: targetHp);
        var foes = new PartyState(reserve ? [foe, Member(3, hp: 1)] : [foe]);
        player.SelectActive(0);
        foes.SelectActive(0);
        var state = new Sfc32Random(1).Capture();
        return new(player, new TrainerPartyProjection(foes, state, state, "Controlled party fixture"),
            new WithdrawPolicy());
    }

    [Theory]
    [InlineData(true, 6, 7)]
    [InlineData(true, 12, 12)]
    [InlineData(false, 6, 6)]
    public void DirectKoBoostsOnlyWithAReserveAndRoomForTheStage(bool reserve, byte before, byte after)
    {
        var session = TrainerDuel(MoveId.Tackle, 1, reserve);
        session.Battle.PlayerStages[Stat.Attack] = before;
        var random = new Sfc32Random(17);

        var action = session.ResolveTurn(MoveId.Tackle, ref random).Player;

        Assert.Equal(after, session.Battle.PlayerStages[Stat.Attack]);
        Assert.Equal(reserve ? TrainerBattlePhase.Active : TrainerBattlePhase.Won, session.Phase);
        if (after > before)
        {
            var boost = Assert.IsType<KnockoutAbilityBoost>(action.KnockoutBoost);
            Assert.Equal(new(0, Moxie, new(Stat.Attack, null, 1, before, after)), boost);
            Assert.Equal(1, session.TrainerActiveSlot);
            var final = session.ResolveTurn(MoveId.Tackle, ref random).Player;
            Assert.Null(final.KnockoutBoost);
            Assert.Equal(after, session.Battle.PlayerStages[Stat.Attack]);
        }
        else Assert.Null(action.KnockoutBoost);
    }

    [Fact]
    public void TwoHitMoveRaisesAttackOnceAfterTheLastHit()
    {
        var calibration = TrainerDuel(MoveId.DoubleKick, null, true);
        var random = new Sfc32Random(1);
        var first = calibration.ResolveTurn(MoveId.DoubleKick, ref random).Player.FixedStrikes!.Strikes[0];
        Assert.True(first.TargetHpAfter > 1);
        ushort targetHp = (ushort)(first.TargetHpBefore - first.TargetHpAfter + 1);
        var session = TrainerDuel(MoveId.DoubleKick, targetHp, true);
        random = new Sfc32Random(1);

        var action = session.ResolveTurn(MoveId.DoubleKick, ref random).Player;

        Assert.Collection(action.FixedStrikes!.Strikes, hit => Assert.Equal(1, hit.TargetHpAfter),
            hit => Assert.Equal(0, hit.TargetHpAfter));
        Assert.All(action.FixedStrikes.Strikes, hit => Assert.Null(hit.Result.KnockoutBoost));
        Assert.Equal(1, action.KnockoutBoost!.Change.Delta);
        Assert.Equal(7, session.Battle.PlayerStages[Stat.Attack]);
    }

    [Theory]
    [InlineData(true, true, 3, 9)]
    [InlineData(true, false, 1, 7)]
    [InlineData(false, true, 0, 6)]
    public void SpreadCountsDirectKnockoutsIncludingAnAllyOnlyWhileBattleContinues(
        bool reserve, bool weakFoes, int boost, int expectedAttack)
    {
        static DoublesTurn067 Resolve(bool reserve, bool weakFoes, ushort ability)
        {
            ushort? foeHp = weakFoes ? (ushort)1 : null;
            var battle = new BattleState([
                Member(1, MoveId.PetalBlizzard, ability: ability, level: 40, species: Mightyena),
                Member(2, hp: foeHp, level: foeHp.HasValue ? (byte)25 : (byte)100),
                Member(3, hp: 1),
                Member(4, hp: foeHp, level: foeHp.HasValue ? (byte)25 : (byte)100)
            ], opponentReserves: reserve ? [Member(5)] : []);
            var random = new Sfc32Random(40);
            return battle.ResolveDoublesTurn([new(0, MoveId.PetalBlizzard, 1),
                new(1, MoveId.Withdraw, 1), new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random);
        }

        var turn = Resolve(reserve, weakFoes, Moxie);
        var control = Resolve(reserve, weakFoes, 0);
        var attack = turn.Actions.Single(a => a.Actor == 0).Result;
        var baseline = control.Actions.Single(a => a.Actor == 0).Result;
        Assert.Equal(baseline.SpreadTargets!.ToArray(), attack.SpreadTargets!.ToArray());
        Assert.Equal(control.RandomState, turn.RandomState);
        Assert.Equal(boost, attack.KnockoutBoost?.Change.Delta ?? 0);
        Assert.Equal(expectedAttack, turn.Participants[0].Stages[Stat.Attack]);
        Assert.Equal(reserve ? BattleStatus.AwaitingAction : BattleStatus.Won, turn.Status);
    }

    [Fact]
    public void AnAllysAttackAndEndTurnPoisonDoNotTriggerMoxie()
    {
        var battle = new BattleState([
            Member(1, MoveId.Growl, ability: Moxie, species: Mightyena),
            Member(2, hp: 1),
            Member(3, MoveId.QuickAttack),
            Member(4, hp: 1) with { Status = new(PrimaryStatusCondition.Poison) }
        ], opponentReserves: [Member(5)]);
        var random = new Sfc32Random(17);

        var turn = battle.ResolveDoublesTurn([new(0, MoveId.Growl, 1), new(1, MoveId.Withdraw, 1),
            new(2, MoveId.QuickAttack, 1), new(3, MoveId.Withdraw, 3)], ref random);

        Assert.True(turn.Participants[1].Member.IsFainted);
        Assert.True(turn.Participants[3].Member.IsFainted);
        Assert.All(turn.Actions, action => Assert.Null(action.Result.KnockoutBoost));
        Assert.Equal(6, turn.Participants[0].Stages[Stat.Attack]);
    }

    [Fact]
    public void AHolderThatFaintsFromRecoilDoesNotBoostWhenBothTeamsHaveReserves()
    {
        var weak = Member(1, MoveId.Tackle, hp: 1, ability: Moxie, species: Mightyena) with
        {
            Moves = [new((int)MoveId.Tackle, 0, 35)]
        };
        var party = new PartyState([weak, Member(2)]);
        var foes = new PartyState([Member(3, hp: 1), Member(4)]);
        party.SelectActive(0);
        foes.SelectActive(0);
        var random = new Sfc32Random(17);
        var state = random.Capture();
        var session = new TrainerBattleSession(party, new TrainerPartyProjection(foes, state, state,
            "Controlled party fixture"), new WithdrawPolicy());

        var turn = session.ResolveTurn(MoveId.Struggle, ref random);

        Assert.Equal(BattleStatus.Draw, turn.Status);
        Assert.Equal(TrainerBattlePhase.AwaitingSimultaneousReplacement, session.Phase);
        Assert.Null(turn.Player.KnockoutBoost);
        Assert.Equal(6, session.Battle.PlayerStages[Stat.Attack]);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(290)]
    public void UnreviewedSuppressionAndBoostCopyRejectBeforeACommittedMove(ushort otherAbility)
    {
        var user = Member(1, MoveId.Tackle, ability: Moxie, species: Mightyena);
        var foe = Member(2, ability: otherAbility);
        var battle = new BattleState(user.Pokemon, foe.Pokemon, [MoveId.Tackle], [MoveId.Withdraw]);
        var random = new Sfc32Random(12);
        var before = random.Capture();

        Assert.Throws<NotSupportedException>(() => battle.ResolveTurn(MoveId.Tackle, ref random, MoveId.Withdraw));

        Assert.Equal(before, random.Capture());
        Assert.Equal(35, battle.PlayerPp[MoveId.Tackle]);
        Assert.Equal(6, battle.PlayerStages[Stat.Attack]);
        Assert.Equal(BattleStatus.AwaitingAction, battle.Status);
    }
}
