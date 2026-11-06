using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Route102Battle002Tests
{
    private static PartyPokemon Member(uint id, SpeciesId species, ushort ability, MoveId move, byte pp)
        => PartyPokemon.Create(id, new(species, 10, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, 10),
            NatureId.Hardy, IndividualValues.Max, new(), ability), [new((int)move, pp, pp)]);

    [Fact]
    public void VoiceInDoublesBypassesEvasionAndOnlySoundproofFoeRejectsIt()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Ralts, 28, MoveId.DisarmingVoice, 15),
            Member(2, SpeciesId.Lotad, 43, MoveId.Withdraw, 40),
            Member(3, SpeciesId.Seedot, 34, MoveId.Harden, 30),
            Member(4, SpeciesId.Lotad, 33, MoveId.Withdraw, 40)]);
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 0;
        var random = new Sfc32Random(3);
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.DisarmingVoice, 1), new(1, MoveId.Withdraw, 1),
            new(2, MoveId.Harden, 2), new(3, MoveId.Withdraw, 3)], ref random);
        var voice = turn.Actions.Single(action => action.Actor == 0).Result;
        var immune = Assert.Single(voice.TargetAbilities!);
        Assert.Equal((1, (ushort)43, false), (immune.Target, immune.Ability, immune.Absorbed));
        Assert.Equal(immune.HpBefore, immune.HpAfter);
        var hit = voice.SpreadTargets!.Single(target => target.Target == 3);
        Assert.Equal((byte)100, hit.Accuracy!.Value.EffectiveAccuracy);
        Assert.Equal((byte)0, hit.Accuracy.Value.Roll);
        Assert.True(hit.HpAfter < hit.HpBefore);
        Assert.DoesNotContain(voice.SpreadTargets!, target => target.Target == 2);
        Assert.Equal(14, turn.Participants[0].Member.Moves[0].CurrentPp);
    }

    [Fact]
    public void TraceCopiesOneFoeWithoutRngAndSurvivesOnlyUntilSwitchOut()
    {
        var tracer = Member(1, SpeciesId.Ralts, 36, MoveId.DisarmingVoice, 15);
        var mudkip = Member(2, SpeciesId.Mudkip, 67, MoveId.Tackle, 35);
        var lotad = Member(3, SpeciesId.Lotad, 33, MoveId.Absorb, 25);
        var party = new PartyState();
        party.Add(tracer);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, mudkip.Pokemon, [MoveId.Tackle]);
        var random = new Sfc32Random(7);
        var before = random.Capture();
        var trace = Assert.Single(session.ResolveEntryEvents067(ref random)!.Events);
        Assert.Equal(new TracedAbility067(1, 67), trace.Trace);
        Assert.Equal(before, random.Capture());
        Assert.Equal(67, session.Battle.Player.AbilityId);
        Assert.Equal(36, party.Active!.Pokemon.AbilityId);
        session.Battle.SwitchOpponent(lotad);
        Assert.Empty(session.ResolveEntryEvents067(ref random)!.Events);
        Assert.Equal(67, session.Battle.Player.AbilityId);
        session.Battle.SwitchPlayer(tracer);
        Assert.Equal(new TracedAbility067(1, 33), Assert.Single(session.ResolveEntryEvents067(ref random)!.Events).Trace);
        var participants = session.Battle.ParticipantSnapshots();
        Assert.Equal(36, participants[0].Member.Pokemon.AbilityId);
        Assert.Equal(lotad.Moves, participants[1].Member.Moves);
        Assert.Equal(before, random.Capture());
    }
}
