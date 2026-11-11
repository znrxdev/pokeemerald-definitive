using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class TrainerBattleSessionTests
{
    private static PartyPokemon Member(uint identity, SpeciesId species, byte level)
    {
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.MediumSlow(level), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);
        var moves = new[] { MoveId.Tackle, MoveId.WaterGun }
            .Select(move => new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp));
        return PartyPokemon.Create(identity, pokemon, moves);
    }

    [Fact]
    public void EddieMultiPartyBattleReplacesDefeatedTrainerMemberAndEventuallyWins()
    {
        var party = new PartyState([Member(0x50000001, SpeciesId.Mudkip, 30)]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE");
        var before = session.PlayerParty.Snapshot().Slots[0]!.Experience;

        var first = session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(0));

        Assert.Equal(BattleStatus.Won, first.Status);
        Assert.Equal(TrainerBattlePhase.Active, session.Phase);
        Assert.Equal(1, session.TrainerActiveSlot);
        Assert.True(session.TrainerParty.Snapshot().Slots[0]!.Fainted);

        TurnResult final = default;
        for (var i = 1; i < 40 && session.Phase == TrainerBattlePhase.Active; i++)
            final = session.ResolveTurn(MoveId.WaterGun, new Sfc32Random((uint)i));

        Assert.Equal(BattleStatus.Won, final.Status);
        Assert.Equal(TrainerBattlePhase.Won, session.Phase);
        Assert.True(session.PlayerParty.Snapshot().Slots[0]!.Experience > before);
    }

    [Fact]
    public void PlayerVoluntarySwitchUsesPartyIdentityAndConsumesTrainerAction()
    {
        var party = new PartyState([
            Member(0x50000001, SpeciesId.Mudkip, 30),
            Member(0x50000002, SpeciesId.Torchic, 30),
        ]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE");

        var result = session.SwitchPlayer(1, new Sfc32Random(0x1234u));

        Assert.Equal(TrainerBattlePhase.Active, session.Phase);
        Assert.Equal(1, session.PlayerActiveSlot);
        Assert.Equal((uint)0x50000002, session.PlayerParty.Active!.Personality);
        Assert.False(result.Player.Executed);
        Assert.True(result.Opponent.Executed);
    }

    [Fact]
    public void TrainerSwitchDoesNotMutatePartyWhenOpponentResponseIsUnsupported()
    {
        var party=new PartyState([Member(1,SpeciesId.Mudkip,30),Member(2,SpeciesId.Torchic,30)]);party.SelectActive(0);
        var session=new TrainerBattleSession(party,"TRAINER_EDDIE");
        session.Battle.OpponentPp.Clear();session.Battle.OpponentPp[MoveId.SelfDestruct]=20;
        var rng=new Sfc32Random(67);var before=rng.Capture();
        Assert.Throws<NotSupportedException>(()=>session.SwitchPlayer(1,ref rng));
        Assert.Equal(0,party.ActiveSlot);Assert.Equal(SpeciesId.Mudkip,session.Battle.Player.Species);Assert.Equal(before,rng.Capture());
    }

    [Fact]
    public void TrainerSpecialMoveEstimateUsesSpecialAttackStageInsteadOfPhysicalAttack()
    {
        var battle=new BattleState(Member(1,SpeciesId.Mudkip,50).Pokemon,Member(2,SpeciesId.Zigzagoon,50).Pokemon,[MoveId.Tackle],[MoveId.WaterGun]);
        var policy=new SourceBackedTrainerActionPolicy();
        int baseline=policy.Decide(battle).CandidateScores[MoveId.WaterGun];
        battle.OpponentStages[Stat.Attack]=12;
        Assert.Equal(baseline,policy.Decide(battle).CandidateScores[MoveId.WaterGun]);
        battle.OpponentStages[Stat.SpecialAttack]=12;
        Assert.True(policy.Decide(battle).CandidateScores[MoveId.WaterGun]>baseline);
    }

    [Fact]
    public void TrainerSelfFaintDuringPlayerSwitchStillProcessesDefeatAndReserve()
    {
        var party=new PartyState([Member(1,SpeciesId.Mudkip,30),Member(2,SpeciesId.Torchic,30)]);party.SelectActive(0);
        var session=new TrainerBattleSession(party,"TRAINER_RICK");var active=session.TrainerParty.Active!;
        session.Battle.SwitchOpponent(active with{CurrentHp=1});
        foreach(var move in session.Battle.OpponentPp.Keys.ToArray())session.Battle.OpponentPp[move]=0;
        var rng=new Sfc32Random(67);var turn=session.SwitchPlayer(1,ref rng);
        Assert.Equal(MoveId.Struggle,turn.Opponent.Move);Assert.Equal(BattleStatus.Won,turn.Status);
        Assert.Equal(1,session.TrainerActiveSlot);Assert.Equal(TrainerBattlePhase.Active,session.Phase);
        Assert.True(session.TrainerParty.Slots[0]!.IsFainted);Assert.Single(session.ExperienceAwardedByTrainerSlot);
    }

    [Fact]
    public void SimultaneousFaintDoesNotIncorrectlyAdvanceOrPayTrainerReward()
    {
        var party=new PartyState([Member(1,SpeciesId.Mudkip,30)]);party.SelectActive(0);
        var session=new TrainerBattleSession(party,"TRAINER_RICK");
        session.Battle.SwitchPlayer(party.Active! with{CurrentHp=1,Moves=[new MoveState((int)MoveId.Tackle,0,35)]});
        session.Battle.SwitchOpponent(session.TrainerParty.Active! with{CurrentHp=1});
        var rng=new Sfc32Random(67);var turn=session.ResolveTurn(MoveId.Struggle,ref rng);
        Assert.Equal(BattleStatus.Draw,turn.Status);Assert.Equal(TrainerBattlePhase.Lost,session.Phase);
        Assert.Empty(session.ExperienceAwardedByTrainerSlot);Assert.True(party.Active!.IsFainted);
    }

    [Fact]
    public void TrainerBattleInstantiatesSourceBackedRoute102Rick()
    {
        var party = new PartyState([Member(0x50000001, SpeciesId.Mudkip, 30)]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_RICK");
        Assert.Equal(2, session.TrainerParty.Count);
        Assert.All(session.TrainerParty.Slots.Where(slot => slot is not null), slot => Assert.Equal(SpeciesId.Wurmple, slot!.Pokemon.Species));
    }

    [Fact]
    public void SourceBackedPolicyUsesBasicTrainerFlagsAndPrefersHeadbutt()
    {
        var party = new PartyState([Member(0x50000001, SpeciesId.Mudkip, 10)]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE");
        var policy = new SourceBackedTrainerActionPolicy();

        var decision = policy.Decide(session.Battle);

        Assert.Equal(TrainerAiFlags.BasicTrainer, decision.Flags);
        Assert.Equal(MoveId.Headbutt, decision.Move);
        Assert.Equal("highest-viable-score", decision.Reason);
        Assert.True(decision.CandidateScores.ContainsKey(MoveId.Growl));
        Assert.True(decision.CandidateScores[MoveId.Headbutt] > decision.CandidateScores[MoveId.SandAttack]);
    }

    [Fact]
    public void TrainerSessionUsesPolicySelectedMoveAndConsumesItsPp()
    {
        var party = new PartyState([Member(0x50000001, SpeciesId.Mudkip, 5)]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE");
        var before = session.Battle.OpponentPp[MoveId.Headbutt];

        session.ResolveTurn(MoveId.Tackle, new Sfc32Random(0));

        Assert.Equal(before - 1, session.Battle.OpponentPp[MoveId.Headbutt]);
    }

    [Fact]
    public void TrainerRewardsAreAppliedOncePerDefeatedMemberUsingConfiguredScaledFormula()
    {
        var party = new PartyState([Member(0x50000001, SpeciesId.Mudkip, 30)]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE");
        var before = session.PlayerParty.Snapshot().Slots[0]!.Experience;

        // Rewards are tied to genuine knockouts, not a guessed number of random damage rolls.
        var random=new Sfc32Random(0);uint? firstExperience=null;
        for(int turns=0;turns<20&&session.Phase==TrainerBattlePhase.Active;turns++)
        {
            session.ResolveTurn(MoveId.WaterGun,ref random);
            if(firstExperience is null&&session.ExperienceAwardedByTrainerSlot.ContainsKey(0))firstExperience=session.PlayerParty.Snapshot().Slots[0]!.Experience;
        }
        Assert.Equal(TrainerBattlePhase.Won,session.Phase);Assert.NotNull(firstExperience);
        var afterFirst=firstExperience.Value;
        var afterFinal = session.PlayerParty.Snapshot().Slots[0]!.Experience;

        // Independent source arithmetic, not session-derived expectations:
        // floor(floor(156*4915/4096)*2225/5357)+1 =78;
        // floor(floor(179*4915/4096)*2858/5866)+1 =105.
        Assert.Equal(78u, session.ExperienceAwardedByTrainerSlot[0]);
        Assert.Equal(105u, session.ExperienceAwardedByTrainerSlot[1]);
        Assert.Equal(183u, session.ExperienceAwardedByTrainerSlot.Values.Aggregate(0u, (total, value) => total + value));
        Assert.Equal(78u, afterFirst - before);
        Assert.Equal(183u, afterFinal - before);
        Assert.Equal((ushort)2,session.PlayerParty.Active!.Pokemon.EVs.Speed);
    }

    [Fact]
    public void InactiveParticipantReceivesLevelUpStatsAndLearnsSourceBackedMove()
    {
        var reservePokemon = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var reserve = PartyPokemon.Create(0x50000002, reservePokemon,
            [new MoveState((int)MoveId.Tackle, MoveCatalog.Get(MoveId.Tackle).Pp, MoveCatalog.Get(MoveId.Tackle).Pp),
             new MoveState((int)MoveId.WaterGun, 3, MoveCatalog.Get(MoveId.WaterGun).Pp)]);
        var party = new PartyState([
            Member(0x50000001, SpeciesId.Mudkip, 30),
            reserve,
        ]);
        party.SelectActive(0);
        var learnset = new[] { new LevelUpMove(6, MoveId.MudSlap), new LevelUpMove(7, MoveId.Waterfall) };
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE", playerLevelUpLearnset: learnset);

        session.SwitchPlayer(1, new Sfc32Random(0x100u));
        session.SwitchPlayer(0, new Sfc32Random(0x101u));
        var before = session.PlayerParty.Snapshot().Slots[1]!;

        session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(0));
        var afterFirst = session.PlayerParty.Snapshot().Slots[1]!;

        // Recipient Lv5 uses scale29=1132: floor(156*2225/1132)+1=307.
        Assert.Equal((byte)9, afterFirst.Level);
        Assert.Equal(before.Experience + 307u, afterFirst.Experience);
        Assert.True(afterFirst.MaxHp > before.MaxHp);
        Assert.Equal((byte)3, afterFirst.Moves.Single(move => move.MoveId == (int)MoveId.WaterGun).CurrentPp);
        Assert.Contains(afterFirst.Moves, move => move.MoveId == (int)MoveId.MudSlap);
        Assert.Contains(afterFirst.Moves, move => move.MoveId == (int)MoveId.Waterfall);
        Assert.Empty(session.PendingInactiveMoveLearning);
    }

    [Fact]
    public void InactiveFullMovesetPreservesPendingLearningUntilExplicitReplacement()
    {
        var fullMoves = new[] { MoveId.Tackle, MoveId.WaterGun, MoveId.Growl, MoveId.Leer }
            .Select(move => new MoveState((int)move, move == MoveId.WaterGun ? (byte)3 : MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp));
        var pokemon = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);
        var reserve = PartyPokemon.Create(0x50000002, pokemon, fullMoves);
        var active = Member(0x50000001, SpeciesId.Mudkip, 30);
        var party = new PartyState([active, reserve]);
        party.SelectActive(0);
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE",
            playerLevelUpLearnset: [new LevelUpMove(6, MoveId.MudSlap)]);

        // Isolate inactive learning from random critical KOs during the switch-in.
        foreach(var move in session.Battle.OpponentPp.Keys.Where(m=>MoveCatalog.Get(m).Category!=MoveCategory.Status))
            session.Battle.OpponentPp[move]=0;
        session.SwitchPlayer(1, new Sfc32Random(0x200u));
        session.SwitchPlayer(0, new Sfc32Random(0x201u));
        session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(0));

        Assert.Equal(MoveLearningStatus.Pending, session.PendingInactiveMoveLearning[1]);
        Assert.Equal(TrainerBattlePhase.AwaitingMoveLearning, session.Phase);
        Assert.Throws<InvalidOperationException>(() => session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(1)));
        Assert.DoesNotContain(session.PlayerParty.Snapshot().Slots[1]!.Moves, move => move.MoveId == (int)MoveId.MudSlap);

        Assert.Equal(MoveLearningStatus.Completed, session.ResolveInactiveMoveLearning(1, replacementSlot: 0));
        Assert.Contains(session.PlayerParty.Snapshot().Slots[1]!.Moves, move => move.MoveId == (int)MoveId.MudSlap);
        Assert.Equal((byte)3, session.PlayerParty.Snapshot().Slots[1]!.Moves.Single(move => move.MoveId == (int)MoveId.WaterGun).CurrentPp);
        Assert.Empty(session.PendingInactiveMoveLearning);
    }

}
