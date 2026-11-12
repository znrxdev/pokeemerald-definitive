#if DEBUG
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private enum WrittenMailProofPhase002 { Begin, Write, ReadParty, Take, Walk, ReadPc, Give, ClosePc, Save, Finish, Wild }
    private static readonly ushort[] WrittenMailProofWords002 = [533,65535,65535,65535,65535,65535,65535,65535,519];
    private readonly HashSet<string> _writtenMailPhotos002 = [];
    private WrittenMailProofPhase002 _writtenMailPhase002;
    private int _writtenMailStep002;
    private string? _writtenMailStartHash002;
    private Sfc32State _writtenMailRng002;
    private bool _mailWildAlternate002;
    private uint _mailWildCarrier002;

    private void DriveWrittenMailProof002()
    {
        bool wild = _route102ProofMode == "written-mail-wild";
        bool read = wild || _route102ProofMode == "written-mail-read";
        if (!read && _orangeMailProofStep002 < 8) { DriveOrangeMailProof002(); return; }

        var events = _session.Events!;
        var view = _session.Snapshot;
        var menu = events.Menus001!;
        bool press = _route102ProofFrames % 8 == 0;
        if (_route102ProofFrames % 600 == 0)
            GD.Print($"WRITTEN_MAIL_PROGRESS {_writtenMailPhase002}:{_writtenMailStep002} {view.Map} {view.X},{view.Y} {menu.Page} {events.Snapshot.Phase}");

        if (_writtenMailPhase002 == WrittenMailProofPhase002.Begin)
        {
            _writtenMailStartHash002 = ProfileProofSaveHash002();
            _writtenMailRng002 = _session.GameState.RandomState;
            if (read) AssertWrittenMailProofLetter002(_session.GameState.CampaignServices005!.MailboxSnapshot002()[0]);
            _writtenMailPhase002 = read ? WrittenMailProofPhase002.Walk : WrittenMailProofPhase002.Write;
        }
        if (_writtenMailPhase002 == WrittenMailProofPhase002.Wild)
        {
            DriveMailWildProof002(press);
            return;
        }
        if (menu.MailEditor002 is { } editor)
        {
            if (press && editor.Motion == EasyChatMotion002.None) DriveWrittenMailEditor002(editor);
            return;
        }
        if (menu.IsOpen)
        {
            Inject(null);
            if (press && menu.Snapshot.MailPreview002?.Ready != false) DriveWrittenMailMenu002(menu.Snapshot, read);
            return;
        }
        if (events.IsActive)
        {
            Inject(null);
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }
        if (events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked == true || _session.RecoveryOwnsInput)
        { Inject(null); return; }

        switch (_writtenMailPhase002)
        {
            case WrittenMailProofPhase002.Write:
            case WrittenMailProofPhase002.ReadParty:
            case WrittenMailProofPhase002.Take:
                if (press) TrainerProofKey(Key.Enter);
                break;
            case WrittenMailProofPhase002.Walk:
                if (view.Map == ProfileCenter002 && view is { X: 10, Y: 2 })
                {
                    if (view.RemainingTicks > 0) { Inject(null); return; }
                    if (view.Facing != Facing.Up) { Inject(Facing.Up.ToString()); return; }
                    Inject(null);
                    if (!press || _session.SaveBlockedReason is not null) return;
                    _writtenMailRng002 = _session.GameState.RandomState;
                    _writtenMailPhase002 = WrittenMailProofPhase002.ReadPc;
                    TrainerProofKey(Key.Z);
                    return;
                }
                if (read) throw new InvalidOperationException("The PC save did not restore its source field position.");
                Facing? direction = view.Map switch
                {
                    "MAP_PETALBURG_CITY_MART" => StoryReplay066.Toward(_session, 3, 7),
                    "MAP_PETALBURG_CITY" => StoryReplay066.Toward(_session, 20, 16),
                    ProfileCenter002 => StoryReplay066.Toward(_session, 10, 2),
                    _ => throw new InvalidOperationException("Unexpected mail approach: " + view.Map)
                };
                Inject(direction?.ToString());
                break;
            case WrittenMailProofPhase002.ClosePc:
                if (wild)
                {
                    var carrier = _session.Party.Slots[0]!;
                    AssertWrittenMailProofLetter002(carrier.HeldMail002);
                    _mailWildCarrier002 = carrier.Personality;
                    _writtenMailPhase002 = WrittenMailProofPhase002.Wild;
                }
                else _writtenMailPhase002 = read ? WrittenMailProofPhase002.Finish : WrittenMailProofPhase002.Save;
                break;
            case WrittenMailProofPhase002.Save:
                if (press) DriveWrittenMailSave002();
                break;
            case WrittenMailProofPhase002.Finish:
                if (_sourceSave008 == SourceSavePhase.Closed && _session.SaveBlockedReason is null) FinishWrittenMailProof002(read);
                break;
            default: throw new InvalidOperationException("The source PC event exited before the mail action.");
        }
    }

    private void DriveWrittenMailEditor002(EasyChatEditorView002 editor)
    {
        Key key = _writtenMailStep002 switch
        {
            0 when editor is { Page: EasyChatPage002.Phrase, PhraseRow: 0 } => Key.Z,
            1 or 8 when editor.Page == EasyChatPage002.Keyboard && editor.Groups[0] == "TRAINER" => Key.Z,
            2 when editor.Page == EasyChatPage002.Words && editor.Words[0].Id == 533 => Key.Z,
            >= 3 and <= 6 when editor.Page == EasyChatPage002.Phrase && editor.Draft[0] == 533 => Key.Down,
            7 when editor is { Page: EasyChatPage002.Phrase, PhraseRow: 4, PhraseColumn: 0 } => Key.Z,
            9 when editor.Page == EasyChatPage002.Words && editor.Words[1].Id == 519 => Key.Right,
            10 when editor is { Page: EasyChatPage002.Words, Column: 1 } => Key.Z,
            11 when editor.Page == EasyChatPage002.Phrase && editor.Draft.SequenceEqual(WrittenMailProofWords002) => Key.Enter,
            12 when editor is { Page: EasyChatPage002.ConfirmPrompt, Yes: true } => Key.Z,
            _ => throw new InvalidOperationException($"Unexpected nine-word editor state {_writtenMailStep002}:{editor.Page}.")
        };
        if (_writtenMailStep002 is 0 or 1 or 2 or 7 or 12 &&
            WrittenMailPhoto002("mail-editor-" + _writtenMailStep002)) return;
        _writtenMailStep002++;
        TrainerProofKey(key);
    }

    private void DriveWrittenMailMenu002(CampaignMenuView001 view, bool read)
    {
        if (_writtenMailPhase002 == WrittenMailProofPhase002.Write)
        {
            switch (view.Page)
            {
                case "Pause": SelectWrittenMailLabel002(view, "BAG"); return;
                case "Bag":
                    if (view.Pocket != 0) TrainerProofKey(Key.Right);
                    else if (view.Selection < view.Items.Count && view.Items[view.Selection].Id == ItemId.OrangeMail)
                        TrainerProofKey(Key.Z);
                    else TrainerProofKey(Key.Down);
                    return;
                case "BagAction": TrainerProofKey(view.Selection == 1 ? Key.Z : Key.Right); return;
                case "GiveTarget": TrainerProofKey(Key.Z); return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter002(_session.Party.Slots[0]!.HeldMail002);
                    _writtenMailPhase002 = WrittenMailProofPhase002.ReadParty;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase002 is WrittenMailProofPhase002.ReadParty or WrittenMailProofPhase002.Take)
        {
            switch (view.Page)
            {
                case "Bag": TrainerProofKey(Key.X); return;
                case "Pause": SelectWrittenMailLabel002(view, "POKéMON"); return;
                case "Party": TrainerProofKey(Key.Z); return;
                case "PartyAction": SelectWrittenMailLabel002(view, "MAIL"); return;
                case "PartyMail002":
                    SelectWrittenMailLabel002(view, _writtenMailPhase002 == WrittenMailProofPhase002.ReadParty ? "READ" : "TAKE");
                    return;
                case "MailRead002":
                    AssertWrittenMailProofLetter002(view.MailPreview002?.Letter);
                    if (WrittenMailPhoto002("mail-equipped-read")) return;
                    _writtenMailPhase002 = WrittenMailProofPhase002.Take;
                    TrainerProofKey(Key.X);
                    return;
                case "MailSend002":
                    if (WrittenMailPhoto002("mail-send-confirm")) return;
                    SelectWrittenMailLabel002(view, "YES");
                    return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter002(_session.GameState.CampaignServices005!.MailboxSnapshot002()[0]);
                    if (_session.Party.Slots[0]!.HeldItem is not null || _session.GameState.RandomState != _writtenMailRng002)
                        throw new InvalidOperationException("Sending mail changed its carrier, other items or RNG.");
                    _writtenMailPhase002 = WrittenMailProofPhase002.Walk;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase002 is WrittenMailProofPhase002.ReadPc or WrittenMailProofPhase002.Give)
        {
            switch (view.Page)
            {
                case "PCMain": TrainerProofKey(view.Selection == 1 ? Key.Z : Key.Down); return;
                case "PlayerPC": SelectWrittenMailLabel002(view, "MAILBOX"); return;
                case "Mailbox002":
                    if (WrittenMailPhoto002("mailbox-list")) return;
                    SelectWrittenMailLabel002(view, _session.PlayerName);
                    return;
                case "MailboxAction002":
                    if (WrittenMailPhoto002("mailbox-actions")) return;
                    SelectWrittenMailLabel002(view, _writtenMailPhase002 == WrittenMailProofPhase002.Give ? "GIVE" : "READ");
                    return;
                case "MailRead002":
                    AssertWrittenMailProofLetter002(view.MailPreview002?.Letter);
                    if (WrittenMailPhoto002("mailbox-read")) return;
                    _writtenMailPhase002 = read ? WrittenMailProofPhase002.Give : WrittenMailProofPhase002.ClosePc;
                    TrainerProofKey(Key.X);
                    return;
                case "MailboxGive002": TrainerProofKey(Key.Z); return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter002(_session.Party.Slots[0]!.HeldMail002);
                    if (WrittenMailPhoto002("mailbox-gave")) return;
                    _writtenMailPhase002 = WrittenMailProofPhase002.ClosePc;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase002 is WrittenMailProofPhase002.Walk or WrittenMailProofPhase002.ClosePc)
        { TrainerProofKey(Key.X); return; }
        else if (_writtenMailPhase002 == WrittenMailProofPhase002.Save && view.Page == "Pause")
        { SelectWrittenMailLabel002(view, "SAVE"); return; }

        throw new InvalidOperationException($"Unexpected source mail menu {_writtenMailPhase002}:{view.Page}.");
    }

    private void DriveWrittenMailSave002()
    {
        switch (_sourceSave008)
        {
            case SourceSavePhase.Closed: if (_session.SaveBlockedReason is null) TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Confirm:
            case SourceSavePhase.Overwrite: TrainerProofKey(Key.Z); break;
            case SourceSavePhase.Success:
                if (WrittenMailPhoto002("mail-save") || _sourceSounds005?.CuesBusy005 == true) return;
                _writtenMailPhase002 = WrittenMailProofPhase002.Finish;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Writing: break;
            default: throw new InvalidOperationException("Unexpected mail save state: " + _sourceSave008);
        }
    }

    private void SelectWrittenMailLabel002(CampaignMenuView001 view, string label)
    {
        int index = Array.IndexOf(view.Entries.ToArray(), label);
        if (index < 0) throw new InvalidOperationException($"Missing {label} on {view.Page}.");
        TrainerProofKey(view.Selection == index ? Key.Z : view.Selection < index ? Key.Down : Key.Up);
    }

    private bool WrittenMailPhoto002(string label)
    {
        if (!_writtenMailPhotos002.Add(label)) return false;
        Capture(label);
        return true;
    }

    private void AssertWrittenMailProofLetter002(WrittenMail002? letter)
    {
        if (letter is null || letter.Item != ItemId.OrangeMail || !letter.Words.SequenceEqual(WrittenMailProofWords002) ||
            letter.Species != 252 || letter.Author != _session.PlayerName ||
            letter.AuthorTrainerId != _session.GameState.PlayerIdentity!.OriginalTrainerId)
            throw new InvalidOperationException("Orange Mail payload diverged from the chosen source words and author.");
    }

    private void FinishWrittenMailProof002(bool read)
    {
        var state = _session.GameState;
        var mailbox = state.CampaignServices005!.MailboxSnapshot002();
        var letter = read ? _session.Party.Slots[0]!.HeldMail002 : mailbox[0];
        AssertWrittenMailProofLetter002(letter);
        string saveHash = ProfileProofSaveHash002();
        if (mailbox.Count(row => row is not null) != (read ? 0 : 1) ||
            _session.Party.Slots[0]!.HeldItem != (read ? ItemId.OrangeMail : null) ||
            state.Inventory.Count(ItemId.OrangeMail) != 0 || state.RandomState != _writtenMailRng002 ||
            read != (saveHash == _writtenMailStartHash002))
            throw new InvalidOperationException("The mail workflow duplicated paper, changed RNG or changed the wrong save.");
        using var save = JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if (save.RootElement.GetProperty("schemaVersion").GetInt32() != 9)
            throw new InvalidOperationException("Expected a written-mail V9 save.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "written-mail-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED", Mode = _route102ProofMode, CappedFps = Engine.MaxFps,
            _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y,
            Letter = letter, state.PlayerIdentity, state.RandomState, SaveSha256 = saveHash,
            Mailbox = mailbox.Count(row => row is not null), Equipped = _session.Party.Slots[0]!.HeldItem,
            Photos = _writtenMailPhotos002.Order().ToArray(), GameplayAutonomy = "NOT_TESTED",
            PrivatePartyPositionFlagsRngInjected = false
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("WRITTEN_MAIL002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }

    private void DriveMailWildProof002(bool press)
    {
        var view = _session.Snapshot;
        if (_session.WildMenu is { } menu)
        {
            Inject(null);
            if (!press) return;
            if (view.Map != "MAP_ROUTE102") throw new InvalidOperationException("Expected a Route 102 encounter.");
            var battle = menu.Snapshot;
            if (battle.Phase == "Actions" && WrittenMailPhoto002("mail-wild-actions")) return;
            if (battle.Phase == "Moves")
            {
                int index = Enumerable.Range(0, battle.Moves.Count).First(i =>
                    battle.Moves[i].Pp > 0 && MoveCatalog.Get(battle.Moves[i].Id).Power > 0);
                if (battle.MoveSelection != index)
                {
                    TrainerProofKey(BattleMenuGrid001.Toward(battle.MoveSelection, index) switch
                    {
                        CampaignBattleCommand.Up => Key.Up, CampaignBattleCommand.Down => Key.Down,
                        CampaignBattleCommand.Left => Key.Left, _ => Key.Right
                    });
                    return;
                }
            }
            if (battle.Phase == "Actions" && menu.Results.Any(result => result.Turn is not null) &&
                battle.ActionSelection != 3)
                TrainerProofKey(battle.ActionSelection < 2 ? Key.Down : Key.Right);
            else TrainerProofKey(Key.Z);
            return;
        }

        var events = _session.Events!;
        if (events.IsActive || events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked ||
            _session.WarpSnapshot.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WildRequiresNeutralInput)
        {
            Inject(null);
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }
        if (_session.LastWildResults.Any(result => result.Turn is not null))
        {
            Inject(null);
            if (_session.SaveBlockedReason is null) FinishMailWildProof002();
            return;
        }

        if (view.Map == "MAP_ROUTE102" && view.Y == 6 && view.X == (_mailWildAlternate002 ? 4 : 3))
            _mailWildAlternate002 = !_mailWildAlternate002;
        Facing? next = view.Map switch
        {
            ProfileCenter002 => StoryReplay066.Toward(_session, 7, 8),
            "MAP_PETALBURG_CITY" when view is { X: 29, Y: 16 } => Facing.Right,
            "MAP_PETALBURG_CITY" => StoryReplay066.Toward(_session, 29, 16),
            "MAP_ROUTE102" => StoryReplay066.Toward(_session, _mailWildAlternate002 ? 4 : 3, 6),
            _ => throw new InvalidOperationException("Unexpected map after leaving the mailbox: " + view.Map)
        };
        Inject(next?.ToString());
    }

    private void FinishMailWildProof002()
    {
        var carrier = _session.Party.Slots[0]!;
        AssertWrittenMailProofLetter002(carrier.HeldMail002);
        if (carrier.Personality != _mailWildCarrier002 || carrier.HeldItem != ItemId.OrangeMail ||
            _session.GameState.CampaignServices005!.MailboxSnapshot002().Any(row => row is not null) ||
            _session.GameState.Inventory.Count(ItemId.OrangeMail) != 0 || ProfileProofSaveHash002() != _writtenMailStartHash002)
            throw new InvalidOperationException("The battle changed the mail owner or private seed.");

        var encounter = _session.WildObservations.Last(row => row.Result.Status == WildStepStatus.Encountered);
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "mail-wild-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED", CappedFps = Engine.MaxFps, Encounter = encounter,
            Turns = _session.LastWildResults.Where(result => result.Turn is not null).ToArray(),
            carrier.Personality, carrier.CurrentHp, carrier.HeldItem, carrier.HeldMail002, carrier.Moves,
            _session.GameState.RandomState, SaveSha256 = _writtenMailStartHash002,
            _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y, GameplayAutonomy = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("MAIL_WILD002 PASS");
        FinishPokedexProcess002();
    }
}
#endif
