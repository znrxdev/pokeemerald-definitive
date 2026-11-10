using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Emerald.Application;

internal enum SaveWritePhase { AfterWrite, BeforePublish }
public sealed record SaveSlotReview008(string? Sha256, bool DifferentAdventure,
    string? Map = null, string? PlayerName = null, DateTime? LastWriteUtc = null);
public sealed record SavedAdventureSummary(string PlayerName, string Map, DateTime LastWriteUtc);

/// <summary>GameSave disk adapter. Published state is fully prepared and validated first.
/// Windows support is explicitly bounded to local NTFS and same-directory replacement.</summary>
public sealed class GameSaveStore
{
    private readonly string _directory;
    private readonly Action<SaveWritePhase>? _failureProbe;
    public GameSaveStore(string directory) : this(directory, null) { }
    internal GameSaveStore(string directory, Action<SaveWritePhase>? failureProbe)
    { _directory = Path.GetFullPath(directory); _failureProbe = failureProbe; }

    public GameSaveResult Save(string slot, TraversalSession session, SaveSlotReview008? reviewed = null)
    {
        string? temporary = null, previous = null, target = null;
        try
        {
            if (session.SaveBlockedReason is { } reason) return new(false, reason);
            byte[] bytes = GameSaveIdentityCodec001.Encode(session);
            if (bytes.Length > GameSaveJson.MaximumBytes) return new(false, "Save exceeds the supported size limit.");
            target = ResolveSlot(slot, createDirectory: true);
            // A process crash releases the OS handle; the empty lock file is harmless and retained.
            using var owned = new FileStream(target + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (reviewed is not null && ReviewSlotFile008(target, session) != reviewed)
                return new(false, "The save slot changed after confirmation.");
            temporary = target + ".prepared-" + Guid.NewGuid().ToString("N");
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { file.Write(bytes); file.Flush(flushToDisk: true); }
            _failureProbe?.Invoke(SaveWritePhase.AfterWrite);
            // Read-back validates the exact prepared bytes and all domain invariants before publication.
            var prepared = GameSaveIdentityCodec001.Decode(File.ReadAllBytes(temporary));
            _ = session.CreateGameSaveCandidate(prepared.Domain, prepared.PlayerIdentity,prepared.Campaign,prepared.Services,prepared.Acquisition,prepared.BagStacks008,prepared.CampaignBerries002,advanceBerryTime002:false);
            _failureProbe?.Invoke(SaveWritePhase.BeforePublish);
            if (File.Exists(target))
            {
                previous = target + ".previous-" + Guid.NewGuid().ToString("N");
                File.Replace(temporary, target, previous, ignoreMetadataErrors: false);
            }
            else File.Move(temporary, target); // no overwrite: a concurrent collision fails closed
            return new(true, $"GameSave V{prepared.SchemaVersion} committed.", PreviousFile: previous);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            // Residuos privados y backups se conservan; nunca borrar el save anterior para recuperar un fallo.
            string recovery = RestorePreviousIfTargetMissing(target, previous);
            return new(false, ex.GetType().Name + ": " + ex.Message + recovery, temporary, previous);
        }
    }

    public SaveSlotReview008 ReviewSlot008(string slot, TraversalSession session) =>
        ReviewSlotFile008(ResolveSlot(slot,createDirectory:false),session);

    public SavedAdventureSummary? ReadSummary(string slot)
    {
        try
        {
            var file = ReadSlotFile(ResolveSlot(slot, createDirectory: false));
            if (file is null) return null;
            var world = GameSaveIdentityCodec001.Decode(file.Value.Data).Domain.World;
            return new(world.PlayerName, world.Map, file.Value.LastWriteUtc);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return null;
        }
    }

    private static (byte[] Data, DateTime LastWriteUtc)? ReadSlotFile(string target)
    {
        FileStream stream;
        try { stream = new(target,FileMode.Open,FileAccess.Read,FileShare.Read); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        using (stream)
        {
            if (stream.Length > GameSaveJson.MaximumBytes)
                throw new InvalidDataException("The existing save exceeds the supported size limit.");
            byte[] data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            return (data, File.GetLastWriteTimeUtc(stream.SafeFileHandle));
        }
    }

    private static SaveSlotReview008 ReviewSlotFile008(string target, TraversalSession session)
    {
        var file = ReadSlotFile(target);
        if (file is null) return new(null, false);
        var (data, lastWriteUtc) = file.Value;
        string hash = Convert.ToHexString(SHA256.HashData(data));
        try
        {
            var saved = GameSaveIdentityCodec001.Decode(data);
            bool same = session.GameState.PlayerIdentity is {} player && saved.PlayerIdentity == player &&
                saved.Domain.World.PlayerName == session.PlayerName && saved.Domain.World.PlayerGender == session.PlayerGender;
            return new(hash, !same, saved.Domain.World.Map, saved.Domain.World.PlayerName, lastWriteUtc);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            // Existing unreadable data receives the protective default No, too.
            return new(hash, true);
        }
    }

    internal static string RestorePreviousIfTargetMissing(string? target, string? previous)
    {
        // ReplaceFile can report ERROR_UNABLE_TO_MOVE_REPLACEMENT_2 with the old
        // file at the backup name. Recover only that missing-target case, never overwrite.
        if (target is null || previous is null || File.Exists(target) || !File.Exists(previous)) return "";
        try { File.Move(previous, target); return " Previous save restored to its original path."; }
        catch (Exception ex) when (IsExpectedFailure(ex))
        { return " Previous save retained at " + previous + "; automatic restoration unavailable: " + ex.Message; }
    }

    public GameLoadResult Load(string slot, TraversalSession current)
    {
        try
        {
            if (current.SaveBlockedReason is { } reason) return new(false, "Load unavailable: " + reason);
            string path = ResolveSlot(slot, createDirectory: false);
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length > GameSaveJson.MaximumBytes) return new(false, "Save exceeds the supported size limit.");
            using var bytes = new MemoryStream(); file.CopyTo(bytes);
            var state = GameSaveIdentityCodec001.Decode(bytes.ToArray());
            var candidate = current.CreateGameSaveCandidate(state.Domain, state.PlayerIdentity,state.Campaign,state.Services,state.Acquisition,state.BagStacks008,state.CampaignBerries002);
            return new(true, $"GameSave V{state.SchemaVersion} loaded into a validated candidate.", candidate);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        { return new(false, ex.GetType().Name + ": " + ex.Message); }
    }

    private string ResolveSlot(string slot, bool createDirectory)
    {
        if (slot.Length > 64 || !Regex.IsMatch(slot, @"\A[A-Za-z0-9][A-Za-z0-9_.-]*\.json\z"))
            throw new ArgumentException("A save slot must be a simple .json file name.");
        if (OperatingSystem.IsWindows() && (_directory.StartsWith(@"\\", StringComparison.Ordinal)
            || new DriveInfo(Path.GetPathRoot(_directory)!).DriveFormat != "NTFS"))
            throw new NotSupportedException("Atomic publication requires a local NTFS volume on Windows.");
        for (DirectoryInfo? d = new(_directory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "PokemonEmeraldDefinitive.slnx"))
                || Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")))
                throw new InvalidOperationException("Save storage cannot be inside project sources.");
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new NotSupportedException("Save storage must not traverse junctions or symlinks.");
        }
        if (createDirectory) Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, slot);
        foreach (string entry in new[] { path, path + ".lock" })
            if (File.Exists(entry) && (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                throw new NotSupportedException("Save files cannot be reparse points.");
        return path;
    }

    private static bool IsExpectedFailure(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException
        or System.Text.Json.JsonException or FormatException or OverflowException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException;
}
