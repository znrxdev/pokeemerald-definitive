#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private const uint CapturedMarill002 = 68608314;
    private bool _helpingLearned002, _helpingGrassTarget002;
    private string? _helpingInitialHash002;
    private Sfc32State _helpingBeforeRng002;
    private PartyPokemon? _helpingBefore002;
    private PartyPokemon? _helpingAfter002;
    private int _helpingFailureTicks002;
    private readonly HashSet<string> _helpingPhotos002 = [];

    private bool HelpingPhoto002(string label)
    {
        if (!_helpingPhotos002.Add(label)) return false;
        Capture(label);
        return true;
    }

    private void DriveHelpingHandProof002()
    {
        var events = _session.Events!;
        var menu = events.Menus001!;
        var world = _session.Snapshot;
        bool press = _route102ProofFrames % 10 == 0;
        if (_route102ProofMode == "helping-hand-read")
        {
            if (_route102ProofFrames >= 12 && _session.SaveBlockedReason is null) FinishHelpingHandProof002(true);
            return;
        }
        if (_helpingBefore002 is null)
        {
            if (_session.SaveBlockedReason is not null) return;
            _helpingInitialHash002 = ProfileProofSaveHash002();
            _helpingBeforeRng002 = _session.GameState.RandomState;
            _helpingBefore002 = _session.Party.Slots.OfType<PartyPokemon>()
                .Single(member => member.Personality == CapturedMarill002);
            if (world.Map != "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" || _helpingBefore002.Moves.Count != 4 ||
                _helpingBefore002.Moves.Any(move => move.MoveId == (int)MoveId.HelpingHand))
                throw new InvalidOperationException("Expected the captured Marill from the recorded R47 continuation.");
        }
        if (menu.IsOpen)
        {
            Inject(null);
            if (press) DriveHelpingReminder002(menu.Snapshot);
            return;
        }
        if (_battleVisual003.Busy)
        {
            Inject(null);
            var sample = _battleVisual003.Sample;
            if (sample.Event is { MessageTag008: "HelpingHandFailed" } clip)
            {
                if (clip.Duration != 64 || sample.Snapshot?.Message != "But it failed!" || clip.RequiresConfirmation)
                    throw new InvalidOperationException("The original automatic result message was lost.");
                _helpingFailureTicks002 = Math.Max(sample.Tick + 1, _helpingFailureTicks002);
                if (sample.Tick >= 24) HelpingPhoto002("helping-hand-source-failure");
            }
            if (_battleVisual003.WaitingForConfirmation && press) TrainerProofKey(Key.Z);
            return;
        }
        if (_session.WildMenu is { } wild)
        {
            Inject(null);
            if (!press) return;
            var battle = wild.Snapshot;
            if (battle.Phase == "Moves")
            {
                if (battle.Moves[0].Id != MoveId.HelpingHand || battle.MoveSelection != 0)
                    throw new InvalidOperationException("The learned first move was not selected in the original Battle menu.");
                if (HelpingPhoto002("helping-hand-source-moves")) return;
            }
            if (battle.Phase == "Actions" && wild.Results.Any(result => result.Turn is not null) &&
                battle.ActionSelection != 3)
                TrainerProofKey(battle.ActionSelection < 2 ? Key.Down : Key.Right);
            else TrainerProofKey(Key.Z);
            return;
        }
        if (_session.LastWildResults.Any(result => result.Outcome == EncounterOutcome.Escaped))
        {
            Inject(null);
            if (_session.SaveBlockedReason is null)
            {
                TrainerProofKey(Key.F5);
                FinishHelpingHandProof002(false);
            }
            return;
        }
        if (!_helpingLearned002 || _session.Party.Slots[0]?.Personality != CapturedMarill002)
        {
            Inject(null);
            if (press) TrainerProofKey(Key.Enter);
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked == true)
        {
            Inject(null);
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }
        int edge = _session.Catalogue.Find("MAP_OLDALE_TOWN")!.Height - 1;
        int grassX = _helpingGrassTarget002 ? 15 : 14;
        if (world is { Map:"MAP_ROUTE101", RemainingTicks:0, Y:12 } && world.X == grassX)
        {
            _helpingGrassTarget002 = !_helpingGrassTarget002;
            grassX = _helpingGrassTarget002 ? 15 : 14;
        }
        Facing? direction = world.Map switch
        {
            "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" => StoryReplay066.Toward(_session, 7, 8),
            "MAP_OLDALE_TOWN" => world.X == 10 && world.Y == edge ? Facing.Down : StoryReplay066.Toward(_session, 10, edge),
            "MAP_ROUTE101" => StoryReplay066.Toward(_session, grassX, 12),
            _ => throw new InvalidOperationException("Unexpected route from the Oldale Center: " + world.Map)
        };
        Inject(direction?.ToString());
    }

    private void DriveHelpingReminder002(CampaignMenuView001 menu)
    {
        int marill = Array.FindIndex(_session.Party.Slots.ToArray(), member => member?.Personality == CapturedMarill002);
        bool lead = marill == 0;
        var member = _session.Party.Slots[marill]!;
        if (!_helpingLearned002 && member.Moves[0].MoveId == (int)MoveId.HelpingHand)
        {
            if (_session.GameState.RandomState != _helpingBeforeRng002 || member.Moves[0].CurrentPp != 20 ||
                member.CurrentHp != _helpingBefore002!.CurrentHp || member.OriginalTrainerId != _helpingBefore002.OriginalTrainerId ||
                !member.Moves.Skip(1).SequenceEqual(_helpingBefore002.Moves.Skip(1)))
                throw new InvalidOperationException("The reminder changed unrelated PP, HP, identity or RNG.");
            _helpingLearned002 = true;
            _helpingAfter002 = member;
        }
        Key key = menu.Page switch
        {
            "Pause" => lead ? Key.X : menu.Entries[menu.Selection] == "POKéMON" ? Key.Z : Key.Down,
            "Party" => lead ? Key.X : menu.Selection == marill ? Key.Z : menu.Selection < marill ? Key.Down : Key.Up,
            "PartyAction" => menu.Entries[menu.Selection] == (_helpingLearned002 ? "SWITCH" : "SUMMARY") ? Key.Z : Key.Down,
            "Summary" => _helpingLearned002 ? Key.X : menu.Summary!.Page < 2 ? Key.Right : Key.Enter,
            "Relearn" => HelpingRelearnKey002(menu.Relearner!),
            "SummaryRelearnPick" => Key.Z,
            "Swap" => menu.Selection == 0 ? Key.Z : Key.Up,
            _ => throw new InvalidOperationException("Unexpected reminder flow: " + menu.Page)
        };
        if (menu.Page == "SummaryRelearnPick" && HelpingPhoto002("helping-hand-source-replace")) return;
        if (key != Key.None) TrainerProofKey(key);
    }

    private Key HelpingRelearnKey002(MoveRelearnerView005 reminder)
    {
        if (reminder.State == "List")
        {
            if (_helpingLearned002) return Key.X;
            if (reminder.Moves[reminder.Selection].Id != (int)MoveId.HelpingHand) return Key.Down;
            return HelpingPhoto002("helping-hand-source-relearner") ? Key.None : Key.Z;
        }
        if (reminder.State == "YesNo" && reminder.Yes != true) return Key.Up;
        return reminder.State is "Message" or "YesNo" ? Key.Z : Key.None;
    }

    private void FinishHelpingHandProof002(bool read)
    {
        var member = _session.Party.Slots[0]!;
        var move = member.Moves[0];
        if (member.Personality != CapturedMarill002 || move.MoveId != (int)MoveId.HelpingHand ||
            move.CurrentPp != 19 || move.MaxPp != 20)
            throw new InvalidOperationException("Helping Hand and its used PP did not persist on the same Marill.");
        if (!read)
        {
            var turn = _session.LastWildResults.First(row => row.Turn is not null).Turn!.Value;
            if (turn.Player is not { Executed:true, Move:MoveId.HelpingHand, Hit:false, Accuracy:null, Damage:null } ||
                _helpingFailureTicks002 < 60 || !_helpingPhotos002.Contains("helping-hand-source-failure"))
                throw new InvalidOperationException("The real single battle did not preserve the failed move boundary.");
        }
        using var file = File.Open(Path.Combine(_evidence!, "helping-hand002-result.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, new {
            Status = "PASS_CONTROLLED_REMINDER_AND_SINGLE_BATTLE", ReadOnly = read,
            Setup = "R47 private Surf acquisition and PC continuation. Teaching and ordinary grass encounter use product controls.",
            SourceSHA256 = _helpingInitialHash002, SaveSHA256 = ProfileProofSaveHash002(),
            Fingerprint = PersistentFingerprint(_session), _session.GameState.PlayerIdentity, _session.GameState.RandomState,
            World = _session.WorldSnapshot.Position, Member = member, BeforeTeaching = _helpingBefore002, AfterTeaching = _helpingAfter002,
            Encounters = _session.WildObservations, Results = _session.LastWildResults,
            FailureTicks = _helpingFailureTicks002, Captures = _helpingPhotos002,
            Process = System.Environment.ProcessId, CappedFps = Engine.MaxFps, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        _finishing = true;
        GD.Print("HELPING_HAND002 PASS");
        GetTree().Quit();
    }
}
#endif
