#if DEBUG
using Emerald.Application;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

public partial class TraversalHost
{
    private const string ProfileCenter002 = "MAP_PETALBURG_CITY_POKEMON_CENTER_1F";
    private static readonly EasyChatProfile002 ProfileProofPhrase002 = new(533, 4128, 526, 2611);
    private readonly HashSet<string> _profileProofPhotos002 = [];
    private readonly HashSet<string> _profileProofDialogues002 = [];
    private string? _profileProofOwners002, _profileProofInitialSave002;
    private int _profileProofChoices002, _profileProofEditorSteps002;
    private bool _profileProofSaveAcknowledged002;

    private void DriveEasyChatProfileProof002()
    {
        var events = _session.Events!;
        var view = _session.Snapshot;
        bool read = _route102ProofMode == "easy-chat-profile-read";
        bool press = _route102ProofFrames % 4 == 0;
        if (_route102ProofFrames % 600 == 0)
            GD.Print($"EASY_CHAT_PROGRESS {view.Map} {view.X},{view.Y} {view.Facing} {events.Snapshot.Phase} " +
                $"choice={_profileProofChoices002} editor={_profileProofEditorSteps002} save={_sourceSave008}");

        if (events.EasyChatChoice002 is { } choice)
        {
            int desired = !read && _profileProofChoices002 == 0 ? 2 : 0;
            if (!press) return;
            if (choice.Selection != desired)
            {
                TrainerProofKey(choice.Selection < desired ? Key.Down : Key.Up);
                return;
            }
            if (ProfileProofPhoto002("profile-choice-" + _profileProofChoices002)) return;
            TrainerProofKey(Key.Z);
            _profileProofChoices002++;
            return;
        }
        if (events.EasyChatEditor002 is { Motion: EasyChatMotion002.None } editor)
        {
            if (press) DriveProfileEditorProof002(editor, read);
            return;
        }
        if (events.IsActive)
        {
            Inject(null);
            if (events.Snapshot.Dialogue is not { } message) return;
            _profileProofDialogues002.Add(message.MessageId);
            if (message is { MessageId: "EasyChatPlayerProfile002", TextComplete: true })
            {
                if (message.Text != "BAG A\nPOKéMON FRIEND" || events.CanConfirmDialogue)
                    throw new InvalidOperationException("The source profile printer did not show the committed phrase.");
                ProfileProofPhoto002("profile-field-phrase");
            }
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }

        if (events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked ||
            _session.WarpSnapshot.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true)
        { Inject(null); return; }

        if (_profileProofOwners002 is null)
        {
            if (view.Map != ProfileCenter002 || view is not { X: 11, Y: 3 })
            {
                if (read) throw new InvalidOperationException("Continue did not restore the saved profile location.");
                Facing? direction = view.Map switch
                {
                    "MAP_PETALBURG_CITY_MART" => StoryReplay066.Toward(_session, 3, 7),
                    "MAP_PETALBURG_CITY" => StoryReplay066.Toward(_session, 20, 16),
                    ProfileCenter002 => StoryReplay066.Toward(_session, 11, 3),
                    _ => throw new InvalidOperationException("Unexpected profile approach map: " + view.Map)
                };
                Inject(direction?.ToString());
                return;
            }
            if (view.RemainingTicks > 0) { Inject(null); return; }
            if (view.Facing != Facing.Up) { Inject(Facing.Up.ToString()); return; }
            Inject(null);
            if (!press || _session.SaveBlockedReason is not null) return;
            _profileProofOwners002 = ProfileProofOwnerHash002();
            _profileProofInitialSave002 = ProfileProofSaveHash002();
            TrainerProofKey(Key.Z);
            return;
        }

        if (events.Snapshot.LastResult != "EventCompleted" ||
            _profileProofEditorSteps002 != (read ? 3 : 9))
            throw new InvalidOperationException("Profile event returned before completing its original inputs: " + events.Snapshot.LastResult);

        if (read || _profileProofSaveAcknowledged002 && _sourceSave008 == SourceSavePhase.Closed)
        {
            if (_session.SaveBlockedReason is null) FinishProfileProof002(read);
            return;
        }
        if (!press) return;
        switch (_sourceSave008)
        {
            case SourceSavePhase.Confirm:
            case SourceSavePhase.Overwrite:
                TrainerProofKey(Key.Z);
                return;
            case SourceSavePhase.Success:
                if (ProfileProofPhoto002("profile-saved") || _sourceSounds005?.CuesBusy005 == true) return;
                _profileProofSaveAcknowledged002 = true;
                TrainerProofKey(Key.Z);
                return;
            case SourceSavePhase.Closed:
                if (events.Menus001 is { IsOpen: true } menu)
                {
                    var pause = menu.Snapshot;
                    int save = Array.IndexOf(pause.Entries.ToArray(), "SAVE");
                    if (pause.Page != "Pause" || save < 0) throw new InvalidOperationException("SAVE missing from the field menu.");
                    TrainerProofKey(pause.Selection == save ? Key.Z : pause.Selection < save ? Key.Down : Key.Up);
                }
                else if (_session.SaveBlockedReason is null) TrainerProofKey(Key.Enter);
                return;
            case SourceSavePhase.Writing: return;
            default: throw new InvalidOperationException("Unexpected private SAVE state: " + _sourceSave008);
        }
    }

