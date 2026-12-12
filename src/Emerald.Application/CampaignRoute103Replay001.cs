using Emerald.Core;
using Emerald.World;
using Emerald.Battle;
namespace Emerald.Application;
/// <summary>TEST ONLY: proposes ordinary movement/menu inputs. No domain writes, seed, actor or outcome injection.</summary>
public sealed class CampaignRoute103Replay001(PlayerAvatar avatar, int starter = 2)
{
    private readonly StoryReplay066 _opening = new(avatar, true, true, starter: starter);
    private bool _right, _needHeal, _healedForRival;
    private int _targetLevel = 9;
    private int _rested = -1;
    public string Stage { get; private set; } = "Opening";
    public bool Complete(TraversalSession s) => s.WorldSnapshot.Flags.Contains("FLAG_DEFEATED_RIVAL_ROUTE103") && s.Events?.IsActive == false && s.SaveBlockedReason is null;
    public StoryReplayDecision Decide(TraversalSession s, CampaignBattleSnapshot? trainer = null)
    {
        if (s.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE") < 3 && !_opening.Complete(s))
            return _opening.Decide(s);
        var events = s.Events!;
        var state = s.Snapshot;
        bool won = s.WorldSnapshot.Flags.Contains("FLAG_DEFEATED_RIVAL_ROUTE103");
        if (events.Choice is { } choice)
            return new(SourceAnswer: true, Stage: "Source yes/no");
        if (events.Nickname is not null)
            return new(CancelNickname: true);
        if (events.Snapshot.Dialogue is not null && !events.CanConfirmDialogue)
            return new();
        if (events.Snapshot.Dialogue is not null)
            return new(Confirm: true, Stage: "Source dialogue");
        if (trainer is { } rival)
            return new(BattleCommand: Fight(rival), Stage: "Real source rival battle");
        if (s.WildMenu is { } wild)
        {
            bool flee = _needHeal || s.Party.Active!.CurrentHp <= Math.Max(4, s.Party.Active.MaxHp / 4) || s.Party.Active.Pokemon.Level >= _targetLevel;
            return new(BattleCommand: ControlWild(wild.Snapshot, flee), Stage: flee ? "Ordinary wild escape" : "Ordinary wild training");
        }
        if (s.RecoveryOwnsInput)
        {
            _healedForRival = false;
            _needHeal = false;
            if (s.Whiteout?.Destination is not null && s.Snapshot.Map.Contains("HOUSE", StringComparison.Ordinal))
                _targetLevel = Math.Max(_targetLevel, s.Party.Active!.Pokemon.Level + 1);
            return new(Stage: "Original home whiteout");
        }
        if (events.IsActive && events.TrainerBattles?.Phase == TrainerCampaignPhase098.Lost)
            return new(Stage: "Await trainer loss recovery");
        if (events.IsActive || events.RequiresNeutralInput || s.WildRequiresNeutralInput || state.Phase != "Idle" || s.WarpSnapshot.InputLocked || s.WarpSnapshot.RequiresNeutralInput || s.Lifecycle?.InputLocked == true)
            return new();
        if (won)
            return new(Stage: "Rival complete");
        if (s.Party.Active!.CurrentHp < s.Party.Active.MaxHp / 2 || s.Party.Active.Moves.Where(m => MoveCatalog.Get((MoveId)m.MoveId).Category != MoveCategory.Status).All(m => m.CurrentPp == 0))
            _needHeal = true;
        if (s.Party.Active.Pokemon.Level >= _targetLevel && !_healedForRival)
            _needHeal = true;
        if (_needHeal)
        {
            Stage = "Return to original mother heal";
            int rested = s.WorldSnapshot.Vars.GetValueOrDefault("GAME_STAT_GAME_STAT_RESTED_AT_HOME");
            if (_rested < 0)
                _rested = rested;
            if (rested > _rested && s.Party.Active.CurrentHp == s.Party.Active.MaxHp)
            {
                _needHeal = false;
                _rested = rested;
                if (s.Party.Active.Pokemon.Level >= _targetLevel)
                    _healedForRival = true;
            }
            else
                return GoHeal(s);
        }
        bool ready = s.Party.Active.Pokemon.Level >= _targetLevel && _healedForRival;
        Stage = ready ? "Source connections to Route103 rival" : "Legal wild training";
        if (state.Map.EndsWith("HOUSE_1F", StringComparison.Ordinal))
            return new(StoryReplay066.Toward(s, avatar == PlayerAvatar.Brendan ? 8 : 2, 8), Stage: Stage);
        if (state.Map == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")
            return new(StoryReplay066.Toward(s, 6, 12), Stage: Stage);
        if (state.Map == "MAP_LITTLEROOT_TOWN")
            return new(state.Y == 0 && state.X == 11 ? Facing.Up : StoryReplay066.Toward(s, 11, 0), Stage: Stage);
        if (state.Map == "MAP_ROUTE101")
        {
            if (ready)
                return new(state.Y == 0 && state.X == 10 ? Facing.Up : StoryReplay066.Toward(s, 10, 0), Stage: Stage);
            if (state.X == (_right ? 15 : 14) && state.Y == 12)
                _right = !_right;
            return new(StoryReplay066.Toward(s, _right ? 15 : 14, 12), Stage: Stage);
        }
        if (state.Map == "MAP_OLDALE_TOWN")
            return new(state.Y == 0 && state.X == 10 ? Facing.Up : StoryReplay066.Toward(s, 10, 0), Stage: Stage);
        if (state.Map == "MAP_ROUTE103")
        {
            if (state.X != 10 || state.Y != 4)
                return new(StoryReplay066.Toward(s, 10, 4), Stage: Stage);
            return state.Facing == Facing.Up ? new(Interact: true, Stage: "Original rival interaction") : new(Facing.Up, Stage: Stage);
        }
        throw new NotSupportedException("Unexpected continuation map " + state.Map);
    }
    private StoryReplayDecision GoHeal(TraversalSession s)
    {
        var p = s.Snapshot;
        bool male = avatar == PlayerAvatar.Brendan;
        string home = "MAP_LITTLEROOT_TOWN_" + (male ? "BRENDANS" : "MAYS") + "_HOUSE_1F";
        if (p.Map == "MAP_ROUTE103")
            return new(p.Y == 21 && p.X == 10 ? Facing.Down : StoryReplay066.Toward(s, 10, 21));
        if (p.Map == "MAP_OLDALE_TOWN")
            return new(p.Y == 19 && p.X == 10 ? Facing.Down : StoryReplay066.Toward(s, 10, 19));
        if (p.Map == "MAP_ROUTE101")
            return new(p.Y == 19 && p.X == 10 ? Facing.Down : StoryReplay066.Toward(s, 10, 19));
        if (p.Map == "MAP_LITTLEROOT_TOWN")
            return new(StoryReplay066.Toward(s, male ? 5 : 14, 8));
        if (p.Map == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")
            return new(StoryReplay066.Toward(s, 6, 12));
        if (p.Map == home)
        {
            var mom = s.Actors.Single(a => a.LocalId == "LOCALID_PLAYERS_HOUSE_1F_MOM");
            foreach (var dir in new[] { Facing.Up, Facing.Left, Facing.Right, Facing.Down })
            {
                int x = mom.X + (dir == Facing.Left ? 1 : dir == Facing.Right ? -1 : 0), y = mom.Y + (dir == Facing.Up ? 1 : dir == Facing.Down ? -1 : 0);
                if (s.EffectiveCell(x, y) is not { Collision: 0 })
                    continue;
                if (p.X == x && p.Y == y)
                    return p.Facing == dir ? new(Interact: true) : new(dir);
                try
                {
                    return new(StoryReplay066.Toward(s, x, y));
                }
                catch (InvalidOperationException) { }
            }
            throw new InvalidOperationException("No legal approach to original mother.");
        }
        throw new NotSupportedException("Unexpected recovery map " + p.Map);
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
            return BattleMenuGrid001.Toward(view.MoveSelection, bestSlot);
        }
        if (view.Phase == "Learn" && view.ChoiceSelection != 1)
            return CampaignBattleCommand.Right;
        return CampaignBattleCommand.Confirm;
    }
}
