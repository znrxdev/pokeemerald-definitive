#if DEBUG
using Emerald.Application;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

public partial class TraversalHost
{
    private const string ProfileCenter = "MAP_PETALBURG_CITY_POKEMON_CENTER_1F";
    private static readonly EasyChatProfile ProfileProofPhrase = new(533, 4128, 526, 2611);
    private readonly HashSet<string> _profileProofPhotos = [];
    private readonly HashSet<string> _profileProofDialogues = [];
    private string? _profileProofOwners, _profileProofInitialSave;
    private int _profileProofChoices, _profileProofEditorSteps;
    private bool _profileProofSaveAcknowledged;

    private void DriveEasyChatProfileProof()
    {
        var events = _session.Events!;
        var view = _session.Snapshot;
        bool read = _route102ProofMode == "easy-chat-profile-read";
        bool press = _route102ProofFrames % 4 == 0;
        if (_route102ProofFrames % 600 == 0)
            GD.Print($"EASY_CHAT_PROGRESS {view.Map} {view.X},{view.Y} {view.Facing} {events.Snapshot.Phase} " +
                $"choice={_profileProofChoices} editor={_profileProofEditorSteps} save={_sourceSave}");

        if (events.EasyChatChoice is { } choice)
        {
            int desired = !read && _profileProofChoices == 0 ? 2 : 0;
            if (!press) return;
            if (choice.Selection != desired)
            {
                TrainerProofKey(choice.Selection < desired ? Key.Down : Key.Up);
                return;
            }
            if (ProfileProofPhoto("profile-choice-" + _profileProofChoices)) return;
            TrainerProofKey(Key.Z);
            _profileProofChoices++;
            return;
        }
        if (events.EasyChatEditor is { Motion: EasyChatMotion.None } editor)
        {
            if (press) DriveProfileEditorProof(editor, read);
            return;
        }
        if (events.IsActive)
        {
            Inject(null);
            if (events.Snapshot.Dialogue is not { } message) return;
            _profileProofDialogues.Add(message.MessageId);
            if (message is { MessageId: "EasyChatPlayerProfile002", TextComplete: true })
            {
                if (message.Text != "BAG A\nPOKéMON FRIEND" || events.CanConfirmDialogue)
                    throw new InvalidOperationException("The source profile printer did not show the committed phrase.");
                ProfileProofPhoto("profile-field-phrase");
            }
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }

        if (events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked ||
            _session.WarpSnapshot.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true)
        { Inject(null); return; }

        if (_profileProofOwners is null)
        {
            if (view.Map != ProfileCenter || view is not { X: 11, Y: 3 })
            {
                if (read) throw new InvalidOperationException("Continue did not restore the saved profile location.");
                Facing? direction = view.Map switch
                {
                    "MAP_PETALBURG_CITY_MART" => StoryReplay.Toward(_session, 3, 7),
                    "MAP_PETALBURG_CITY" => StoryReplay.Toward(_session, 20, 16),
                    ProfileCenter => StoryReplay.Toward(_session, 11, 3),
                    _ => throw new InvalidOperationException("Unexpected profile approach map: " + view.Map)
                };
                Inject(direction?.ToString());
                return;
            }
            if (view.RemainingTicks > 0) { Inject(null); return; }
            if (view.Facing != Facing.Up) { Inject(Facing.Up.ToString()); return; }
            Inject(null);
            if (!press || _session.SaveBlockedReason is not null) return;
            _profileProofOwners = ProfileProofOwnerHash();
            _profileProofInitialSave = ProfileProofSaveHash();
            TrainerProofKey(Key.Z);
            return;
        }

        if (events.Snapshot.LastResult != "EventCompleted" ||
            _profileProofEditorSteps != (read ? 3 : 9))
            throw new InvalidOperationException("Profile event returned before completing its original inputs: " + events.Snapshot.LastResult);

        if (read || _profileProofSaveAcknowledged && _sourceSave == SourceSavePhase.Closed)
        {
            if (_session.SaveBlockedReason is null) FinishProfileProof(read);
            return;
        }
        if (!press) return;
        switch (_sourceSave)
        {
            case SourceSavePhase.Confirm:
            case SourceSavePhase.Overwrite:
                TrainerProofKey(Key.Z);
                return;
            case SourceSavePhase.Success:
                if (ProfileProofPhoto("profile-saved") || _sourceSounds?.CuesBusy == true) return;
                _profileProofSaveAcknowledged = true;
                TrainerProofKey(Key.Z);
                return;
            case SourceSavePhase.Closed:
                if (events.Menus is { IsOpen: true } menu)
                {
                    var pause = menu.Snapshot;
                    int save = Array.IndexOf(pause.Entries.ToArray(), "SAVE");
                    if (pause.Page != "Pause" || save < 0) throw new InvalidOperationException("SAVE missing from the field menu.");
                    TrainerProofKey(pause.Selection == save ? Key.Z : pause.Selection < save ? Key.Down : Key.Up);
                }
                else if (_session.SaveBlockedReason is null) TrainerProofKey(Key.Enter);
                return;
            case SourceSavePhase.Writing: return;
            default: throw new InvalidOperationException("Unexpected private SAVE state: " + _sourceSave);
        }
    }

