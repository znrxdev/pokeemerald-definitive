#if DEBUG
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private enum WrittenMailProofPhase { Begin, Write, ReadParty, Take, Walk, ReadPc, Give, ClosePc, Save, Finish, Wild }
    private static readonly ushort[] WrittenMailProofWords = [533,65535,65535,65535,65535,65535,65535,65535,519];
    private readonly HashSet<string> _writtenMailPhotos = [];
    private WrittenMailProofPhase _writtenMailPhase;
    private int _writtenMailStep;
    private string? _writtenMailStartHash;
    private Sfc32State _writtenMailRng;
    private bool _mailWildAlternate;
    private uint _mailWildCarrier;

    private void DriveWrittenMailProof()
    {
        bool wild = _route102ProofMode == "written-mail-wild";
        bool read = wild || _route102ProofMode == "written-mail-read";
        if (!read && _orangeMailProofStep < 8) { DriveOrangeMailProof(); return; }

        var events = _session.Events!;
        var view = _session.Snapshot;
        var menu = events.Menus!;
        bool press = _route102ProofFrames % 8 == 0;
        if (_route102ProofFrames % 600 == 0)
            GD.Print($"WRITTEN_MAIL_PROGRESS {_writtenMailPhase}:{_writtenMailStep} {view.Map} {view.X},{view.Y} {menu.Page} {events.Snapshot.Phase}");

        if (_writtenMailPhase == WrittenMailProofPhase.Begin)
        {
            _writtenMailStartHash = ProfileProofSaveHash();
            _writtenMailRng = _session.GameState.RandomState;
            if (read) AssertWrittenMailProofLetter(_session.GameState.CampaignServices!.MailboxSnapshot()[0]);
            _writtenMailPhase = read ? WrittenMailProofPhase.Walk : WrittenMailProofPhase.Write;
        }
        if (_writtenMailPhase == WrittenMailProofPhase.Wild)
        {
            DriveMailWildProof(press);
            return;
        }
        if (menu.MailEditor is { } editor)
        {
            if (press && editor.Motion == EasyChatMotion.None) DriveWrittenMailEditor(editor);
            return;
        }
        if (menu.IsOpen)
        {
            Inject(null);
            if (press && menu.Snapshot.MailPreview?.Ready != false) DriveWrittenMailMenu(menu.Snapshot, read);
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

        switch (_writtenMailPhase)
        {
            case WrittenMailProofPhase.Write:
            case WrittenMailProofPhase.ReadParty:
            case WrittenMailProofPhase.Take:
                if (press) TrainerProofKey(Key.Enter);
                break;
            case WrittenMailProofPhase.Walk:
                if (view.Map == ProfileCenter && view is { X: 10, Y: 2 })
                {
                    if (view.RemainingTicks > 0) { Inject(null); return; }
                    if (view.Facing != Facing.Up) { Inject(Facing.Up.ToString()); return; }
                    Inject(null);
                    if (!press || _session.SaveBlockedReason is not null) return;
                    _writtenMailRng = _session.GameState.RandomState;
                    _writtenMailPhase = WrittenMailProofPhase.ReadPc;
                    TrainerProofKey(Key.Z);
                    return;
                }
                if (read) throw new InvalidOperationException("The PC save did not restore its source field position.");
                Facing? direction = view.Map switch
                {
                    "MAP_PETALBURG_CITY_MART" => StoryReplay.Toward(_session, 3, 7),
                    "MAP_PETALBURG_CITY" => StoryReplay.Toward(_session, 20, 16),
                    ProfileCenter => StoryReplay.Toward(_session, 10, 2),
                    _ => throw new InvalidOperationException("Unexpected mail approach: " + view.Map)
                };
                Inject(direction?.ToString());
                break;
            case WrittenMailProofPhase.ClosePc:
                if (wild)
                {
                    var carrier = _session.Party.Slots[0]!;
                    AssertWrittenMailProofLetter(carrier.HeldMail002);
                    _mailWildCarrier = carrier.Personality;
                    _writtenMailPhase = WrittenMailProofPhase.Wild;
                }
                else _writtenMailPhase = read ? WrittenMailProofPhase.Finish : WrittenMailProofPhase.Save;
                break;
            case WrittenMailProofPhase.Save:
                if (press) DriveWrittenMailSave();
                break;
            case WrittenMailProofPhase.Finish:
                if (_sourceSave == SourceSavePhase.Closed && _session.SaveBlockedReason is null) FinishWrittenMailProof(read);
                break;
            default: throw new InvalidOperationException("The source PC event exited before the mail action.");
        }
    }

    private void DriveWrittenMailEditor(EasyChatEditorView editor)
    {
        Key key = _writtenMailStep switch
        {
            0 when editor is { Page: EasyChatPage.Phrase, PhraseRow: 0 } => Key.Z,
            1 or 8 when editor.Page == EasyChatPage.Keyboard && editor.Groups[0] == "TRAINER" => Key.Z,
            2 when editor.Page == EasyChatPage.Words && editor.Words[0].Id == 533 => Key.Z,
            >= 3 and <= 6 when editor.Page == EasyChatPage.Phrase && editor.Draft[0] == 533 => Key.Down,
            7 when editor is { Page: EasyChatPage.Phrase, PhraseRow: 4, PhraseColumn: 0 } => Key.Z,
            9 when editor.Page == EasyChatPage.Words && editor.Words[1].Id == 519 => Key.Right,
            10 when editor is { Page: EasyChatPage.Words, Column: 1 } => Key.Z,
            11 when editor.Page == EasyChatPage.Phrase && editor.Draft.SequenceEqual(WrittenMailProofWords) => Key.Enter,
            12 when editor is { Page: EasyChatPage.ConfirmPrompt, Yes: true } => Key.Z,
            _ => throw new InvalidOperationException($"Unexpected nine-word editor state {_writtenMailStep}:{editor.Page}.")
        };
        if (_writtenMailStep is 0 or 1 or 2 or 7 or 12 &&
            WrittenMailPhoto("mail-editor-" + _writtenMailStep)) return;
        _writtenMailStep++;
        TrainerProofKey(key);
    }

    private void DriveWrittenMailMenu(CampaignMenuView view, bool read)
    {
        if (_writtenMailPhase == WrittenMailProofPhase.Write)
        {
            switch (view.Page)
            {
                case "Pause": SelectWrittenMailLabel(view, "BAG"); return;
                case "Bag":
                    if (view.Pocket != 0) TrainerProofKey(Key.Right);
                    else if (view.Selection < view.Items.Count && view.Items[view.Selection].Id == ItemId.OrangeMail)
                        TrainerProofKey(Key.Z);
                    else TrainerProofKey(Key.Down);
                    return;
                case "BagAction": TrainerProofKey(view.Selection == 1 ? Key.Z : Key.Right); return;
                case "GiveTarget": TrainerProofKey(Key.Z); return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter(_session.Party.Slots[0]!.HeldMail002);
                    _writtenMailPhase = WrittenMailProofPhase.ReadParty;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase is WrittenMailProofPhase.ReadParty or WrittenMailProofPhase.Take)
        {
            switch (view.Page)
            {
                case "Bag": TrainerProofKey(Key.X); return;
                case "Pause": SelectWrittenMailLabel(view, "POKéMON"); return;
                case "Party": TrainerProofKey(Key.Z); return;
                case "PartyAction": SelectWrittenMailLabel(view, "MAIL"); return;
                case "PartyMail002":
                    SelectWrittenMailLabel(view, _writtenMailPhase == WrittenMailProofPhase.ReadParty ? "READ" : "TAKE");
                    return;
                case "MailRead002":
                    AssertWrittenMailProofLetter(view.MailPreview?.Letter);
                    if (WrittenMailPhoto("mail-equipped-read")) return;
                    _writtenMailPhase = WrittenMailProofPhase.Take;
                    TrainerProofKey(Key.X);
                    return;
                case "MailSend002":
                    if (WrittenMailPhoto("mail-send-confirm")) return;
                    SelectWrittenMailLabel(view, "YES");
                    return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter(_session.GameState.CampaignServices!.MailboxSnapshot()[0]);
                    if (_session.Party.Slots[0]!.HeldItem is not null || _session.GameState.RandomState != _writtenMailRng)
                        throw new InvalidOperationException("Sending mail changed its carrier, other items or RNG.");
                    _writtenMailPhase = WrittenMailProofPhase.Walk;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase is WrittenMailProofPhase.ReadPc or WrittenMailProofPhase.Give)
        {
            switch (view.Page)
            {
                case "PCMain": TrainerProofKey(view.Selection == 1 ? Key.Z : Key.Down); return;
                case "PlayerPC": SelectWrittenMailLabel(view, "MAILBOX"); return;
                case "Mailbox002":
                    if (WrittenMailPhoto("mailbox-list")) return;
                    SelectWrittenMailLabel(view, _session.PlayerName);
                    return;
                case "MailboxAction002":
                    if (WrittenMailPhoto("mailbox-actions")) return;
                    SelectWrittenMailLabel(view, _writtenMailPhase == WrittenMailProofPhase.Give ? "GIVE" : "READ");
                    return;
                case "MailRead002":
                    AssertWrittenMailProofLetter(view.MailPreview?.Letter);
                    if (WrittenMailPhoto("mailbox-read")) return;
                    _writtenMailPhase = read ? WrittenMailProofPhase.Give : WrittenMailProofPhase.ClosePc;
                    TrainerProofKey(Key.X);
                    return;
                case "MailboxGive002": TrainerProofKey(Key.Z); return;
                case "PartyNotice":
                    AssertWrittenMailProofLetter(_session.Party.Slots[0]!.HeldMail002);
                    if (WrittenMailPhoto("mailbox-gave")) return;
                    _writtenMailPhase = WrittenMailProofPhase.ClosePc;
                    TrainerProofKey(Key.Z);
                    return;
            }
        }
        else if (_writtenMailPhase is WrittenMailProofPhase.Walk or WrittenMailProofPhase.ClosePc)
        { TrainerProofKey(Key.X); return; }
        else if (_writtenMailPhase == WrittenMailProofPhase.Save && view.Page == "Pause")
        { SelectWrittenMailLabel(view, "SAVE"); return; }

        throw new InvalidOperationException($"Unexpected source mail menu {_writtenMailPhase}:{view.Page}.");
    }

    private void DriveWrittenMailSave()
    {
        switch (_sourceSave)
        {
            case SourceSavePhase.Closed: if (_session.SaveBlockedReason is null) TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Confirm:
            case SourceSavePhase.Overwrite: TrainerProofKey(Key.Z); break;
            case SourceSavePhase.Success:
                if (WrittenMailPhoto("mail-save") || _sourceSounds?.CuesBusy == true) return;
                _writtenMailPhase = WrittenMailProofPhase.Finish;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Writing: break;
            default: throw new InvalidOperationException("Unexpected mail save state: " + _sourceSave);
        }
    }

    private void SelectWrittenMailLabel(CampaignMenuView view, string label)
    {
        int index = Array.IndexOf(view.Entries.ToArray(), label);
        if (index < 0) throw new InvalidOperationException($"Missing {label} on {view.Page}.");
        TrainerProofKey(view.Selection == index ? Key.Z : view.Selection < index ? Key.Down : Key.Up);
    }

    private bool WrittenMailPhoto(string label)
    {
        if (!_writtenMailPhotos.Add(label)) return false;
        Capture(label);
        return true;
    }

    private void AssertWrittenMailProofLetter(WrittenMail? letter)
    {
        if (letter is null || letter.Item != ItemId.OrangeMail || !letter.Words.SequenceEqual(WrittenMailProofWords) ||
            letter.Species != 252 || letter.Author != _session.PlayerName ||
            letter.AuthorTrainerId != _session.GameState.PlayerIdentity!.OriginalTrainerId)
            throw new InvalidOperationException("Orange Mail payload diverged from the chosen source words and author.");
    }

    private void FinishWrittenMailProof(bool read)
    {
        var state = _session.GameState;
        var mailbox = state.CampaignServices!.MailboxSnapshot();
        var letter = read ? _session.Party.Slots[0]!.HeldMail002 : mailbox[0];
        AssertWrittenMailProofLetter(letter);
        string saveHash = ProfileProofSaveHash();
        if (mailbox.Count(row => row is not null) != (read ? 0 : 1) ||
            _session.Party.Slots[0]!.HeldItem != (read ? ItemId.OrangeMail : null) ||
            state.Inventory.Count(ItemId.OrangeMail) != 0 || state.RandomState != _writtenMailRng ||
            read != (saveHash == _writtenMailStartHash))
            throw new InvalidOperationException("The mail workflow duplicated paper, changed RNG or changed the wrong save.");
        using var save = JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if (CanonicalProofState(save).GetProperty("campaign").GetProperty("writtenMail").ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Missing writtenMail in the campaign save.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "written-mail-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED", Mode = _route102ProofMode, CappedFps = Engine.MaxFps,
            _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y,
            Letter = letter, state.PlayerIdentity, state.RandomState, SaveSha256 = saveHash,
            Mailbox = mailbox.Count(row => row is not null), Equipped = _session.Party.Slots[0]!.HeldItem,
            Photos = _writtenMailPhotos.Order().ToArray(), GameplayAutonomy = "NOT_TESTED",
            PrivatePartyPositionFlagsRngInjected = false
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("WRITTEN_MAIL002 PASS " + _route102ProofMode);
        FinishPokedexProcess();
    }

    private void DriveMailWildProof(bool press)
    {
        var view = _session.Snapshot;
        if (_session.WildMenu is { } menu)
        {
            Inject(null);
            if (!press) return;
            if (view.Map != "MAP_ROUTE102") throw new InvalidOperationException("Expected a Route 102 encounter.");
            var battle = menu.Snapshot;
            if (battle.Phase == "Actions" && WrittenMailPhoto("mail-wild-actions")) return;
            if (battle.Phase == "Moves")
            {
                int index = Enumerable.Range(0, battle.Moves.Count).First(i =>
                    battle.Moves[i].Pp > 0 && MoveCatalog.Get(battle.Moves[i].Id).Power > 0);
                if (battle.MoveSelection != index)
                {
                    TrainerProofKey(BattleMenuGrid.Toward(battle.MoveSelection, index) switch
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
            if (_session.SaveBlockedReason is null) FinishMailWildProof();
            return;
        }

        if (view.Map == "MAP_ROUTE102" && view.Y == 6 && view.X == (_mailWildAlternate ? 4 : 3))
            _mailWildAlternate = !_mailWildAlternate;
        Facing? next = view.Map switch
        {
            ProfileCenter => StoryReplay.Toward(_session, 7, 8),
            "MAP_PETALBURG_CITY" when view is { X: 29, Y: 16 } => Facing.Right,
            "MAP_PETALBURG_CITY" => StoryReplay.Toward(_session, 29, 16),
            "MAP_ROUTE102" => StoryReplay.Toward(_session, _mailWildAlternate ? 4 : 3, 6),
            _ => throw new InvalidOperationException("Unexpected map after leaving the mailbox: " + view.Map)
        };
        Inject(next?.ToString());
    }

    private void FinishMailWildProof()
    {
        var carrier = _session.Party.Slots[0]!;
        AssertWrittenMailProofLetter(carrier.HeldMail002);
        if (carrier.Personality != _mailWildCarrier || carrier.HeldItem != ItemId.OrangeMail ||
            _session.GameState.CampaignServices!.MailboxSnapshot().Any(row => row is not null) ||
            _session.GameState.Inventory.Count(ItemId.OrangeMail) != 0 || ProfileProofSaveHash() != _writtenMailStartHash)
            throw new InvalidOperationException("The battle changed the mail owner or private seed.");

        var encounter = _session.WildObservations.Last(row => row.Result.Status == WildStepStatus.Encountered);
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "mail-wild-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED", CappedFps = Engine.MaxFps, Encounter = encounter,
            Turns = _session.LastWildResults.Where(result => result.Turn is not null).ToArray(),
            carrier.Personality, carrier.CurrentHp, carrier.HeldItem, carrier.HeldMail002, carrier.Moves,
            _session.GameState.RandomState, SaveSha256 = _writtenMailStartHash,
            _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y, GameplayAutonomy = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("MAIL_WILD002 PASS");
        FinishPokedexProcess();
    }
}
#endif
