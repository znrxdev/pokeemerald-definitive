using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativePokemonTradeTests
{
    private const string Receipt = "forest-swap";
    private const string Package = "forge-native-campaign-lab";
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");
    private static NativeTradeOffer Offer => new((ushort)SpeciesId.Treecko, (ushort)SpeciesId.Seedot,
        "Fern", "PINE", 0xAABBCCDD, 1, 0xFEEDBEEF, 1, [1, 2, 3, 4, 5, 6], 3, 5, true, (ushort)ItemId.OranBerry);

    [Fact]
    public void TradeReplacesTheSelectedMemberOnceAndPreservesIdentityAfterReload()
    {
        var game = Prepare();
        var before = game.GameState.RandomState;
        var outgoing = game.Party.Active!;
        int slot = game.Party.ActiveSlot;
        int count = game.Party.Count;
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.NotNull(game.SaveBlockedReason);
        var choose = Choice(game);
        Assert.Contains("Seedot", choose.Prompt);
        Select(game);
        Assert.False(game.Events!.SelectAuthoredChoice(choose.ExecutionId, choose.Revision).Accepted);
        Assert.Same(outgoing, game.Party.Active);
        Assert.Contains("Fern", Choice(game).Prompt);
        Select(game);
        Settle(game);
        Assert.Contains(Flag("traded"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("rejected"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("cancelled"), game.WorldSnapshot.Flags);
        Assert.Equal(before, game.GameState.RandomState);
        Assert.False(game.GameState.OwnsPokemon(outgoing.Personality));
        Assert.Equal(count, game.Party.Count);
        Assert.Equal(slot, game.Party.ActiveSlot);
        Assert.Equal(unchecked((int)Offer.Personality), game.WorldSnapshot.Vars[$"forge:pokemon:{Package}:{Receipt}"]);
        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)), advanceBerryTime: false);
        var member = restored.Party.Active!;
        Assert.Equal(Offer.Personality, member.Personality);
        Assert.Equal(Offer.TrainerId, member.OriginalTrainerId);
        Assert.Equal(Offer.TrainerName, member.Origin005!.TrainerName);
        Assert.Equal(Offer.TrainerGender, member.Origin005.TrainerGender);
        Assert.Equal(0xFE, member.Origin005.MetLocationId);
        Assert.Equal(Offer.Nickname, member.Nickname);
        Assert.Equal(Offer.AbilitySlot, member.AbilitySlot105);
        Assert.Equal(new IndividualValues(1, 2, 3, 4, 5, 6), member.Pokemon.IVs);
        Assert.Equal(ItemId.OranBerry, member.HeldItem);
        Assert.Equal(outgoing.Pokemon.Level, member.Pokemon.Level);
        Assert.Equal(SpeciesId.Seedot, member.Pokemon.Species);
        Assert.Equal(SourceProgressionRules.InitialMoves(SpeciesId.Seedot, member.Pokemon.Level),
            member.Moves.Select(move => (MoveId)move.MoveId));
        Assert.Contains(SpeciesId.Seedot, restored.GameState.CampaignServices!.Acquisition!.Pokedex!.Caught);
        restored.Party.RemoveAndCompact(slot);
        Assert.True(EventProductCommands.Activate(restored).Accepted);
        Settle(restored);
        Assert.Contains(Flag("rejected"), restored.WorldSnapshot.Flags);
        Assert.False(restored.GameState.OwnsPokemon(Offer.Personality));
        for (int tick = 0; tick < 20; tick++)
            restored.Tick(Facing.Left);
        Assert.True(restored.Snapshot.X < 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellingLeavesThePartyAndReceiptUntouched(bool confirm)
    {
        var game = Prepare();
        var outgoing = game.Party.Active;
        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (confirm)
            Select(game);
        Select(game, cancel: true);
        Settle(game);
        Assert.Same(outgoing, game.Party.Active);
        Assert.Contains(Flag("cancelled"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("rejected"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("traded"), game.WorldSnapshot.Flags);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Select(game);
        Assert.True(game.Events!.DiagnosticAbort(Choice(game).ExecutionId).Accepted);
        Settle(game);
        Assert.Same(outgoing, game.Party.Active);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Select(game);
        Select(game);
        Settle(game);
        Assert.Contains(Flag("traded"), game.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData("wrong-species")]
    [InlineData("wrong-trainer")]
    [InlineData("item")]
    [InlineData("level")]
    [InlineData("stale")]
    [InlineData("pc")]
    [InlineData("party")]
    [InlineData("day-care")]
    public void InvalidOffersNeverCommit(string reason)
    {
        var game = Prepare();
        var party = game.Party;
        var state = game.GameState;
        var outgoing = party.Active!;
        switch (reason)
        {
            case "wrong-trainer":
                party.SetSlot(0, outgoing with { OriginalTrainerId = 4123 });
                break;
            case "item":
                party.SetSlot(0, outgoing with { HeldItem = ItemId.OranBerry });
                break;
            case "level":
                ReplaceLead(game, 6);
                break;
            case "pc":
            case "party":
            case "day-care":
                int slot = party.Add(outgoing with { Personality = Offer.Personality });
                if (reason == "pc")
                    state.CampaignServices!.Deposit(slot, new(1, 1));
                if (reason == "day-care")
                    Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(slot));
                break;
        }
        var before = party.Slots.ToArray();
        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (reason == "wrong-species")
            game.Events!.NavigateAuthoredChoice(1);
        if (game.Events!.AuthoredChoice is not null)
            Select(game);
        if (reason == "stale")
        {
            party.SwapSlots(0, 1);
            before = party.Slots.ToArray();
            Select(game);
        }
        Settle(game);
        Assert.Equal(before, party.Slots);
        Assert.Contains(Flag("rejected"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("traded"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain($"forge:pokemon:{Package}:{Receipt}", game.WorldSnapshot.Vars.Keys);
    }

    [Fact]
    public void InvalidOfferAndNestedActionsAreRejectedBeforePublishing()
    {
        var invalid = Offer with
        {
            TrainerName = "bad name", RequestedSpecies = 0, Species = 0, Ivs = [34],
            Nickname = "!" + (new string('x', 20)), HeldItem = 515
        };
        var issues = Validate(Project(new("bad receipt", invalid, [new GivePokemonAction(0, 5, "gift")],
            [new SetFlagAction("bad flag")])));
        foreach (string code in new[] { "trade-request", "trade-trainer", "trade-species", "trade-ivs",
            "trade-held-item", "pokemon-receipt", "give-pokemon" })
            Assert.Contains(issues, issue => issue.Code == code);
        Assert.Contains(issues, issue => issue.Location.Contains("ifCancelled", StringComparison.Ordinal));
        Assert.Contains(Validate(Project(new(Receipt, Offer with { AbilitySlot = 9 }))), issue => issue.Code == "trade-ability");
        Assert.Contains(Validate(Project(new(Receipt, Offer with { MaximumLevel = 1 }))), issue => issue.Code == "trade-level");
    }

    [Fact]
    public void ForgeEditsBothTradeBranchesWithoutChangingIdentity()
    {
        var project = Project(new(Receipt, Offer, [new SayAction("Nothing.")], [new SayAction("Later.")]));
        string map = project.Maps[0].Id;
        project = ForgeWorkspace.SetDialogue(project, map, "notice", "0/ifUnavailable/0", "Not this time.");
        project = ForgeWorkspace.SetDialogue(project, map, "notice", "0/ifCancelled/0", "See you later.");
        var trade = Assert.IsType<TradePokemonAction>(project.Maps[0].Events.Single(item => item.Id == "notice").Actions[0]);
        Assert.Equal("Not this time.", Assert.IsType<SayAction>(trade.IfUnavailable![0]).Text);
        Assert.Equal("See you later.", Assert.IsType<SayAction>(trade.IfCancelled![0]).Text);
        Assert.Equal(Offer.Personality, trade.Offer.Personality);
        Assert.Empty(Validate(project));
    }

    private static NativeProject Project(TradePokemonAction action)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        int index = Array.FindIndex(map.Events, entry => entry.Id == "notice");
        map.Events[index] = map.Events[index] with
        {
            Actions = [action, new IfAction(new HasReceivedPokemonCondition(Receipt), [new SetFlagAction("traded")])]
        };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static TraversalSession Prepare()
    {
        var project = Project(new(Receipt, Offer, [new SetFlagAction("rejected")], [new SetFlagAction("cancelled")]));
        Assert.Empty(Validate(project));
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), maps.Maps, events, scopeProgressToPackage: true);
        var game = NewGameSessionFactory.Create(content.Maps, content.Events, new("HOENN", PlayerAvatar.Brendan),
            reset, scripts, doors, _ => WarpResourceStatus.Available, new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        game.PrepareForgeCampaign(new(project.Maps[0].Id, 4, 5), _ => false);
        ReplaceLead(game, 5);
        Assert.True(game.TryCommand(Facing.Up));
        for (int tick = 0; tick < 36; tick++)
            game.Tick(null);
        return game;
    }

    private static void ReplaceLead(TraversalSession game, byte level)
    {
        var previous = game.Party.Active!;
        var random = new Sfc32Random(10);
        game.Party.SetSlot(0, SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, level, ref random) with
        {
            OriginalTrainerId = previous.OriginalTrainerId, Origin005 = previous.Origin005! with { MetLevel = level }, Pokerus = 0
        });
    }

    private static AuthoredChoiceSnapshot Choice(TraversalSession game) =>
        Assert.IsType<AuthoredChoiceSnapshot>(game.Events!.AuthoredChoice);

    private static void Select(TraversalSession game, bool cancel = false)
    {
        var choice = Choice(game);
        var result = game.Events!.SelectAuthoredChoice(choice.ExecutionId, choice.Revision, cancel);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Settle(TraversalSession game)
    {
        for (int tick = 0; tick < 8; tick++)
            game.Tick(null);
        Assert.False(game.Events!.IsActive);
        Assert.Null(game.SaveBlockedReason);
    }

    private static string Flag(string id) => NativeWorldAdapter.FlagKey(Package + ":" + id);
}
