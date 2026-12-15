using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeChoiceTests
{
    private const ushort Potion = (ushort)ItemId.Potion;
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    private static NativeProject Project(params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        map.Events[0] = map.Events[0] with { Actions = actions };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static TraversalSession Enter(params NativeAction[] actions) => Enter(ApplicationGameState.Empty(1), actions);

    private static TraversalSession Enter(ApplicationGameState state, params NativeAction[] actions)
    {
        var project = Project(actions);
        Assert.Empty(Validate(project));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: state);
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++) game.Tick(Facing.Up);
        Assert.True(game.Events!.IsActive);
        return game;
    }

    private static AuthoredChoiceSnapshot ReadChoice(TraversalSession game, string prompt)
    {
        var events = game.Events!;
        var request = Assert.IsType<DialogueSnapshot>(events.Snapshot.Dialogue);
        Assert.Equal(prompt, request.RawText);
        for (int tick = 0; tick < 300 && events.AuthoredChoice is null; tick++)
        {
            if (events.CanConfirmDialogue && events.Snapshot.Dialogue is { } text)
                Assert.True(events.Confirm(text.ExecutionId, text.Revision).Accepted);
            game.Tick(null);
        }
        var choice = Assert.IsType<AuthoredChoiceSnapshot>(events.AuthoredChoice);
        Assert.Equal(prompt, choice.Prompt);
        Assert.False(events.CanConfirmDialogue);
        Assert.True(events.Snapshot.InputLocked);
        Assert.NotNull(game.SaveBlockedReason);
        return choice;
    }

    [Fact]
    public void RepeatingResponsesSuspendAndRejectStaleInputUntilAnExitIsChosen()
    {
        const string prompt = "Continue?";
        var game = Enter(new ChoiceAction(prompt, [new("yes", "Yes", []), new("no", "No", [])], "no")
            { RepeatOption = "no" }, new SetFlagAction("continued"));
        var events = game.Events!;
        for (int answer = 0; answer < 5; answer++)
        {
            var question = ReadChoice(game, prompt);
            Assert.True(events.SelectAuthoredChoice(question.ExecutionId, question.Revision, cancel: true).Accepted);
            Assert.False(events.SelectAuthoredChoice(question.ExecutionId, question.Revision).Accepted);
            Assert.DoesNotContain(NativeWorldAdapter.FlagKey("continued"), game.WorldSnapshot.Flags);
        }
        var last = ReadChoice(game, prompt);
        Assert.True(events.SelectAuthoredChoice(last.ExecutionId, last.Revision).Accepted);
        Assert.False(events.IsActive);
        Assert.Contains(NativeWorldAdapter.FlagKey("continued"), game.WorldSnapshot.Flags);
    }

    [Fact]
    public void RepeatMustReferenceAnExistingOptionAndCampaignReferencesNeedStoryBindings()
    {
        var question = new ChoiceAction("Continue?", [new("yes", "Yes", []), new("no", "No", [])], "no");
        Assert.Contains(Validate(Project(question with { RepeatOption = "missing" })), issue => issue.Code == "choice-repeat");
        Assert.Contains(Validate(Project(question with { RepeatTextId = "Town_Text_Again" })), issue => issue.Code == "choice-repeat-text");
        Assert.Contains(Validate(Project(question with { YesNo = true })), issue => issue.Code == "choice-yes-no");
        Assert.Contains(Validate(Project(question with { Prompt = "", TextId = "Town_Text_Question" })), issue => issue.Code == "choice-text");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void OnlySelectedBranchRunsAndAnswersAreTransient(int answer)
    {
        const string prompt = "Will you give me a POTION?";
        var game = Enter(new GiveItemAction(Potion, 1), new ChoiceAction(prompt,
            [new("yes", "Yes", [new RemoveItemAction(Potion, 1), new SetFlagAction("delivered")]),
             new("no", "No", [])], "no"));
        var events = game.Events!;
        var first = ReadChoice(game, prompt);
        Assert.Equal(1, game.GameState.Inventory.Count(ItemId.Potion));
        if (answer == 1)
        {
            events.NavigateAuthoredChoice(1);
            Assert.False(events.SelectAuthoredChoice(first.ExecutionId, first.Revision).Accepted);
        }
        var current = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(current.ExecutionId, current.Revision, cancel: answer == 2).Accepted);
        Assert.False(events.SelectAuthoredChoice(current.ExecutionId, current.Revision).Accepted);
        Assert.Equal(answer == 0 ? 0 : 1, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(answer == 0, game.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("delivered")));
        Assert.DoesNotContain(game.WorldSnapshot.Vars.Keys, key => key.Contains("CHOICE", StringComparison.Ordinal));
        Assert.False(events.Snapshot.InputLocked);
        Assert.False(events.IsActive);
    }

    [Fact]
    public void MandatoryMenuWrapsAndNestedChoiceStartsAtTheFirstOption()
    {
        var game = Enter(new ChoiceAction("Choose a route.",
            [new("north", "North", []), new("east", "East", []),
             new("west", "West", [new ChoiceAction("Continue west?", [new("yes", "Yes", []), new("no", "No", [])], "no")])]));
        var events = game.Events!;
        var choice = ReadChoice(game, "Choose a route.");
        Assert.False(events.SelectAuthoredChoice(choice.ExecutionId, choice.Revision, cancel: true).Accepted);
        events.NavigateAuthoredChoice(-1);
        choice = events.AuthoredChoice!;
        Assert.Equal(2, choice.Selection);
        Assert.True(events.SelectAuthoredChoice(choice.ExecutionId, choice.Revision).Accepted);
        var second = ReadChoice(game, "Continue west?");
        Assert.Equal(0, second.Selection);
        Assert.False(events.SelectAuthoredChoice(choice.ExecutionId, choice.Revision).Accepted);
        Assert.True(events.SelectAuthoredChoice(second.ExecutionId, second.Revision, cancel: true).Accepted);
        Assert.False(events.IsActive);
    }

    [Fact]
    public void PendingDeliverySurvivesSaveAndCanBeCollectedOnlyOnce()
    {
        const ushort reward = (ushort)ItemId.GreatBall;
        const string pending = "reward-pending";
        const string delivered = "delivered";
        const string prompt = "Will you give me a POTION?";
        var bag = new InventoryState(distinctItemCapacity: 2);
        Assert.True(bag.TryAdd(ItemId.Potion, 2));
        Assert.True(bag.TryAdd(ItemId.PokeBall, 1));
        var state = new ApplicationGameState(new(), new Sfc32Random(1).Capture(), inventory: bag);
        var scene = new IfAction(new FlagCondition(delivered),
            [new IfAction(new FlagCondition(pending),
                [new GiveItemAction(reward, 1, [new EndEventAction()]), new SetFlagAction(pending, false)])],
            [new ChoiceAction(prompt, [new("yes", "Yes",
                [new RemoveItemAction(Potion, 1), new SetFlagAction(delivered),
                 new GiveItemAction(reward, 1, [new SetFlagAction(pending)])]), new("no", "No", [])], "no")]);
        var game = Enter(state, scene);
        var choice = ReadChoice(game, prompt);
        Assert.True(game.Events!.SelectAuthoredChoice(choice.ExecutionId, choice.Revision).Accepted);
        game.Tick(null);
        Assert.Contains(NativeWorldAdapter.FlagKey(pending), game.WorldSnapshot.Flags);
        Assert.Equal(1, bag.Count(ItemId.Potion));
        Assert.Equal(0, bag.Count(ItemId.GreatBall));
        var saved = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(game));
        var restored = game.CreateGameSaveCandidate(saved, advanceBerryTime002: false);
        Assert.Contains(NativeWorldAdapter.FlagKey(delivered), restored.WorldSnapshot.Flags);
        Assert.Contains(NativeWorldAdapter.FlagKey(pending), restored.WorldSnapshot.Flags);
        Assert.True(restored.GameState.Inventory.TryRemove(ItemId.PokeBall, 1));

        void Walk(Facing direction)
        {
            long steps = restored.Snapshot.CompletedSteps;
            for (int i = 0; i < 80 && restored.Snapshot.CompletedSteps == steps; i++) restored.Tick(direction);
            Assert.Equal(steps + 1, restored.Snapshot.CompletedSteps);
            restored.Tick(null);
        }
        Walk(Facing.Down);
        Walk(Facing.Up);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey(pending), restored.WorldSnapshot.Flags);
        Assert.Equal(1, restored.GameState.Inventory.Count(ItemId.GreatBall));
        Walk(Facing.Down);
        Walk(Facing.Up);
        Assert.Equal(1, restored.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(1, restored.GameState.Inventory.Count(ItemId.GreatBall));
    }

    [Fact]
    public void ValidationRejectsUnknownCancelAndAmbiguousLabelsOrOptionIds()
    {
        var errors = Validate(Project(new ChoiceAction("Which way?",
            [new("east", "", []), new("east", "East", [])], "west"),
            new ChoiceAction("Too few", [new("only", "Only", [])])));
        Assert.Contains(errors, e => e.Code == "choice-options");
        Assert.Contains(errors, e => e.Code == "choice-option-id");
        Assert.Contains(errors, e => e.Code == "choice-option-text");
        Assert.Contains(errors, e => e.Code == "choice-cancel");
    }
}
