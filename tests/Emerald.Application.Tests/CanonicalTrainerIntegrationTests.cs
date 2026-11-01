using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CanonicalTrainerIntegrationTests
{
    private static string Corpus(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus", name));
    private static TraversalSession Create(string mode = "win", ITrainerActionPolicy? policy = null,
        Func<string, Sfc32State>? localState = null)
    {
        var start = TrainerDevelopmentStart.Read(Corpus(mode + ".json"));
        var map = JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content = new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"),
            EventContentCatalog.JsonOptions)!, trainerBattlesEnabled: true);
        var configured = start.Configuration();
        return new(new([ImportedWorldAdapter.Adapt(map)]), start.Map, start.X, start.Y, start.Facing,
            eventContent: content, gameState: start.CreateState(),
            trainers: new(localState ?? configured.LocalPartyState, policy));
    }

    private static void Confirm(TraversalSession session)
    {
        var d = session.Events!.Snapshot.Dialogue!;
        Assert.True(session.Events.Confirm(d.ExecutionId, d.Revision).Accepted);
    }
    private static string Begin(TraversalSession session)
    {
        Assert.True(session.Interact().Accepted);
        Assert.Equal("SuspendedForBattle", session.Events!.Snapshot.Phase);
        string execution = session.Events.Snapshot.ExecutionId!;
        Confirm(session);
        Assert.Equal(TrainerCampaignPhase098.Active, session.Events.TrainerBattles!.Phase);
        return execution;
    }
    private static void Win(TraversalSession session, string execution)
    {
        int turns = 0;
        while (session.Events!.TrainerBattles!.Phase == TrainerCampaignPhase098.Active && turns++ < 20)
            Assert.NotNull(session.Events.SubmitTrainerMove098(execution, MoveId.QuickAttack));
        Assert.Equal(TrainerCampaignPhase098.DefeatText, session.Events.TrainerBattles.Phase);
        Confirm(session); // commit, then resume the original source opcode and post-battle text
        Assert.Equal(execution, session.Events.Snapshot.ExecutionId);
        while (session.Events.Snapshot.Dialogue is not null) Confirm(session);
        Assert.False(session.Events.IsActive);
    }
    private static string Party(TraversalSession s) => JsonSerializer.Serialize(s.Party.Snapshot());

    [Fact]
    public void AuthenticNpcDispatchesAndBorrowsTheExistingPartyWithoutSpendingWorldRngOnTeamConstruction()
    {
        var s = Create(); var party = s.Party; var random = s.GameState.RandomState;
        Assert.True(s.Interact().Accepted);
        Assert.Equal("Route102_EventScript_Rick", s.Events!.Snapshot.EventId);
        Assert.Equal("RICK", s.Events.Snapshot.Dialogue!.Speaker);
        Assert.Equal("TRAINER_RICK", s.Events.TrainerBattles!.ActiveSession!.Definition.Symbol);
        Assert.Same(party, s.Events.TrainerBattles.ActiveSession.PlayerParty);
        Assert.Same(party, s.GameState.Party);
        Assert.Equal(random, s.GameState.RandomState);
        Assert.Equal(new[] { SpeciesId.Wurmple, SpeciesId.Wurmple }, s.Events.TrainerBattles.ActiveSession.TrainerParty.Slots.Take(2).Select(p => p!.Pokemon.Species));
        Assert.All(s.Events.TrainerBattles.ActiveSession.TrainerParty.Slots.Take(2), p => Assert.Equal(4, p!.Pokemon.Level));
        Assert.False(s.TryCommand(Facing.Left));
    }

    [Fact]
    public void RealVictoryPreservesIdentitySynchronizesPpAndExperienceCommitsExactlySixtyFourAndReturnsSameEvent()
    {
        var s = Create(); uint experience = s.Party.Active!.Pokemon.Experience; byte pp = s.Party.Active.Moves[0].CurrentPp;
        var random = s.GameState.RandomState; string execution = Begin(s);
        Win(s, execution);
        Assert.Equal(100u, s.Party.Active!.Personality);
        Assert.Equal(64u, s.GameState.Wallet.Money);
        Assert.Contains("FLAG_NATIVE_BIT_1895", s.Events!.Snapshot.Flags);
        Assert.Equal(21772u, s.Party.Active.Pokemon.Experience);
        Assert.Equal(2, s.Party.Active.Pokemon.EVs.Hp);
        Assert.True(s.Party.Active.Pokemon.Experience > experience);
        Assert.Equal(pp - 2, s.Party.Active.Moves[0].CurrentPp); // two actual Wurmple KOs
        Assert.NotEqual(random, s.GameState.RandomState);
        // Retained M135 TrainerProof098.Finish transcript, not its older checkpoint helper.
        Assert.Equal(new Sfc32State(1939708072, 1841409568, 119490306, 29, 1), s.GameState.RandomState);
        Assert.Equal("MAP_ROUTE102", s.Snapshot.Map); Assert.Equal(25, s.Snapshot.X); Assert.Equal(16, s.Snapshot.Y);
        Assert.Equal(1, s.Events.Snapshot.LockCount); Assert.Equal(1, s.Events.Snapshot.ReleaseCount);
        Assert.Contains(s.Events.Signals, p => p.Kind == "EventCompleted" && p.ExecutionId == execution);
        s.Tick(null); Assert.True(s.TryCommand(Facing.Down));
    }

    [Fact]
    public void ReenteringTheAuthenticDefeatedTrainerDoesNotReplayBattleOrDuplicateAnyRewardOrRng()
    {
        var s = Create(); Win(s, Begin(s)); string party = Party(s); var rng = s.GameState.RandomState;
        s.Tick(null); Assert.True(s.Interact().Accepted);
        Assert.Equal("event-0002", s.Events!.Snapshot.ExecutionId);
        Assert.Equal(TrainerCampaignPhase098.Completed, s.Events.TrainerBattles!.Phase);
        Confirm(s);
        Assert.False(s.Events.IsActive); Assert.Equal(64u, s.GameState.Wallet.Money);
        Assert.Equal(party, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        Assert.Equal(2, s.Events.Snapshot.LockCount); Assert.Equal(2, s.Events.Snapshot.ReleaseCount);
    }

    [Fact]
    public void ConfirmedDefeatPreservesFaintedPartyDoesNotExecuteVictoryContinuationAndUnlocksOnce()
    {
        var s = Create("loss"); string execution = Begin(s);
        Assert.NotNull(s.Events!.SubmitTrainerMove098(execution, MoveId.Growl));
        Assert.Equal(TrainerCampaignPhase098.Lost, s.Events.TrainerBattles!.Phase);
        Assert.True(s.Party.Active!.IsFainted); Assert.Equal(0u, s.GameState.Wallet.Money);
        Assert.DoesNotContain("FLAG_NATIVE_BIT_1895", s.Events.Snapshot.Flags);
        Assert.DoesNotContain(s.Events.Snapshot.Trace, t => t.Code == EventOpCode.Message);
        Assert.False(s.Events.IsActive); Assert.False(s.Events.Snapshot.InputLocked);
        Assert.Equal("TrainerLost", s.Events.Snapshot.LastResult);
        Assert.Equal(1, s.Events.Snapshot.ReleaseCount);
    }

    private sealed class BrokenPolicy : ITrainerActionPolicy
    { public MoveId SelectMove(BattleState battle) => throw new InvalidDataException("Controlled action-policy failure"); }

    [Fact]
    public void TechnicalTurnFailureRestoresOwnedPartyBagAndRngWithoutConfusingItWithDefeat()
    {
        var s = Create(policy: new BrokenPolicy()); var party = s.Party; string before = Party(s);
        var rng = s.GameState.RandomState; string execution = Begin(s);
        Assert.Null(s.Events!.SubmitTrainerMove098(execution, MoveId.QuickAttack));
        Assert.Same(party, s.Party); Assert.Equal(before, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        Assert.Equal(0u, s.GameState.Wallet.Money); Assert.Empty(s.Events.Snapshot.Flags);
        Assert.Equal("Failed", s.Events.Snapshot.Phase); Assert.False(s.Events.Snapshot.InputLocked);
        Assert.Contains("EventFailed", s.Events.Snapshot.LastResult);
        Assert.Equal(1, s.Events.Snapshot.ReleaseCount);
    }

    [Fact]
    public void SourceProfileFailureBeforeAcquisitionLeavesPartyRngAndWorldIntact()
    {
        var s = Create(localState: _ => throw new InvalidDataException("Missing verified trainer profile"));
        string before = Party(s); var rng = s.GameState.RandomState;
        var result = s.Interact(); Assert.False(result.Accepted);
        Assert.Equal(before, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        Assert.Equal(0u, s.GameState.Wallet.Money); Assert.Empty(s.Events!.Snapshot.Flags);
        Assert.False(s.Events.IsActive); Assert.False(s.Events.Snapshot.InputLocked);
    }

    [Fact]
    public void StaleAndRepeatedCommandsCannotConsumePpOrAdvanceTheSharedRng()
    {
        var s = Create(); string execution = Begin(s); var rng = s.GameState.RandomState; string before = Party(s);
        Assert.Null(s.Events!.SubmitTrainerMove098(execution + "-stale", MoveId.QuickAttack));
        Assert.Equal(before, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        Assert.False(s.Events.Confirm(execution, -99).Accepted);
    }

    [Fact]
    public void CancellationAfterAnActualTurnRollsBackInPlaceAndASecondBattleUsesTheFreshState()
    {
        var s = Create(); string before = Party(s); var rng = s.GameState.RandomState;
        string execution = Begin(s); s.Events!.SubmitTrainerMove098(execution, MoveId.QuickAttack);
        Assert.NotEqual(before, Party(s)); Assert.True(s.Events.DiagnosticAbort(execution).Accepted);
        Assert.Equal(before, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        s.Tick(null); string second = Begin(s); Assert.NotEqual(execution, second);
        Assert.Same(s.Party, s.Events.TrainerBattles!.ActiveSession!.PlayerParty);
        Assert.Equal(s.Party.Active!.CurrentHp, s.Events.TrainerBattles.ActiveSession.Battle.PlayerHp);
        Win(s, second); Assert.Equal(64u, s.GameState.Wallet.Money);
    }

    [Fact]
    public void IdenticalExplicitInputsYieldExactlyMatchingPartyRngWalletAndWorld()
    {
        var a = Create(); var b = Create(); Win(a, Begin(a)); Win(b, Begin(b));
        Assert.Equal(Party(a), Party(b)); Assert.Equal(a.GameState.RandomState, b.GameState.RandomState);
        Assert.Equal(a.GameState.Wallet.Money, b.GameState.Wallet.Money);
        Assert.Equal(a.Events!.Snapshot.Trace, b.Events!.Snapshot.Trace);
    }

    [Fact]
    public void EmbeddedBattleAndCoreResourcesLoadFromThePromotedAssemblies()
    {
        Assert.Equal(64u, SourceTrainerRewards098.GetNormalSingle("TRAINER_RICK").NormalSinglePayout);
        Assert.Contains("TRAINER_RICK", SourceTrainerParties099.Symbols);
        Assert.NotEmpty(typeof(BattleState).Assembly.GetManifestResourceNames());
        Assert.Contains("Emerald.Core.Data.species-facts-065.json", typeof(PartyState).Assembly.GetManifestResourceNames());
    }

    [Fact]
    public void PersistentStatusHeldBerryHpAndPpRemainOnTheSameOwnedMember()
    {
        var s = Create(); var party = s.Party;
        s.Party.UpdateSlot(0, p => p with { Status = new(PrimaryStatusCondition.Burn), HeldItem = ItemId.OranBerry,
            CurrentHp = (ushort)(p.MaxHp / 2) });
        Win(s, Begin(s));
        Assert.Same(party, s.Party); Assert.Equal(100u, s.Party.Active!.Personality);
        Assert.Equal(PrimaryStatusCondition.Burn, s.Party.Active.Status.Condition);
        Assert.Null(s.Party.Active.HeldItem); Assert.True(s.Party.Active.CurrentHp > 0);
        Assert.True(s.Party.Active.Moves[0].CurrentPp < s.Party.Active.Moves[0].MaxPp);
    }

    [Fact]
    public void ConfirmedMoneySaturatesAtTheSourceCapWithoutRejectingOrRepayingTheWin()
    {
        var s = Create(); s.GameState.Wallet.AddCapped(999998);
        Win(s, Begin(s)); Assert.Equal(999999u, s.GameState.Wallet.Money);
        s.Tick(null); Assert.True(s.Interact().Accepted); Confirm(s);
        Assert.Equal(999999u, s.GameState.Wallet.Money);
    }

    [Fact]
    public void CancellationBeforeAcknowledgingTheWonResultCannotCommitNarrativeRewards()
    {
        var s = Create(); string before = Party(s); var rng = s.GameState.RandomState; string execution = Begin(s);
        s.Events!.SubmitTrainerMove098(execution, MoveId.QuickAttack);
        s.Events.SubmitTrainerMove098(execution, MoveId.QuickAttack);
        Assert.Equal(TrainerCampaignPhase098.DefeatText, s.Events.TrainerBattles!.Phase);
        Assert.Equal(0u, s.GameState.Wallet.Money); Assert.Empty(s.Events.Snapshot.Flags);
        Assert.True(s.Events.DiagnosticAbort(execution).Accepted);
        Assert.Equal(before, Party(s)); Assert.Equal(rng, s.GameState.RandomState);
        Assert.Equal(0u, s.GameState.Wallet.Money); Assert.Empty(s.Events.Snapshot.Flags);
        Assert.False(s.Events.Snapshot.InputLocked);
    }
}