    private void DriveProfileEditorProof(EasyChatEditorView editor, bool read)
    {
        int step = _profileProofEditorSteps;
        var page = editor.Page;
        Key key;
        if (read)
        {
            if (step == 0 && page == EasyChatPage.Phrase)
            {
                if (!editor.Draft.SequenceEqual(new ushort[] {533,4128,526,2611}))
                    throw new InvalidOperationException("A separate process did not restore the saved profile words.");
                if (ProfileProofPhoto("profile-restored")) return;
                key = Key.X;
            }
            else if (step == 1 && page == EasyChatPage.ExitPrompt && !editor.Yes) key = Key.Up;
            else if (step == 2 && page == EasyChatPage.ExitPrompt && editor.Yes) key = Key.Z;
            else throw new InvalidOperationException($"Unexpected restored profile control state {step}:{page}");
        }
        else switch (step)
        {
            case 0 when page == EasyChatPage.Phrase:
                if (!editor.Draft.SequenceEqual(new ushort[] {2601,4128,526,2611}))
                    throw new InvalidOperationException("The native profile template changed.");
                if (ProfileProofPhoto("profile-default")) return;
                key = Key.Z; break;
            case 1 when page == EasyChatPage.Keyboard && !editor.Alphabet:
                if (ProfileProofPhoto("profile-groups")) return;
                key = Key.Shift; break;
            case 2 when page == EasyChatPage.Keyboard && editor.Alphabet:
                if (ProfileProofPhoto("profile-alphabet")) return;
                key = Key.Z; break;
            case 3 when page == EasyChatPage.Words && editor.Alphabet:
                if (editor.Words.Count == 0 || editor.Words.Any(word => !word.Text.StartsWith("A", StringComparison.Ordinal)))
                    throw new InvalidOperationException("A-to-Z results do not match A.");
                if (ProfileProofPhoto("profile-a-words")) return;
                key = Key.X; break;
            case 4 when page == EasyChatPage.Keyboard && editor.Alphabet:
                key = Key.Shift; break;
            case 5 when page == EasyChatPage.Keyboard && !editor.Alphabet:
                if (editor.Groups[editor.Column] != "TRAINER")
                { TrainerProofKey(Key.Right); return; }
                key = Key.Z; break;
            case 6 when page == EasyChatPage.Words && !editor.Alphabet:
                if (!editor.Words.Take(4).Select(word => word.Id).SequenceEqual(new ushort[] {533,519,520,538}))
                    throw new InvalidOperationException("TRAINER is not using the native word order.");
                if (ProfileProofPhoto("profile-trainer-words")) return;
                key = Key.Z; break;
            case 7 when page == EasyChatPage.Phrase && editor.Draft[0] == 533:
                key = Key.Enter; break;
            case 8 when page == EasyChatPage.ConfirmPrompt && editor.Yes:
                if (ProfileProofPhoto("profile-confirm")) return;
                key = Key.Z; break;
            default: throw new InvalidOperationException($"Unexpected profile control state {step}:{page}");
        }
        _profileProofEditorSteps++;
        TrainerProofKey(key);
    }

    private bool ProfileProofPhoto(string label)
    {
        if (!_profileProofPhotos.Add(label)) return false;
        Capture(label);
        return true;
    }

    private string ProfileProofOwnerHash()
    {
        var saved = _session.CaptureGameSave();
        var state = _session.GameState;
        var owner = state.CampaignServices!;
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            saved.Party, saved.ActiveSlot, saved.Inventory, saved.WorldRandom, saved.Money, state.PlayerIdentity,
            Stacks = state.Inventory.StackSnapshot(), Otids = _session.Party.Slots.Select(mon => mon?.OriginalTrainerId),
            Storage = owner.Storage.Snapshot(), PcItems = state.PcItems.Snapshot(), Pokedex = owner.Acquisition?.Capture()
        })));
    }

    private string ProfileProofSaveHash() => Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile)));

    private void FinishProfileProof(bool read)
    {
        var profile = _session.GameState.CampaignServices!.EasyChatProfile;
        var view = _session.Snapshot;
        var owner = ProfileProofOwnerHash();
        var saveHash = ProfileProofSaveHash();
        if (profile != ProfileProofPhrase || owner != _profileProofOwners ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_CHAT_USED") || read != (saveHash == _profileProofInitialSave) ||
            read && !_profileProofDialogues.Contains("ProfileMan_Text_YouHaveWonderfulSmile") ||
            !read && (!_profileProofDialogues.Contains("ProfileMan_Text_EasyChatExplanation") ||
                !_profileProofDialogues.Contains("ProfileMan_Text_FantasticProfile") ||
                !_profileProofPhotos.Contains("profile-field-phrase")))
            throw new InvalidOperationException("Profile save, source dialogue or unrelated owners diverged.");
        using var save = JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if (CanonicalProofState(save).GetProperty("campaign").GetProperty("easyChatProfile").ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Missing easyChatProfile in the campaign save.");
        using var file = System.IO.File.Open(Path.Combine(_evidence!, "easy-chat-profile-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, new
        {
            Status = "PASS_DIRECTED", Mode = _route102ProofMode, CappedFps = Engine.MaxFps, Process = System.Environment.ProcessId,
            view.Map, view.X, view.Y, Profile = profile, SaveSha256 = saveHash, BeforeOwnersSha256 = _profileProofOwners,
            OwnersSha256 = owner, _session.GameState.PlayerIdentity, _session.GameState.RandomState,
            Dialogues = _profileProofDialogues.Order().ToArray(), Photos = _profileProofPhotos.Order().ToArray(),
            GameplayAutonomy = "NOT_TESTED", PrivatePartyPositionFlagsRngInjected = false
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("EASY_CHAT_PROFILE002 PASS " + _route102ProofMode);
        FinishPokedexProcess();
    }
}
#endif
