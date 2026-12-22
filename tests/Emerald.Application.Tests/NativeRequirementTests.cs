using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeRequirementTests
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

    private static TraversalSession Play(params NativeAction[] actions) => Play(ApplicationGameState.Empty(1), actions);

    private static TraversalSession Play(ApplicationGameState state, params NativeAction[] actions)
    {
        var project = Project(actions);
        Assert.Empty(Validate(project));
        var content = NativeWorldAdapter.Adapt(project, new string('d', 64), scopeProgressToPackage: true);
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            startup: new(0, ["FLAG_BADGE01_GET", "FLAG_BADGE07_GET"], "Test", []),
            eventContent: content.Events, gameState: state);
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++) game.Tick(Facing.Up);
        for (int tick = 0; tick < 180 && game.Events!.IsActive; tick++) game.Tick(null);
        Assert.False(game.Events!.Snapshot.InputLocked);
        return game;
    }

    [Theory]
    [InlineData(NativeComparison.Equal, 2, true)]
    [InlineData(NativeComparison.NotEqual, 2, false)]
    [InlineData(NativeComparison.LessThan, 3, true)]
    [InlineData(NativeComparison.LessThanOrEqual, 1, false)]
    [InlineData(NativeComparison.GreaterThan, 1, true)]
    [InlineData(NativeComparison.GreaterThanOrEqual, 3, false)]
    public void ReadsActualQuantitiesWithoutPayment(NativeComparison comparison, ushort value, bool passes)
    {
        var game = Play(new GiveItemAction(Potion, 2), new IfAction(new ItemCountCondition(Potion, comparison, value),
            [new GiveItemAction((ushort)ItemId.GreatBall, 1)], [new GiveItemAction((ushort)ItemId.PokeBall, 1)]));
        Assert.Equal(2, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(1, game.GameState.Inventory.Count(passes ? ItemId.GreatBall : ItemId.PokeBall));
        Assert.Equal(0, game.GameState.Inventory.Count(passes ? ItemId.PokeBall : ItemId.GreatBall));
    }

    [Fact]
    public void CompoundChecksUseNonconsecutiveBadgesAndReadProgressAfterRemoval()
    {
        var game = Play(new SetFlagAction("help"), new SetVariableAction("visits", 3), new GiveItemAction(Potion, 2),
            new IfAction(new AllCondition([new HasBadgeCondition(7), new NotCondition(new HasBadgeCondition(2)),
                new BadgeCountCondition(NativeComparison.Equal, 2), new FlagCondition("help"),
                new VariableCondition("visits", NativeComparison.GreaterThan, 2),
                new AnyCondition([new HasBadgeCondition(8), new ItemCountCondition(Potion, NativeComparison.Equal, 2)])]),
                [new RemoveItemAction(Potion, 2)]),
            new IfAction(new ItemCountCondition(Potion, NativeComparison.Equal, 0), [new GiveItemAction((ushort)ItemId.GreatBall, 1)]));
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(1, game.GameState.Inventory.Count(ItemId.GreatBall));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedRemovalStopsEvenOutsideNestedBranch(bool withNotice)
    {
        var game = Play(new GiveItemAction(Potion, 1),
            new IfAction(new HasBadgeCondition(1), [new RemoveItemAction(Potion, 2,
                withNotice ? [new GiveItemAction((ushort)ItemId.PokeBall, 1)] : null)]),
            new GiveItemAction((ushort)ItemId.GreatBall, 1));
        Assert.Equal(1, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(withNotice ? 1 : 0, game.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.GreatBall));
    }

    [Theory]
    [InlineData(49u, 49u, false)]
    [InlineData(50u, 0u, true)]
    [InlineData(500u, 450u, true)]
    public void PaymentIsExactAndFailureRunsOnlyTheAlternative(uint initial, uint remaining, bool paid)
    {
        var state = new ApplicationGameState(new(), ApplicationGameState.Empty(1).RandomState, wallet: new(initial));
        var game = Play(state, new PayMoneyAction(50, [new GiveItemAction((ushort)ItemId.PokeBall, 1)]),
            new GiveItemAction(Potion, 1));
        Assert.Equal(remaining, state.Wallet.Money);
        Assert.Equal(paid ? 1 : 0, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(paid ? 0 : 1, game.GameState.Inventory.Count(ItemId.PokeBall));
    }

    [Fact]
    public void ExchangesRegisteredBikeEvenWhenTheBagHasNoFreeSlot()
    {
        var bag = new InventoryState(1);
        var state = new ApplicationGameState(new(), ApplicationGameState.Empty(1).RandomState, inventory: bag);
        Assert.True(bag.TryAdd(ItemCatalog.MachBike, 1));
        state.ToggleRegisteredKeyItem(ItemCatalog.MachBike);

        Play(state, new ExchangeItemAction((ushort)ItemCatalog.MachBike, 1, (ushort)ItemCatalog.AcroBike, 1));

        Assert.Equal(0, bag.Count(ItemCatalog.MachBike));
        Assert.Equal(1, bag.Count(ItemCatalog.AcroBike));
        Assert.Equal(ItemCatalog.AcroBike, state.RegisteredKeyItem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void UnavailableExchangeRetainsItemsAndRunsOnlyTheFailureBranch(ushort stock)
    {
        var bag = new InventoryState(1);
        var state = new ApplicationGameState(new(), ApplicationGameState.Empty(1).RandomState, inventory: bag);
        Assert.True(bag.TryAdd(ItemCatalog.MachBike, stock));
        if (stock > 0)
            state.ToggleRegisteredKeyItem(ItemCatalog.MachBike);

        var game = Play(state, new ExchangeItemAction((ushort)ItemCatalog.MachBike, 1, (ushort)ItemCatalog.AcroBike, 1,
                [new SetFlagAction("exchange_failed")]), new SetFlagAction("exchange_succeeded"));

        Assert.Equal(stock, bag.Count(ItemCatalog.MachBike));
        Assert.Equal(0, bag.Count(ItemCatalog.AcroBike));
        Assert.Equal(stock > 0 ? ItemCatalog.MachBike : null, state.RegisteredKeyItem);
        Assert.Contains(game.WorldSnapshot.Flags, flag => flag.EndsWith("exchange_failed", StringComparison.Ordinal));
        Assert.DoesNotContain(game.WorldSnapshot.Flags, flag => flag.EndsWith("exchange_succeeded", StringComparison.Ordinal));
    }

    [Fact]
    public void StepTriggerRemembersEntryFacingAfterTurningThePlayer()
    {
        var game = Play(new IfVariableAction("$playerFacing", 2,
                [new MoveActorAction("PLAYER", [NativeFacing.Down])]),
            new IfVariableAction("$playerFacing", 1, [new MoveActorAction("PLAYER", [NativeFacing.Up])]));
        Assert.Equal(5, game.Snapshot.Y);
        Assert.Equal(Facing.Down, game.Snapshot.Facing);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void StarterChoiceReadsTheExistingCampaignVariable(int choice)
    {
        var project = Project(new IfVariableAction("$starterChoice", 0, [new SetFlagAction("treecko")],
            [new IfVariableAction("$starterChoice", 1, [new SetFlagAction("torchic")], [new SetFlagAction("mudkip")])]));
        Assert.Empty(Validate(project));
        var content = NativeWorldAdapter.Adapt(project, new string('d', 64), scopeProgressToPackage: true);
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            diagnosticVariables: new Dictionary<string, int> { ["VAR_STARTER_MON"] = choice },
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++) game.Tick(Facing.Up);
        for (int tick = 0; tick < 180 && game.Events!.IsActive; tick++) game.Tick(null);
        var expected = new[] { "treecko", "torchic", "mudkip" };
        for (int index = 0; index < expected.Length; index++)
            Assert.Equal(index == choice, game.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey($"{project.Id}:{expected[index]}")));
        Assert.Equal(choice, game.WorldSnapshot.Vars["VAR_STARTER_MON"]);
    }

    [Fact]
    public void DeepestSupportedConditionsRoundTripInsideNestedActions()
    {
        NativeCondition condition = new FlagCondition("ready");
        for (int i = 1; i < NativeContentValidation.MaxConditionDepth; i++)
            condition = new AllCondition([condition]);

        NativeAction action = new IfAction(condition, []);
        for (int i = 0; i < 6; i++) action = new IfFlagAction("ready", true, [action]);
        Assert.Empty(Validate(Project(action)));
    }

    [Fact]
    public void RejectsInvalidReferencesEmptyGroupsAndExcessiveTrees()
    {
        NativeCondition deep = new FlagCondition("valid");
        for (int i = 0; i < 8; i++) deep = new NotCondition(deep);
        var diagnostics = Validate(Project(new IfAction(new AllCondition([]), []),
            new IfAction(new AnyCondition(Enumerable.Repeat<NativeCondition>(new HasBadgeCondition(1), 64).ToArray()), []),
            new IfAction(deep, []), new IfAction(new HasBadgeCondition(9), []),
            new IfAction(new ItemCountCondition(0, NativeComparison.Equal, 1), []),
            new RemoveItemAction(Potion, 0), new RemoveItemAction(0, 1)));
        Assert.Equal(2, diagnostics.Count(d => d.Code == "remove-item"));
        Assert.Equal(2, diagnostics.Count(d => d.Code == "condition-group"));
        Assert.Equal(2, diagnostics.Count(d => d.Code == "condition"));
        Assert.Contains(diagnostics, d => d.Code == "condition-budget");
    }
}