    private void DriveProfileEditorProof002(EasyChatEditorView002 editor, bool read)
    {
        int step = _profileProofEditorSteps002;
        var page = editor.Page;
        Key key;
        if (read)
        {
            if (step == 0 && page == EasyChatPage002.Phrase)
            {
                if (!editor.Draft.SequenceEqual(new ushort[] {533,4128,526,2611}))
                    throw new InvalidOperationException("A separate process did not restore the saved profile words.");
                if (ProfileProofPhoto002("profile-restored")) return;
                key = Key.X;
            }
            else if (step == 1 && page == EasyChatPage002.ExitPrompt && !editor.Yes) key = Key.Up;
            else if (step == 2 && page == EasyChatPage002.ExitPrompt && editor.Yes) key = Key.Z;
            else throw new InvalidOperationException($"Unexpected restored profile control state {step}:{page}");
        }
        else switch (step)
        {
            case 0 when page == EasyChatPage002.Phrase:
                if (!editor.Draft.SequenceEqual(new ushort[] {2601,4128,526,2611}))
                    throw new InvalidOperationException("The native profile template changed.");
                if (ProfileProofPhoto002("profile-default")) return;
                key = Key.Z; break;
            case 1 when page == EasyChatPage002.Keyboard && !editor.Alphabet:
                if (ProfileProofPhoto002("profile-groups")) return;
                key = Key.Shift; break;
            case 2 when page == EasyChatPage002.Keyboard && editor.Alphabet:
                if (ProfileProofPhoto002("profile-alphabet")) return;
                key = Key.Z; break;
            case 3 when page == EasyChatPage002.Words && editor.Alphabet:
                if (editor.Words.Count == 0 || editor.Words.Any(word => !word.Text.StartsWith("A", StringComparison.Ordinal)))
                    throw new InvalidOperationException("A-to-Z results do not match A.");
                if (ProfileProofPhoto002("profile-a-words")) return;
                key = Key.X; break;
            case 4 when page == EasyChatPage002.Keyboard && editor.Alphabet:
                key = Key.Shift; break;
            case 5 when page == EasyChatPage002.Keyboard && !editor.Alphabet:
                if (editor.Groups[editor.Column] != "TRAINER")
                { TrainerProofKey(Key.Right); return; }
                key = Key.Z; break;
            case 6 when page == EasyChatPage002.Words && !editor.Alphabet:
                if (!editor.Words.Take(4).Select(word => word.Id).SequenceEqual(new ushort[] {533,519,520,538}))
                    throw new InvalidOperationException("TRAINER is not using the native word order.");
                if (ProfileProofPhoto002("profile-trainer-words")) return;
                key = Key.Z; break;
            case 7 when page == EasyChatPage002.Phrase && editor.Draft[0] == 533:
                key = Key.Enter; break;
            case 8 when page == EasyChatPage002.ConfirmPrompt && editor.Yes:
                if (ProfileProofPhoto002("profile-confirm")) return;
                key = Key.Z; break;
            default: throw new InvalidOperationException($"Unexpected profile control state {step}:{page}");
        }
        _profileProofEditorSteps002++;
        TrainerProofKey(key);
    }

    private bool ProfileProofPhoto002(string label)
    {
        if (!_profileProofPhotos002.Add(label)) return false;
        Capture(label);
        return true;
    }

    private string ProfileProofOwnerHash002()
    {
        var saved = _session.CaptureGameSave();
        var state = _session.GameState;
        var owner = state.CampaignServices005!;
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            saved.Party, saved.ActiveSlot, saved.Inventory, saved.WorldRandom, saved.Money, state.PlayerIdentity,
            Stacks = state.Inventory.StackSnapshot008(), Otids = _session.Party.Slots.Select(mon => mon?.OriginalTrainerId),
            Storage = owner.Storage.Snapshot(), PcItems = state.PcItems001.Snapshot(), Pokedex = owner.Acquisition006?.Capture()
        })));
    }

    private string ProfileProofSaveHash002() => Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile)));

    private void FinishProfileProof002(bool read)
    {
        var profile = _session.GameState.CampaignServices005!.EasyChatProfile002;
        var view = _session.Snapshot;
        var owner = ProfileProofOwnerHash002();
        var saveHash = ProfileProofSaveHash002();
        if (profile != ProfileProofPhrase002 || owner != _profileProofOwners002 ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_CHAT_USED") || read != (saveHash == _profileProofInitialSave002) ||
            read && !_profileProofDialogues002.Contains("ProfileMan_Text_YouHaveWonderfulSmile") ||
            !read && (!_profileProofDialogues002.Contains("ProfileMan_Text_EasyChatExplanation") ||
                !_profileProofDialogues002.Contains("ProfileMan_Text_FantasticProfile") ||
                !_profileProofPhotos002.Contains("profile-field-phrase")))
            throw new InvalidOperationException("Profile save, source dialogue or unrelated owners diverged.");
        using var save = JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if (save.RootElement.GetProperty("schemaVersion").GetInt32() != 8)
            throw new InvalidOperationException("Expected the explicit Easy Chat save version.");
        using var file = System.IO.File.Open(Path.Combine(_evidence!, "easy-chat-profile-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, new
        {
            Status = "PASS_DIRECTED", Mode = _route102ProofMode, CappedFps = Engine.MaxFps, Process = System.Environment.ProcessId,
            view.Map, view.X, view.Y, Profile = profile, SaveSha256 = saveHash, BeforeOwnersSha256 = _profileProofOwners002,
            OwnersSha256 = owner, _session.GameState.PlayerIdentity, _session.GameState.RandomState,
            Dialogues = _profileProofDialogues002.Order().ToArray(), Photos = _profileProofPhotos002.Order().ToArray(),
            GameplayAutonomy = "NOT_TESTED", PrivatePartyPositionFlagsRngInjected = false
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("EASY_CHAT_PROFILE002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }
}
#endif
