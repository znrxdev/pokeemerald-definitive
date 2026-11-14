using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class EvolutionScene105Tests
{
    [Theory]
    [InlineData(0x00040000u, 268)]
    [InlineData(0x00050000u, 266)]
    public void RunsTheSourceSceneCommitsAfterTheCryAndConsumesExactlyTheSprayDraws(uint pid, ushort species)
    {
        var (state, batch, scene) = Fixture(pid);
        var before = state.Party.Slots[0]!;
        var random = new Sfc32Random();
        random.Restore(state.RandomState);
        for (int draw = 0; draw < 160; draw++) random.Next16();
        bool congratulations = false, learned = false;
        for (int tick = 0; tick < 4000 && !scene.Complete; tick++)
        {
            bool effect = scene.Phase == EvolutionPhase105.Transformation &&
                scene.AnimationTick == SourceEvolutionPresentation105.ExpSoundTick;
            scene.Tick(new(scene.Cues.Count, effect, false));
            if (!batch.Committed && !scene.Complete) Assert.Same(before, state.Party.Slots[0]);
            if (scene.Phase == EvolutionPhase105.Congratulations)
            {
                congratulations = true;
                Assert.Equal((SpeciesId)species, state.Party.Slots[0]!.Pokemon.Species);
            }
            if (scene.Phase == EvolutionPhase105.Learned)
            {
                learned = true;
                Assert.Contains(state.Party.Slots[0]!.Moves, move => move.MoveId == 106);
            }
            if (scene.WaitingForConfirmation) scene.Handle(CampaignMenuCommand001.Confirm);
        }
        Assert.True(scene.Complete);
        Assert.True(congratulations);
        Assert.True(learned);
        Assert.Equal(160, scene.ExplicitDraws);
        Assert.Equal(random.Capture(), state.RandomState);
        Assert.Equal(1, scene.Cues.Count(cue => cue.Identity == "MUS_EVOLVED"));
        Assert.Equal(1, scene.Cues.Count(cue => cue.Identity == "MUS_LEVEL_UP"));
        Assert.True(batch.Complete);
    }

    [Theory]
    [InlineData(263)]
    [InlineData(668)]
    public void SourceCancelWindowKeepsTheLeveledMemberAndConsumesNoSprayDraws(int cancelTick)
    {
        var (state, batch, scene) = Fixture(0x00050000);
        var before = state.Party.Slots[0];
        var random = state.RandomState;
        for (int tick = 0; tick < 3000 && !scene.Complete; tick++)
        {
            scene.Tick(new(scene.Cues.Count, false, false),
                scene.AnimationTick + 1 == cancelTick);
            if (scene.WaitingForConfirmation) scene.Handle(CampaignMenuCommand001.Confirm);
        }
        Assert.True(scene.Complete);
        Assert.Same(before, state.Party.Slots[0]);
        Assert.Equal(random, state.RandomState);
        Assert.Equal(0, scene.ExplicitDraws);
        Assert.True(Assert.Single(batch.Results).Canceled);
        Assert.DoesNotContain(scene.Cues, cue => cue.Identity == "MUS_EVOLVED");
    }

    [Fact]
    public void AudioAcknowledgementAndCryGuardPrecedeCommitment()
    {
        var (state, batch, scene) = Fixture(0x00050000);
        scene.Tick(new(0, false, false));
        Assert.Equal(0, scene.PhaseTick);
        for (int tick = 0; tick < 2000 && scene.Phase != EvolutionPhase105.AfterAnimation; tick++)
            scene.Tick(new(scene.Cues.Count, scene.AnimationTick == 907, false));
        Assert.Equal(EvolutionPhase105.AfterAnimation, scene.Phase);
        scene.Tick(new(scene.Cues.Count, false, true));
        Assert.False(batch.Committed);
        Assert.Equal(SpeciesId.Wurmple, state.Party.Slots[0]!.Pokemon.Species);
        scene.Tick(new(scene.Cues.Count, false, false));
        Assert.True(batch.Committed);
        scene.Tick(new(scene.Cues.Count, true, false));
        Assert.False(scene.WaitingForConfirmation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FullMoveSceneUsesSummaryHmRestrictionAndOriginalReplacementSound(bool replace)
    {
        var p = new PersistentPokemon(SpeciesId.Wurmple, 7, 343, NatureId.Hardy, new(), new(), 19);
        MoveState[] moves = [new(33, 12, 40), new(81, 9, 40), new(40, 2, 35), new(57, 4, 15)];
        var member = PartyPokemon.Create(0x00050000, p, moves) with { AbilitySlot105 = 0 };
        var state = new ApplicationGameState(new([member]), new Sfc32Random(71).Capture());
        var batch = new BattleEvolutionBatch105(state, [new(0, member.Personality, SpeciesId.Wurmple, 6)]);
        var scene = new EvolutionScene105(state, batch, new(TextSpeed.Instant), "TEST", PlayerAvatar.Brendan);
        void AdvanceTo(EvolutionPhase105 phase)
        {
            for (int tick = 0; tick < 5000 && scene.Phase != phase; tick++)
            {
                scene.Tick(new(scene.Cues.Count, scene.AnimationTick == 907, false));
                if (scene.WaitingForConfirmation) scene.Handle(CampaignMenuCommand001.Confirm);
            }
            Assert.Equal(phase, scene.Phase);
        }
        AdvanceTo(EvolutionPhase105.YesNo);
        if (replace)
        {
            scene.Handle(CampaignMenuCommand001.Confirm);
            Assert.NotNull(scene.MoveSummary);
            scene.Handle(CampaignMenuCommand001.Up);
            scene.Handle(CampaignMenuCommand001.Up);
            scene.Handle(CampaignMenuCommand001.Confirm);
            Assert.Equal(EvolutionPhase105.CannotForget, scene.Phase);
            AdvanceTo(EvolutionPhase105.Summary);
            scene.Handle(CampaignMenuCommand001.Up);
            scene.Handle(CampaignMenuCommand001.Up);
            scene.Handle(CampaignMenuCommand001.Confirm);
            Assert.Equal(EvolutionPhase105.ForgetCount, scene.Phase);
        }
        else scene.Handle(CampaignMenuCommand001.Cancel);
        AdvanceTo(EvolutionPhase105.Completed);
        Assert.Equal((SpeciesId)266, state.Party.Slots[0]!.Pokemon.Species);
        Assert.Equal(moves[3], state.Party.Slots[0]!.Moves[3]);
        if (replace)
        {
            Assert.Equal(new MoveState(106, 30, 30), state.Party.Slots[0]!.Moves[1]);
            Assert.Single(scene.Cues, cue => cue.Identity == "SE_BALL_BOUNCE_1");
            Assert.Single(scene.Cues, cue => cue.Identity == "MUS_LEVEL_UP");
        }
        else Assert.Equal(moves, state.Party.Slots[0]!.Moves);
    }

    private static (ApplicationGameState, BattleEvolutionBatch105, EvolutionScene105) Fixture(uint pid)
    {
        var p = new PersistentPokemon(SpeciesId.Wurmple, 7, 343, NatureId.Hardy, new(), new(), 19);
        var member = PartyPokemon.Create(pid, p, [new(33, 15, 40), new(81, 10, 40)]) with { AbilitySlot105 = 0 };
        var state = new ApplicationGameState(new([member]), new Sfc32Random(71).Capture());
        var batch = new BattleEvolutionBatch105(state, [new(0, pid, SpeciesId.Wurmple, 6)]);
        return (state, batch, new(state, batch, new(TextSpeed.Instant), "TEST", PlayerAvatar.Brendan));
    }
}
