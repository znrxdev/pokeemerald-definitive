using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Plays the opening, trains the starter and challenges the Route 103 rival using ordinary controls.</summary>
public sealed class Route103Replay(PlayerAvatar avatar, int starter = 2)
{
    private const string RivalDefeated = "FLAG_DEFEATED_RIVAL_ROUTE103";
    private const string RestCount = "GAME_STAT_GAME_STAT_RESTED_AT_HOME";
    private const string BirchLab = "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB";

    private readonly StoryReplay066 _opening = new(avatar, rescue: true, battle: true, starter: starter);
    private bool _trainingEast;
    private bool _returningHome;
    private bool _healedForRival;
    private int _targetLevel = 9;
    private int _lastRestCount = -1;

    public string Stage { get; private set; } = "Opening";

    public bool Complete(TraversalSession session) =>
        session.WorldSnapshot.Flags.Contains(RivalDefeated) &&
        session.Events?.IsActive == false &&
        session.SaveBlockedReason is null;

    public StoryReplayDecision Decide(TraversalSession session, CampaignBattleSnapshot? trainer = null)
    {
        var world = session.WorldSnapshot;
        if (world.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE") < 3 && !_opening.Complete(session))
            return _opening.Decide(session);

        var events = session.Events!;
        if (events.Choice is not null)
            return new(SourceAnswer: true, Stage: "Source yes/no");
        if (events.Nickname is not null)
            return new(CancelNickname: true);
        if (events.Snapshot.Dialogue is not null)
            return events.CanConfirmDialogue ? new(Confirm: true, Stage: "Source dialogue") : new();

        if (trainer is { } rival)
            return new(BattleCommand: Fight(rival), Stage: "Real source rival battle");
        if (session.WildMenu is { } wild)
            return TrainOrEscape(wild.Snapshot, session.Party.Active!);
        if (session.RecoveryOwnsInput)
            return RecoverFromLoss(session);
        if (events.IsActive && events.TrainerBattles?.Phase == TrainerCampaignPhase098.Lost)
            return new(Stage: "Await trainer loss recovery");

        var state = session.Snapshot;
        var warp = session.WarpSnapshot;
        if (events.IsActive || events.RequiresNeutralInput || session.WildRequiresNeutralInput ||
            state.Phase != "Idle" || warp.InputLocked || warp.RequiresNeutralInput || session.Lifecycle?.InputLocked == true)
            return new();

        if (world.Flags.Contains(RivalDefeated))
            return new(Stage: "Rival complete");

        var active = session.Party.Active!;
        bool reachedTarget = active.Pokemon.Level >= _targetLevel;
        if (NeedsRest(active, reachedTarget, world.Vars.GetValueOrDefault(RestCount)))
        {
            Stage = "Return to original mother heal";
            return GoHome(session, state);
        }

        bool ready = reachedTarget && _healedForRival;
        Stage = ready ? "Source connections to Route103 rival" : "Legal wild training";
        return ContinueRoute(session, state, ready);
    }

    private StoryReplayDecision TrainOrEscape(CampaignBattleSnapshot wild, PartyPokemon active)
    {
        bool flee = _returningHome || active.CurrentHp <= Math.Max(4, active.MaxHp / 4) ||
            active.Pokemon.Level >= _targetLevel;
        return new(BattleCommand: ControlWild(wild, flee),
            Stage: flee ? "Ordinary wild escape" : "Ordinary wild training");
    }

    private StoryReplayDecision RecoverFromLoss(TraversalSession session)
    {
        _healedForRival = false;
        _returningHome = false;
        if (session.Whiteout?.Destination is not null && session.Snapshot.Map.Contains("HOUSE", StringComparison.Ordinal))
            _targetLevel = Math.Max(_targetLevel, session.Party.Active!.Pokemon.Level + 1);

        return new(Stage: "Original home whiteout");
    }

    private bool NeedsRest(PartyPokemon active, bool reachedTarget, int restCount)
    {
        if (active.CurrentHp < active.MaxHp / 2 || !HasUsableAttack(active) || (reachedTarget && !_healedForRival))
            _returningHome = true;

        if (!_returningHome)
            return false;

        // Reaching the target level at full HP still requires a real rest before the rival.
        if (_lastRestCount < 0)
            _lastRestCount = restCount;
        if (restCount <= _lastRestCount || active.CurrentHp != active.MaxHp)
            return true;

        _returningHome = false;
        _lastRestCount = restCount;
        if (reachedTarget)
            _healedForRival = true;
        return false;
    }

    private static bool HasUsableAttack(PartyPokemon active) =>
        active.Moves.Any(move =>
            MoveCatalog.Get((MoveId)move.MoveId).Category != MoveCategory.Status && move.CurrentPp != 0);

    private StoryReplayDecision ContinueRoute(TraversalSession session, TraversalSnapshot state, bool ready)
    {
        if (state.Map.EndsWith("HOUSE_1F", StringComparison.Ordinal))
            return new(StoryReplay066.Toward(session, avatar == PlayerAvatar.Brendan ? 8 : 2, 8), Stage: Stage);
        if (state.Map == BirchLab)
            return new(StoryReplay066.Toward(session, 6, 12), Stage: Stage);
        if (state.Map == "MAP_LITTLEROOT_TOWN")
            return new(CrossBoundary(session, state, 11, 0, Facing.Up), Stage: Stage);

        if (state.Map == "MAP_ROUTE101" && !ready)
        {
            // Alternate between two grass tiles until an ordinary encounter starts.
            if (state.X == (_trainingEast ? 15 : 14) && state.Y == 12)
                _trainingEast = !_trainingEast;
            return new(StoryReplay066.Toward(session, _trainingEast ? 15 : 14, 12), Stage: Stage);
        }
        if (state.Map is "MAP_ROUTE101" or "MAP_OLDALE_TOWN")
            return new(CrossBoundary(session, state, 10, 0, Facing.Up), Stage: Stage);

        if (state.Map == "MAP_ROUTE103")
        {
            if (state.X != 10 || state.Y != 4)
                return new(StoryReplay066.Toward(session, 10, 4), Stage: Stage);
            if (state.Facing != Facing.Up)
                return new(Facing.Up, Stage: Stage);
            return new(Interact: true, Stage: "Original rival interaction");
        }
        throw new NotSupportedException("Unexpected continuation map " + state.Map);
    }

    private StoryReplayDecision GoHome(TraversalSession session, TraversalSnapshot state)
    {
        bool brendan = avatar == PlayerAvatar.Brendan;
        string home = "MAP_LITTLEROOT_TOWN_" + (brendan ? "BRENDANS" : "MAYS") + "_HOUSE_1F";
        if (state.Map == "MAP_ROUTE103")
            return new(CrossBoundary(session, state, 10, 21, Facing.Down));
        if (state.Map is "MAP_OLDALE_TOWN" or "MAP_ROUTE101")
            return new(CrossBoundary(session, state, 10, 19, Facing.Down));
        if (state.Map == "MAP_LITTLEROOT_TOWN")
            return new(StoryReplay066.Toward(session, brendan ? 5 : 14, 8));
        if (state.Map == BirchLab)
            return new(StoryReplay066.Toward(session, 6, 12));
        if (state.Map == home)
            return TalkToMother(session, state);
        throw new NotSupportedException("Unexpected recovery map " + state.Map);
    }

    private static Facing? CrossBoundary(TraversalSession session, TraversalSnapshot state, int x, int y, Facing exit)
    {
        if (state.X == x && state.Y == y)
            return exit;
        return StoryReplay066.Toward(session, x, y);
    }

    private static StoryReplayDecision TalkToMother(TraversalSession session, TraversalSnapshot state)
    {
        var mother = session.Actors.Single(actor => actor.LocalId == "LOCALID_PLAYERS_HOUSE_1F_MOM");
        (int X, int Y, Facing Facing)[] approaches =
        [
            (mother.X, mother.Y + 1, Facing.Up),
            (mother.X + 1, mother.Y, Facing.Left),
            (mother.X - 1, mother.Y, Facing.Right),
            (mother.X, mother.Y - 1, Facing.Down)
        ];

        InvalidOperationException? lastFailure = null;
        foreach (var (x, y, facing) in approaches)
        {
            if (session.EffectiveCell(x, y) is not { Collision: 0 })
                continue;
            if (state.X == x && state.Y == y)
                return state.Facing == facing ? new(Interact: true) : new(facing);

            try
            {
                return new(StoryReplay066.Toward(session, x, y));
            }
            catch (InvalidOperationException failure)
            {
                // A clear tile may still be unreachable. Try the next side.
                lastFailure = failure;
            }
        }
        throw new InvalidOperationException("No legal approach to original mother.", lastFailure);
    }

    public static CampaignBattleCommand ControlWild(CampaignBattleSnapshot view, bool flee)
    {
        if (view.Phase == "Actions" && flee)
            return BattleMenuGrid001.Toward(view.ActionSelection, 3);
        return Fight(view);
    }

    private static CampaignBattleCommand Fight(CampaignBattleSnapshot view)
    {
        if (view.Phase == "Moves")
            return BattleMenuGrid001.Toward(view.MoveSelection, BestMoveSlot(view));
        if (view.Phase == "Learn" && view.ChoiceSelection != 1)
            return CampaignBattleCommand.Right;
        return CampaignBattleCommand.Confirm;
    }

    private static int BestMoveSlot(CampaignBattleSnapshot view)
    {
        int bestSlot = 0;
        double bestScore = -1;
        for (int slot = 0; slot < view.Moves.Count; slot++)
        {
            var move = view.Moves[slot];
            var data = MoveCatalog.Get(move.Id);
            if (move.Pp == 0 || data.Category == MoveCategory.Status)
                continue;

            double score = data.Power;
            if (move.Id is MoveId.WaterGun or MoveId.Ember or MoveId.Leafage)
                score *= 1.5;
            if (view.Opponent is { } opponent)
                score *= TypeEffectiveness.Multiplier(data.Type, SpeciesCatalog.Get(opponent).Types);
            if (score > bestScore)
            {
                bestSlot = slot;
                bestScore = score;
            }
        }
        return bestSlot;
    }
}
