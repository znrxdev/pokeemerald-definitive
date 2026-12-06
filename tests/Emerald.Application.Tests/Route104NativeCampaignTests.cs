using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class Route104NativeCampaignTests
{
    private const string WoodsId = "MAP_PETALBURG_WOODS";
    private static string ProjectPath
    {
        get
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                string path = Path.Combine(directory.FullName, "content", "authored", "maps", "Route104Campaign", "project.json");
                if (File.Exists(path)) return path;
            }
            throw new FileNotFoundException("Could not locate the authored Route104Campaign project.");
        }
    }

    [Theory]
    [InlineData(26, false)]
    [InlineData(26, true)]
    [InlineData(27, false)]
    [InlineData(27, true)]
    public void AquaApproachesWinOnceCompletesAndPersistAcrossReload(ushort x, bool bagFull)
    {
        var game = Start(x, weakLead: false, bagFull);
        RunScene(game);

        Assert.False(game.Events!.IsActive);
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Equal(new MapPosition(WoodsId, x, 23), game.WorldSnapshot.Position);
        Assert.Equal(1, game.WorldSnapshot.Vars[NativeWorldAdapter.VariableKey("VAR_PETALBURG_WOODS_STATE")]);
        Assert.Contains(NativeWorldAdapter.FlagKey("woods-aqua-greatball-resolved"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId is "woods-devon-employee" or "woods-aqua-grunt");
        Assert.Equal(bagFull ? ushort.MaxValue : (ushort)1, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Equal(180u, game.GameState.Wallet.Money);

        var restored = game.CreateGameSaveCandidate(
            GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(game)));
        Assert.Equal(1, restored.WorldSnapshot.Vars[NativeWorldAdapter.VariableKey("VAR_PETALBURG_WOODS_STATE")]);
        Assert.DoesNotContain(restored.Actors, actor => actor.LocalId is "woods-devon-employee" or "woods-aqua-grunt");

        Wait(restored, () => restored.WorldSnapshot.Position.Y == 22 && restored.Snapshot.Phase == "Idle",
            () => restored.Tick(Facing.Up));
        Wait(restored, () => restored.WorldSnapshot.Position.Y == 23 && restored.Snapshot.Phase == "Idle",
            () => restored.Tick(Facing.Down));
        Assert.False(restored.Events!.IsActive);
        Assert.Null(restored.Events.Snapshot.Dialogue);
        Assert.Equal(bagFull ? ushort.MaxValue : (ushort)1, restored.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Equal(180u, restored.GameState.Wallet.Money);
    }

    [Theory]
    [InlineData(26)]
    [InlineData(27)]
    public void AquaDefeatReturnsControlWithoutRewardOrStoryCompletion(ushort x)
    {
        var game = Start(x, weakLead: true, bagFull: false);
        RunScene(game);

        Assert.False(game.Events!.IsActive);
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Equal("TrainerLost", game.Events.Snapshot.LastResult);
        Assert.Equal(new MapPosition(WoodsId, x, 23), game.WorldSnapshot.Position);
        Assert.Equal(0, game.WorldSnapshot.Vars.GetValueOrDefault(
            NativeWorldAdapter.VariableKey("VAR_PETALBURG_WOODS_STATE")));
        Assert.Equal(0u, game.GameState.Wallet.Money);
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Contains(game.Actors, actor => actor is { LocalId: "woods-devon-employee", X: 26, Y: 20 });
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "woods-aqua-grunt");

    }

    private static TraversalSession Start(ushort x, bool weakLead, bool bagFull)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(ProjectPath));
        project = WithoutUnsupportedSpecies(project);
        var content = NativeWorldAdapter.Adapt(project, new string('b', 64));
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        var lead = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed);
        byte pp = MoveCatalog.Get(MoveId.QuickAttack).Pp;
        state.Party.Add(lead with
        {
            CurrentHp = weakLead ? (ushort)1 : lead.CurrentHp,
            Moves = [new((int)MoveId.QuickAttack, pp, pp)]
        });
        state.Party.SelectActive(0);
        if (bagFull) Assert.True(state.Inventory.TryAdd(ItemId.GreatBall, ushort.MaxValue));
        return new(content.Maps, WoodsId, x, 22, Facing.Down, eventContent: content.Events, gameState: state);
    }

    private static NativeProject WithoutUnsupportedSpecies(NativeProject project)
    {
        string[] unsupportedTrainers = ["route104-ivan", "route104-darian", "woods-james"];
        var maps = project.Maps.Select(map =>
        {
            if (map.Id == WoodsId)
                return map with
                {
                    Encounters = null,
                    Actors = map.Actors.Where(actor => actor.Id != "woods-james").ToArray(),
                    Events = map.Events.Where(ev => ev.Id != "woods-james-talk").ToArray()
                };
            if (map.Id == "MAP_ROUTE104")
                return map with
                {
                    Actors = map.Actors.Where(actor => actor.Id is not ("route104-ivan" or "route104-darian")).ToArray(),
                    Events = map.Events.Where(ev => ev.Id is not ("route104-ivan-talk" or "route104-darian-talk")).ToArray()
                };
            return map;
        }).ToArray();
        return project with
        {
            Maps = maps,
            Trainers = project.Trainers!.Where(trainer => !unsupportedTrainers.Contains(trainer.Id)).ToArray()
        };
    }

    private static void RunScene(TraversalSession game)
    {
        var events = game.Events!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Down));
        for (int tick = 0; tick < 2400 && events.IsActive; tick++)
        {
            if (events.Snapshot.Dialogue is not null)
            {
                Confirm(game);
                continue;
            }

            var battle = events.TrainerBattles;
            if (battle?.Phase == TrainerCampaignPhase098.Active)
            {
                string owner = events.Snapshot.ExecutionId!;
                Assert.True(events.SubmitTrainerMove098(owner, MoveId.QuickAttack)?.Player.Executed);
                continue;
            }

            game.Tick(null);
        }
        Assert.False(events.IsActive, events.Snapshot.LastResult);
    }

    private static void Confirm(TraversalSession game)
    {
        var dialogue = game.Events!.Snapshot.Dialogue!;
        var result = game.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Wait(TraversalSession game, Func<bool> ready, Action advance)
    {
        for (int tick = 0; tick < 240 && !ready(); tick++) advance();
        Assert.True(ready(), game.Events!.Snapshot.LastResult);
    }
}
