using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private Button _editMusic = null!;
    private ConfirmationDialog _musicDialog = null!;
    private LineEdit _musicSearch = null!;
    private OptionButton _musicTracks = null!;
    private Label _musicStatus = null!;
    private AudioStreamPlayer _musicPreview = null!;
    private IReadOnlyList<ForgeMusicOption> _musicCatalog = [];
    private string? _musicMapId;

    private bool MusicDialogOpen => _musicDialog?.Visible == true;

    private void BuildMusicCommands(Container parent) =>
        _editMusic = Command(parent, "Music…", () => TryWork(ShowMusic), "Select, preview, or clear this map's campaign music.");

    private void BuildMusicDialog()
    {
        _musicDialog = new ConfirmationDialog
        {
            Title = Tr("Campaign music"), OkButtonText = Tr("Assign track"), DialogHideOnOk = false
        };
        _musicDialog.Confirmed += ApplyMusic;
        _musicDialog.AddButton(Tr("Clear assignment"), true, "clear");
        _musicDialog.CustomAction += action =>
        {
            if (action != "clear" || _source is not { } source || _musicMapId is not { } mapId) return;
            Commit(ForgeWorkspace.SetCampaignMusic(source.Project, mapId, null));
            _musicPreview.Stop();
            _musicDialog.Hide();
        };

        var form = Column(7);
        _musicSearch = new LineEdit { PlaceholderText = Tr("Search by track ID or name"), ClearButtonEnabled = true };
        _musicSearch.TextChanged += _ => RefreshMusicTracks();
        AddField(form, "Search", _musicSearch);
        _musicTracks = new OptionButton { CustomMinimumSize = new Vector2(440, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _musicTracks.ItemSelected += _ => RefreshMusicStatus();
        AddField(form, "Track", _musicTracks);
        _musicStatus = TextLabel("", 12, StudioTheme.Muted);
        _musicStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        form.AddChild(_musicStatus);
        var preview = Row(6);
        Command(preview, "Preview", () => TryWork(PreviewMusic), "Preview the selected local campaign track.");
        Command(preview, "Stop", () => _musicPreview.Stop(), "Stop the audio preview.");
        form.AddChild(preview);
        _musicDialog.AddChild(form);
        AddChild(_musicDialog);
        _musicPreview = new AudioStreamPlayer { Name = "ForgeMusicPreview", Bus = "Master" };
        AddChild(_musicPreview);
        _musicDialog.VisibilityChanged += () =>
        {
            if (!_musicDialog.Visible) _musicPreview.Stop();
        };
    }

    private void ShowMusic()
    {
        if (ActiveMap is not { } map || _source is null) return;
        _musicMapId = map.Id;
        string? root = FindMusicRoot();
        string? game = root is null ? null : Path.Combine(root, "build", "windows-x64", "PokemonEmeraldDefinitive.exe");
        OpenMusicAssignment(map, root, game);
    }

    private void OpenMusicAssignment(NativeMap map, string? root, string? game)
    {
        _musicCatalog = root is null ? [] : GameMusic.ListTracks(root, File.Exists(game) ? game : null);
        _musicSearch.Clear();
        RefreshMusicTracks(map.CampaignMusic);
        _musicDialog.PopupCentered(new Vector2I(620, 340));
    }

    private void EventMusic(int index, string? current)
    {
        var trackId = EventIdInput(current ?? "");
        trackId.PlaceholderText = Tr("Restore map music");
        trackId.TextChanged += text =>
        {
            string id = text.Trim();
            UpdateEventAction<SceneMusicAction>(index, action => action with { Track = id.Length == 0 ? null : id });
        };
        AddField(_eventProperties, "Track ID", trackId);
        var browse = new MenuButton { Text = Tr("Browse campaign tracks…") };
        _eventProperties.AddChild(browse);
        var popup = browse.GetPopup();
        popup.AboutToPopup += () =>
        {
            if (popup.ItemCount > 0) return;
            popup.AddItem(Tr("Restore map music"), 0);
            TryWork(() =>
            {
                if (_musicCatalog.Count == 0 && FindMusicRoot() is { } root)
                    _musicCatalog = GameMusic.ListTracks(root, File.Exists(_playtestGame) ? _playtestGame : null);
                if (_musicCatalog.Count == 0)
                    popup.AddSeparator(Tr("No local tracks available"));
                foreach (var track in _musicCatalog)
                {
                    popup.AddItem($"{ReadableMusicName(track.Id)} · {track.Id}");
                    popup.SetItemMetadata(popup.ItemCount - 1, track.Id);
                }
            });
        };
        popup.IndexPressed += selected =>
        {
            trackId.Text = selected == 0 ? "" : popup.GetItemMetadata((int)selected).AsString();
            trackId.EmitSignal(LineEdit.SignalName.TextChanged, trackId.Text);
        };
        _eventProperties.AddChild(TextLabel("Leave the track ID blank to restore map music.", 13, StudioTheme.Muted));
    }

    private string? FindMusicRoot()
    {
        string?[] starts = [_legacyRoot, _source is { } source ? Path.GetDirectoryName(source.Path) : null,
            Directory.GetCurrentDirectory(), Path.GetDirectoryName(OS.GetExecutablePath())];
        foreach (string? start in starts)
        for (var directory = start is null ? null : new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        {
            string catalog = Path.Combine(directory.FullName, "src", "Emerald.Godot", "AudioMusicOriginal005", "manifest.json");
            if (File.Exists(catalog)) return directory.FullName;
        }
        return null;
    }

    private void RefreshMusicTracks(string? preferred = null)
    {
        string? current = preferred ?? (_musicMapId is not null ? ActiveMap?.CampaignMusic : null);
        _musicTracks.Clear();
        string filter = _musicSearch.Text.Trim();
        foreach (var track in _musicCatalog)
        {
            string name = ReadableMusicName(track.Id);
            if (!track.Id.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            int index = _musicTracks.ItemCount;
            _musicTracks.AddItem($"{name} · {track.Id}");
            _musicTracks.SetItemMetadata(index, track.Id);
            if (track.Id == current) _musicTracks.Select(index);
        }
        if (current is not null && !_musicCatalog.Any(track => track.Id == current))
        {
            int index = _musicTracks.ItemCount;
            _musicTracks.AddItem($"{Tr("Unavailable in this catalog")} · {current}");
            _musicTracks.SetItemMetadata(index, current);
            _musicTracks.Select(index);
        }
        if (_musicTracks.Selected < 0 && _musicTracks.ItemCount > 0) _musicTracks.Select(0);
        RefreshMusicStatus();
    }

    private void RefreshMusicStatus()
    {
        string? selected = _musicTracks.Selected < 0 ? null : _musicTracks.GetItemMetadata(_musicTracks.Selected).AsString();
        string? assigned = ActiveMap?.CampaignMusic;
        bool available = _musicCatalog.Any(track => track.Id == selected);
        _musicStatus.Text = selected is null
            ? Tr("No campaign tracks are available. An existing map assignment will be preserved.")
            : selected == assigned && !available
                ? Tr("Current assignment is unavailable in this catalog; it will be preserved unless you choose another track or clear it.")
                : !available
                    ? Tr("This track is not in the local catalog and cannot be assigned.")
                    : Tr("Assigned {0} · Preview available").FormatWith(assigned ?? Tr("none"));
    }

    private void PreviewMusic()
    {
        _musicPreview.Stop();
        if (_musicTracks.Selected < 0) return;
        string id = _musicTracks.GetItemMetadata(_musicTracks.Selected).AsString();
        if (_musicCatalog.FirstOrDefault(track => track.Id == id) is not { } track || !File.Exists(track.WavePath))
        {
            RefreshMusicStatus();
            return;
        }
        var stream = AudioStreamWav.LoadFromFile(track.WavePath)
            ?? throw new InvalidDataException($"Unable to load campaign music preview: {id}.");
        if (track.Looping)
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopBegin = track.LoopBeginFrame;
            stream.LoopEnd = track.LoopEndFrame;
        }
        _musicPreview.Stream = stream;
        _musicPreview.Play();
    }

    private void ApplyMusic()
    {
        if (_source is not { } source || _musicMapId is not { } mapId || _musicTracks.Selected < 0) return;
        string id = _musicTracks.GetItemMetadata(_musicTracks.Selected).AsString();
        if (!_musicCatalog.Any(track => track.Id == id) && ActiveMap?.CampaignMusic != id)
        {
            _musicStatus.Text = Tr("Choose an available campaign track or clear the assignment.");
            return;
        }
        Commit(ForgeWorkspace.SetCampaignMusic(source.Project, mapId, id));
        _musicPreview.Stop();
        _musicDialog.Hide();
    }

    private static string ReadableMusicName(string id) =>
        string.Join(' ', id["MUS_".Length..].Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
}
