using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ForgeRockObstacleTests
{
    private static readonly NativePoint ObstacleCell = new(3, 4);
    private static NativeProject Project()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "ForgeCampaign", "native-campaign.json");
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(fixture));
        project.Maps[0] = project.Maps[0] with { StepTriggers = [] };
        return project;
    }

    [Fact]
    public void AuthoringRequiresDistinctArtworkAndAFreeCell()
    {
        var project = Project();
        string map = project.Maps[0].Id;
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.PlaceRockObstacle(project, map, "stone", ObstacleCell));
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.PlaceRockObstacle(project, map, "stone", ObstacleCell,
            graphics: "OBJ_EVENT_GFX_CUSTOM_ROCK", tile: "guide"));
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.PlaceRockObstacle(project, map, "stone", ObstacleCell, tile: "unknown"));
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.PlaceRockObstacle(project, map, "stone", project.Maps[0].Spawn, tile: "guide"));
        var edit = ForgeWorkspace.PlaceRockObstacle(project, map, "stone", ObstacleCell, graphics: "OBJ_EVENT_GFX_CUSTOM_ROCK");
        var actor = Assert.Single(edit.Maps[0].Actors, a => a.Id == "stone");
        Assert.Equal("OBJ_EVENT_GFX_CUSTOM_ROCK", actor.CampaignGraphics);
        Assert.Null(actor.Tile);
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.PlaceRockObstacle(edit, map, "another", ObstacleCell, tile: "guide"));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AuthoredRockRequiresPermissionAndConfirmationAndSurvivesReload(bool badge, bool knows)
    {
        var project = Project();
        string map = project.Maps[0].Id;
        project = ForgeWorkspace.PlaceRockObstacle(project, map, "stone", ObstacleCell, tile: "guide");
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(NativeContentValidation.Validate(project, image =>
            NativeContentFiles.ReadImage(Path.Combine(AppContext.BaseDirectory, "ForgeCampaign"), image)));
        Assert.True(project.Maps[0].Actors.Single(a => a.Id == "stone").VisibleWhen!.ResetOnExit);

        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        var rng = new Sfc32Random(2);
        MoveId move = knows ? MoveId.RockSmash : MoveId.QuickAttack;
        byte pp = MoveCatalog.Get(move).Pp;
        state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref rng) with
        {
            Moves = [new((int)move, pp, pp)]
        });
        state.Party.SelectActive(0);
        var game = new TraversalSession(content.Maps, map, 3, 5, Facing.Up,
            startup: new(0, badge ? ["FLAG_BADGE03_GET"] : ["FLAG_BADGE02_GET"], "test", []),
            eventContent: content.Events, gameState: state);
        var events = game.Events!;

        for (int i = 0; i < 8; i++) game.Tick(null);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (!badge || !knows)
        {
            Assert.Null(events.AuthoredChoice);
            ConfirmDialogue(game);
            Wait(game, () => !events.IsActive);
            Assert.Contains(game.Actors, a => a.LocalId == "stone");
            return;
        }
        if (events.CanConfirmDialogue) ConfirmDialogue(game);
        Wait(game, () => events.AuthoredChoice is not null);
        var prompt = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision, cancel: true).Accepted);
        Wait(game, () => !events.IsActive);
        Assert.Contains(game.Actors, a => a.LocalId == "stone");

        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (events.CanConfirmDialogue) ConfirmDialogue(game);
        Wait(game, () => events.AuthoredChoice is not null);
        prompt = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision).Accepted);
        Wait(game, () => !events.IsActive);
        Assert.DoesNotContain(game.Actors, a => a.LocalId == "stone");
        game.Tick(null);
        Assert.Equal(FieldMove.RockSmash, events.LastFieldEffect?.Move);
        Wait(game, () => game.WorldSnapshot.Position.Y == ObstacleCell.Y, Facing.Up);
        Wait(game, () => game.SaveBlockedReason is null);
        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.DoesNotContain(restored.Actors, a => a.LocalId == "stone");
    }

    private static void ConfirmDialogue(TraversalSession game)
    {
        var dialogue = game.Events!.Snapshot.Dialogue!;
        Assert.True(game.Events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
    }

    private static void Wait(TraversalSession game, Func<bool> ready, Facing? held = null)
    {
        for (int tick = 0; tick < 240 && !ready(); tick++) game.Tick(held);
        Assert.True(ready(), game.Events!.Snapshot.LastResult);
    }
}
