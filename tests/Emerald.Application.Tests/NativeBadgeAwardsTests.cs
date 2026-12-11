using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeBadgeAwardsTests
{
    private const string Trainer = "garden-ranger";
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    [Theory]
    [InlineData(1, "FLAG_BADGE01_GET")]
    [InlineData(8, "FLAG_BADGE08_GET")]
    public void AwardsTheCanonicalBadgeOnlyAfterVictoryAndKeepsItOnReload(int badge, string canonicalFlag)
    {
        var award = new AwardBadgeAction(Trainer, badge);
        var project = ProjectWithActions(award, new SayAction("The trial starts here."),
            new TrainerBattleAction(Trainer, "I concede."), award, award, new SayAction("The trial is complete."));
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Equal(award, Assert.IsType<AwardBadgeAction>(project.Maps[0].Events[0].Actions[0]));
        Assert.Empty(Validate(project));

        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), scopeProgressToPackage: true);
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        var lead = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed);
        byte pp = MoveCatalog.Get(MoveId.QuickAttack).Pp;
        state.Party.Add(lead with { Moves = [new((int)MoveId.QuickAttack, pp, pp)] });
        state.Party.SelectActive(0);
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: state);
        var events = game.Events!;

        Wait(game, () => events.Snapshot.Dialogue is not null, Facing.Up);
        Assert.DoesNotContain(canonicalFlag, game.WorldSnapshot.Flags);
        Confirm(game, "The trial starts here.");
        var battle = events.TrainerBattles!;
        Wait(game, () => battle.Phase == TrainerCampaignPhase098.Active);
        string owner = events.Snapshot.ExecutionId!;
        for (int i = 0; i < 10 && battle.Phase == TrainerCampaignPhase098.Active; i++)
            Assert.True(events.SubmitTrainerMove098(owner, MoveId.QuickAttack)?.Player.Executed);
        Assert.Equal(TrainerCampaignPhase098.DefeatText, battle.Phase);
        Assert.DoesNotContain(canonicalFlag, game.WorldSnapshot.Flags);

        Confirm(game, "I concede.");
        Wait(game, () => events.Snapshot.Dialogue is not null);
        Assert.Single(game.WorldSnapshot.Flags, flag => flag == canonicalFlag);
        Assert.Equal(120u, game.GameState.Wallet.Money);
        Confirm(game, "The trial is complete.");
        Wait(game, () => game.SaveBlockedReason is null);

        var saved = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(game));
        var restored = game.CreateGameSaveCandidate(saved);
        Assert.Single(restored.WorldSnapshot.Flags, flag => flag == canonicalFlag);
        Wait(restored, () => restored.WorldSnapshot.Position.Y == 5 && restored.Snapshot.Phase == "Idle", Facing.Down);
        restored.Tick(null);
        Wait(restored, () => restored.Events!.Snapshot.Dialogue is not null, Facing.Up);
        Confirm(restored, "The trial starts here.");
        Wait(restored, () => restored.Events!.Snapshot.Dialogue is not null);
        Confirm(restored, "The trial is complete.");
        Wait(restored, () => restored.SaveBlockedReason is null);
        Assert.Single(restored.WorldSnapshot.Flags, flag => flag == canonicalFlag);
        Assert.Equal(120u, restored.GameState.Wallet.Money);
    }

    [Theory]
    [InlineData(Trainer, 0, "badge-number")]
    [InlineData(Trainer, 9, "badge-number")]
    [InlineData("another-trainer", 1, "unknown-trainer")]
    public void PackageValidationRejectsUnknownTrainersAndOutOfRangeBadges(string trainer, int badge, string diagnostic)
    {
        Assert.Contains(Validate(ProjectWithActions(new AwardBadgeAction(trainer, badge))),
            error => error.Code == diagnostic);
    }

    private static NativeProject ProjectWithActions(params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(
            File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var events = project.Maps[0].Events;
        events[0] = events[0] with { Actions = actions };
        return project;
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static void Confirm(TraversalSession game, string expected)
    {
        var dialogue = game.Events!.Snapshot.Dialogue!;
        Assert.Equal(expected, dialogue.RawText);
        var result = game.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Wait(TraversalSession game, Func<bool> ready, Facing? direction = null)
    {
        for (int tick = 0; tick < 240 && !ready(); tick++) game.Tick(direction);
        Assert.True(ready(), game.Events!.Snapshot.LastResult);
    }
}
