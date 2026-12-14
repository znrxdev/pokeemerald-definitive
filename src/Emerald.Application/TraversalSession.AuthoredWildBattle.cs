using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession : IEventWildBattles
{
    private sealed record AuthoredWildBattle(string EventId, EventWildBattleRequest Request, BattleRollback Checkpoint)
    {
        public EventWildBattleOutcome Outcome { get; set; }
    }

    private AuthoredWildBattle? _authoredWildBattle;

    EventWildBattleOutcome IEventWildBattles.Update(string executionId, EventWildBattleRequest request)
    {
        if (Events is not { IsActive: true } events || events.Snapshot.ExecutionId != executionId)
            throw new InvalidOperationException("The event does not own an authored wild encounter.");

        if (_authoredWildBattle is { } current)
        {
            if (current.EventId != executionId || current.Request != request)
                throw new InvalidOperationException("Another event instruction owns the wild encounter.");

            if (current.Outcome is not (EventWildBattleOutcome.Pending or EventWildBattleOutcome.Interrupted))
                _authoredWildBattle = null;
            return current.Outcome;
        }

        if (WildOwnsInput || EvolutionOwnsInput105 || RecoveryOwnsInput || SurfOwnsInput002 ||
            Party.UsableSlots().Count == 0)
            throw new InvalidOperationException("An authored wild encounter requires control of the field and a usable Pokémon.");

        var authored = new AuthoredWildBattle(executionId, request, GameState.CaptureBattleRollback());
        _authoredWildBattle = authored;
        var candidateRandom = GameState.Random;
        var opponent = SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)request.Species, request.Level, ref candidateRandom)
            with { OriginalTrainerId = GameState.PlayerIdentity?.OriginalTrainerId };
        GameState.Random = candidateRandom;
        ushort origin = CampaignSummaryMetadata005.Instance.LocationId(Catalogue.Find(_world.CurrentMap)) ?? ushort.MaxValue;
        BeginFieldEncounter(opponent, CampaignBattleTerrain002.Grass, origin, request.AllowCapture, request.AllowEscape);
        return EventWildBattleOutcome.Pending;
    }

    void IEventWildBattles.Cancel(string executionId)
    {
        if (_authoredWildBattle is not { } authored || authored.EventId != executionId)
            return;
        _authoredWildBattle = null;
        GameState.RestoreBattleRollback(authored.Checkpoint);
        if (WildBattle is not null && BattleEvolutionOwnsInput105)
            ReleaseEvolutionControl();
        WildBattle = null;
        WildMenu = null;
        _wildEncounters?.ResetOnEntry();
        _wildNeutral = true;
    }

    private void FinishAuthoredWildBattle(AuthoredWildBattle authored)
    {
        var battle = WildBattle ?? throw new InvalidOperationException("There is no authored wild encounter to finish.");
        if (battle.Outcome == EncounterOutcome.Lost && !authored.Request.ContinueOnLoss)
        {
            try
            {
                BeginWhiteout(battle.Id, () =>
                {
                    _authoredWildBattle = null;
                    Events!.ReleaseWildBattleForWhiteout(authored.EventId);
                    battle.CompleteNormalReturn123();
                });
            }
            catch (Exception error) when (error is NotSupportedException or InvalidOperationException or InvalidDataException)
            {
                if (_authoredWildBattle is null)
                    throw;
                Events!.FailAuthoredWildBattle(authored.EventId, error);
            }
            return;
        }

        authored.Outcome = battle.Outcome switch
        {
            EncounterOutcome.Won => EventWildBattleOutcome.Won,
            EncounterOutcome.Lost => EventWildBattleOutcome.Lost,
            EncounterOutcome.Captured => EventWildBattleOutcome.Captured,
            EncounterOutcome.Escaped => EventWildBattleOutcome.Escaped,
            EncounterOutcome.OpponentEscaped => EventWildBattleOutcome.OpponentFled,
            _ => EventWildBattleOutcome.Interrupted
        };
        // El evento sigue suspendido hasta que termina la presentación y el campo recibe entrada neutra.
        ReleaseWildBattle(battle);
    }
}

public sealed partial class WorldEventSession
{
    internal void ReleaseWildBattleForWhiteout(string executionId)
    {
        if (!OwnsWildEncounter(executionId))
            throw new InvalidOperationException("No authored wild encounter owns whiteout.");
        _executor!.Cancel("Authored wild loss transfers to standard whiteout.", _services);
        Finish("WildWhiteout");
    }

    internal void FailAuthoredWildBattle(string executionId, Exception error)
    {
        if (OwnsWildEncounter(executionId))
            Recover(error);
    }

    private bool OwnsWildEncounter(string executionId) => IsActive && _executor?.ExecutionId == executionId &&
        _executor.Context.Phase == WorldEventPhase.SuspendedForWildBattle;
}
