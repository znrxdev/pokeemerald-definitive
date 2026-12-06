using System.Text.Json;
using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private sealed record CampaignMusicTrack(string Id);
    private sealed record CampaignMusicManifest(CampaignMusicTrack[] Tracks);

    private Button _editMusic = null!;
    private ConfirmationDialog _musicDialog = null!;
    private LineEdit _musicSearch = null!;
    private OptionButton _musicTracks = null!;
    private Label _musicStatus = null!;
    private AudioStreamPlayer _musicPreview = null!;
    private string? _musicRoot;
    private CampaignMusicTrack[] _musicCatalog = [];
    private string? _musicMapId;

    private bool MusicDialogOpen => _musicDialog?.Visible == true;

    private void BuildMusicCommands(Container parent) =>
        _editMusic = Command(parent, "Music…", ShowMusic, "Select, preview, or clear this map's campaign music.");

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
        Command(preview, "Preview", PreviewMusic, "Preview the selected local campaign track.");
        Command(preview, "Stop", () => _musicPreview.Stop(), "Stop the audio preview.");
        form.AddChild(preview);
        _musicDialog.AddChild(form);
        AddChild(_musicDialog);
        _musicPreview = new AudioStreamPlayer { Name = "ForgeMusicPreview", Bus = "Master" };
        AddChild(_musicPreview);
    }

    private void ShowMusic()
    {
        if (ActiveMap is not { } map || _source is null) return;
        _musicMapId = map.Id;
        _musicRoot = FindMusicRoot();
        _musicCatalog = ReadMusicCatalog(_musicRoot);
        _musicSearch.Clear();
        RefreshMusicTracks(map.CampaignMusic);
        _musicDialog.PopupCentered(new Vector2I(620, 340));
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

    private static CampaignMusicTrack[] ReadMusicCatalog(string? root)
    {
        if (root is null) return [];
        string path = Path.Combine(root, "src", "Emerald.Godot", "AudioMusicOriginal005", "manifest.json");
        CampaignMusicManifest? manifest = JsonSerializer.Deserialize<CampaignMusicManifest>(File.ReadAllText(path));
        if (manifest is not { Tracks.Length: > 0 } ||
            manifest.Tracks.Any(track => !track.Id.StartsWith("MUS_", StringComparison.Ordinal) ||
                !NativeContentValidation.IsId(track.Id)))
            throw new InvalidDataException("The local campaign music catalog is missing or invalid.");
        return manifest.Tracks;
    }

    private void RefreshMusicTracks(string? preferred = null)
    {
        string? current = preferred ?? (_musicMapId is not null ? ActiveMap?.CampaignMusic : null);
        _musicTracks.Clear();
        string filter = _musicSearch.Text.Trim();
        foreach (CampaignMusicTrack track in _musicCatalog)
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
        bool available = selected is not null && _musicCatalog.Any(track => track.Id == selected);
        bool wavExists = available && _musicRoot is not null &&
            File.Exists(Path.Combine(_musicRoot, "src", "Emerald.Godot", "AudioMusicOriginal005", selected!.ToLowerInvariant() + ".wav"));
        _musicStatus.Text = selected is null
            ? Tr("No campaign tracks are available. An existing map assignment will be preserved.")
            : selected == assigned && !available
                ? Tr("Current assignment is unavailable in this catalog; it will be preserved unless you choose another track or clear it.")
                : !available
                    ? Tr("This track is not in the local catalog and cannot be assigned.")
                    : wavExists
                        ? $"{Tr("Assigned")}: {assigned ?? Tr("none")}  ·  {Tr("Preview available")}"
                        : $"{Tr("Assigned")}: {assigned ?? Tr("none")}  ·  {Tr("Audio preview unavailable")}";
    }

    private void PreviewMusic()
    {
        _musicPreview.Stop();
        if (_musicTracks.Selected < 0 || _musicRoot is null) return;
        string id = _musicTracks.GetItemMetadata(_musicTracks.Selected).AsString();
        string path = Path.Combine(_musicRoot, "src", "Emerald.Godot", "AudioMusicOriginal005", id.ToLowerInvariant() + ".wav");
        if (!_musicCatalog.Any(track => track.Id == id) || !File.Exists(path))
        {
            RefreshMusicStatus();
            return;
        }
        _musicPreview.Stream = AudioStreamWav.LoadFromFile(path)
            ?? throw new InvalidDataException($"Unable to load campaign music preview: {id}.");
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
