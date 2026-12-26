using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record SourceEventEntry(string Id, DataDrivenEventProgram? Program, string? BlockReason);
public sealed record SourceEventBundle(int SchemaVersion, SourceEventEntry[] Events, SourceDialogueEntry[] Dialogues,
    string MacroSourceSha256);

public sealed class EventContentCatalog
{
    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly IReadOnlyDictionary<string, SourceEventEntry> _events;
    private readonly IReadOnlyDictionary<string, SourceDialogueEntry> _dialogues;
    private readonly IReadOnlyDictionary<string, UnifiedSourceProgram> _authored = new Dictionary<string, UnifiedSourceProgram>();
    private readonly IReadOnlyDictionary<string, WorldAuthoredTrainer> _trainers = new Dictionary<string, WorldAuthoredTrainer>();
    private readonly ConcurrentDictionary<string, UnifiedSourceProgram> _prepared = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, TimedMovementProgram> _movements = new(StringComparer.Ordinal);

    public bool HasAuthoredPrograms => _authored.Count != 0;
    public bool HasAuthoredTrainers => _trainers.Count != 0;
    public bool MovementEnabled { get; }
    public bool TrainerBattlesEnabled { get; }
    public bool SourceObjectsEnabled { get; }
    public bool SceneServicesEnabled { get; }

    public EventContentCatalog(SourceEventBundle bundle, bool movementEnabled = false, bool trainerBattlesEnabled = false,
        bool sourceObjectsEnabled = false, bool sceneServicesEnabled = false)
    {
        if (bundle.SchemaVersion != 1 || bundle.MacroSourceSha256.Length != 64)
            throw new InvalidDataException("Invalid event bundle provenance.");

        MovementEnabled = movementEnabled;
        TrainerBattlesEnabled = trainerBattlesEnabled;
        SourceObjectsEnabled = sourceObjectsEnabled;
        SceneServicesEnabled = sceneServicesEnabled;
        _events = bundle.Events.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        _dialogues = bundle.Dialogues.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
    }

    private EventContentCatalog(EventContentCatalog? campaign)
    {
        _events = campaign?._events ?? new Dictionary<string, SourceEventEntry>();
        MovementEnabled = campaign?.MovementEnabled == true;
        TrainerBattlesEnabled = campaign?.TrainerBattlesEnabled == true;
        SourceObjectsEnabled = campaign?.SourceObjectsEnabled == true;
        SceneServicesEnabled = campaign?.SceneServicesEnabled == true;
        _authored = campaign?._authored ?? _authored;
        _trainers = campaign?._trainers ?? _trainers;
        _dialogues = campaign?._dialogues ?? new Dictionary<string, SourceDialogueEntry>();
    }

    internal EventContentCatalog(EventContentCatalog? campaign, IEnumerable<UnifiedSourceProgram> authored,
        IEnumerable<SourceDialogueEntry> dialogues, IReadOnlyDictionary<string, WorldAuthoredTrainer> trainers)
        : this(campaign)
    {
        var programs = new Dictionary<string, UnifiedSourceProgram>(_authored, StringComparer.Ordinal);
        foreach (var program in authored)
            programs.Add(program.Label, program);
        _authored = programs;

        var allTrainers = new Dictionary<string, WorldAuthoredTrainer>(_trainers, StringComparer.Ordinal);
        foreach (var trainer in trainers)
            allTrainers.Add(trainer.Key, trainer.Value);
        _trainers = allTrainers;

        var all = new Dictionary<string, SourceDialogueEntry>(_dialogues, StringComparer.Ordinal);
        foreach (var dialogue in dialogues)
            all.Add(dialogue.Id, dialogue);
        _dialogues = all;
    }

    private EventContentCatalog(EventContentCatalog campaign, IReadOnlyDictionary<string, SourceDialogueEntry> dialogues)
        : this(campaign)
    {
        _dialogues = dialogues;
    }

    public bool IsAuthoredDialogue(string id) => HasAuthoredPrograms && id.StartsWith("forge:", StringComparison.Ordinal);
    public bool HasFieldProgram(string id) => _authored.ContainsKey(id) ||
        _events.TryGetValue(id, out var entry) && entry is { Program: not null, BlockReason: null };

    public bool IsAuthoredProgram(string? id) => id is not null && _authored.ContainsKey(id);
    public WorldAuthoredTrainer? AuthoredTrainer(string key) => _trainers.GetValueOrDefault(key);
    public IEnumerable<WorldAuthoredTrainer> MatchCallTrainers =>
        _trainers.Values.Where(trainer => trainer.Definition.MatchCall is not null);

    public static EventContentCatalog Read(string json) =>
        new(JsonSerializer.Deserialize<SourceEventBundle>(json, JsonOptions) ?? throw new InvalidDataException("Empty event bundle."));

    public SourceDialogueEntry Dialogue(string id) =>
        _dialogues.GetValueOrDefault(id) ?? throw new InvalidDataException("Missing source dialogue: " + id);

    /// <summary>Aplica una revisión por ID sin mutar el catálogo del que partió la edición.</summary>
    public EventContentCatalog WithDialogueText(IReadOnlyDictionary<string, string> replacements,
        string? packageFingerprint = null)
    {
        Dictionary<string, SourceDialogueEntry>? revised = null;
        foreach (var (id, text) in replacements)
        {
            var original = _dialogues.TryGetValue(id, out var known) ? known :
                packageFingerprint is null ? Dialogue(id) :
                new SourceDialogueEntry(1, id, $"forge://dialogues/{id}", 0, packageFingerprint, "", "", []);
            var updated = SourceDialogueImporter.WithText(original, text);
            if (ReferenceEquals(original, updated))
                continue;
            ValidateText(updated);
            revised ??= new(_dialogues, StringComparer.Ordinal);
            revised[id] = updated;
        }
        return revised is null ? this : new(this, revised);
    }

    /// <summary>Comprueba estructura y servicios al importar o montar. La ejecución usa GetExecutable.</summary>
    public UnifiedSourceProgram PrepareScript(string id)
    {
        if (_authored.TryGetValue(id, out var authored))
            return authored;

        return _prepared.GetOrAdd(id, static (key, catalog) => catalog.Prepare(key), this);
    }

    public UnifiedSourceProgram GetExecutable(string id, WorldState? world = null)
    {
        var program = PrepareScript(id);
        // Las variables y el estado de la TV pertenecen a cada partida y pueden cambiar entre dos charlas.
        DataDrivenEventProgramCodec.VerifyEntry(program, world);
        if (SceneServicesEnabled && IsTelevision(program))
            SourceTelevisionLowering.ValidateContext(world);
        return program;
    }

    private UnifiedSourceProgram Prepare(string id)
    {
        if (!_events.TryGetValue(id, out var entry))
            throw new NotSupportedException("Unimported source event: " + id);
        if (entry.BlockReason is not null || entry.Program is null)
            throw new NotSupportedException(entry.BlockReason ?? "No compiled program.");

        var program = DataDrivenEventProgramCodec.ToCompiled(entry.Program);
        foreach (var operation in program.Operations)
            ValidateOperation(program, operation);
        return program;
    }

    // El recorrido describe pasos. Los tokens, el paso actual y el reloj pertenecen al planificador.
    internal TimedMovementProgram Movement(string encoded) =>
        _movements.GetOrAdd(encoded, static text => TimedMovementProgramCodec.Read(text));

    private void ValidateOperation(UnifiedSourceProgram program, EventOperation op)
    {
        if (SourceObjectsEnabled && op.Code == EventOpCode.SetObjectHidden)
        {
            if (op.Argument.Length != 0 && (!op.Argument.StartsWith("MAP_", StringComparison.Ordinal) || op.Value is not (0 or 1)))
                throw new InvalidDataException("Invalid source object visibility operation.");
            return;
        }

        bool enabled = SupportedOperation(op.Code) ||
            TrainerBattlesEnabled && op.Code == EventOpCode.StartTrainerBattle ||
            SourceObjectsEnabled && op.Code is EventOpCode.SetObjectPosition or EventOpCode.SetObjectPermanentPosition or
                EventOpCode.SetObjectMovementType or EventOpCode.AddObject or EventOpCode.RemoveObject ||
            MovementEnabled && op.Code is EventOpCode.ApplyMovement or EventOpCode.Delay or
                EventOpCode.WaitMovement or EventOpCode.WaitMovementAll or EventOpCode.CameraMove or
                EventOpCode.CameraFocus or EventOpCode.CameraRestore ||
            SceneServicesEnabled && SupportsSceneOperation(program, op);
        if (!enabled)
            throw new NotSupportedException("Unavailable host capability: " + op.Code);

        switch (op.Code)
        {
            case EventOpCode.ApplyMovement:
                if (string.IsNullOrEmpty(op.Argument2))
                    throw new NotSupportedException("Legacy movement requires timed source compilation.");
                _ = Movement(op.Argument2);
                break;
            case EventOpCode.StartTrainerBattle:
                if (op.Value != TrainerBattleEntry.NoIntro)
                    _ = Dialogue(op.Target);
                _ = Dialogue(op.Argument2);
                break;
            case EventOpCode.Message:
                ValidateText(Dialogue(op.Argument));
                break;
        }
    }

    private void ValidateText(SourceDialogueEntry text)
    {
        if (SceneServicesEnabled)
            SourceTextVariables.Validate(text.RawText);
        if (text.SourceSha256.Length != 64 || !SceneServicesEnabled && text.RawText.Contains('{') ||
            Regex.IsMatch(text.RawText, @"\\(?![npl])"))
            throw new NotSupportedException("Unsupported text controls/placeholders: " + text.Id);
    }

    private static bool IsTelevision(UnifiedSourceProgram program) =>
        program.Label == SourceTelevisionLowering.Entry &&
        program.SourcePath == SourceTelevisionLowering.PathInSource &&
        program.SourceSha256.Equals(SourceTelevisionLowering.SourceHash, StringComparison.OrdinalIgnoreCase);

    private bool SupportsSceneOperation(UnifiedSourceProgram program, EventOperation op)
    {
        // Algunas operaciones solo se revisaron para una versión y un servicio concretos.
        if (program.Label == SourceQuestionnaireLowering.Entry &&
            program.SourcePath == SourceQuestionnaireLowering.PathInSource &&
            program.SourceSha256.Equals(SourceQuestionnaireLowering.SourceHash, StringComparison.OrdinalIgnoreCase) &&
            (op.Code == EventOpCode.Special && op.Argument == "ShowEasyChatScreen" ||
             op.Code == EventOpCode.SpecialVar && op.Argument == "GetMartEmployeeObjectEventId"))
            return true;
        if (IsTelevision(program) && SourceTelevisionLowering.AllowsOperation(op))
            return true;
        if (SourceObjectsEnabled && program.Label == SourceItemBallLowering.Entry &&
            program.SourcePath == SourceItemBallLowering.PathInSource &&
            program.SourceSha256.Equals(SourceItemBallLowering.SourceHash, StringComparison.OrdinalIgnoreCase) &&
            SourceItemBallLowering.AllowsOperation(op))
            return true;
        if (program.SourcePath == SourceCampaignServiceLowering.EasyChatProfilePath &&
            op.Code == EventOpCode.Special && op.Argument is SourceCampaignServiceLowering.YesNoInfo or
                "ShowEasyChatScreen" or "ShowEasyChatProfile")
            return true;
        if (SourceBerryLowering.AllowsOperation(op) &&
            (op.Code == EventOpCode.SourceNoOp || program.SourcePath == SourceBerryLowering.PathInSource))
            return true;
        if (program.SourcePath == SourceSurfLowering.PathInSource && SourceSurfLowering.AllowsOperation(op))
            return true;
        if (op.Code == EventOpCode.Special && op.Argument.StartsWith("Pokemart:", StringComparison.Ordinal))
        {
            SourceCampaignServiceLowering.ValidatePublishedPokemart(op);
            return true;
        }

        return op.Code switch
        {
            EventOpCode.AuthoredGiveItem => op.Argument2 == "source" && op.Argument == "" &&
                op.Value is > 0 and <= ushort.MaxValue && op.Value2 is > 0 and <= ushort.MaxValue &&
                Emerald.Core.ItemCatalog.IsDefined((Emerald.Core.ItemId)op.Value) &&
                int.TryParse(op.Target, out int target) && target >= 0 && target < program.Operations.Count,
            EventOpCode.Special => op.Argument.StartsWith("BufferSourceItem002:", StringComparison.Ordinal) ||
                op.Argument is "BedroomPC" or "PlayerPC" or "DoPCTurnOnEffect" or "DoPCTurnOffEffect" or
                    "ScriptMenu_CreatePCMultichoice" or "ShowPokemonStorageSystemPC" or "DrawSprayMenu002" or
                    "HandleSprayMenuChoice002" or "StartPokemonCenterHeal" or "WaitPokemonCenterHeal" or
                    "InitUnionRoom" or "DoWaldaNamingScreen" or "SetUnlockedPokedexFlags" or "AddSourcePokeBalls006" or
                    "AddSourceGift008" or "FieldShowRegionMap" or "SavePlayerParty" or "LoadWallyZigzagoon" or
                    "ScriptMenu_CreateStartMenuForPokenavTutorial" or "OpenPokenavForTutorial" or "CapturePlayerCoordinates" or
                    "StartWallyTutorialBattle" or "LoadPlayerParty" or "InitBirchState" or "HardwareFade:FADE_TO_BLACK" or
                    "HardwareFade:FADE_FROM_BLACK" or "StartWallClock" or "Special_ViewWallClock" or
                    "InitSecretBaseDecorationSprites" or "TurnOffTVScreen" or "GetRivalSonDaughterString" or
                    "GetPlayerBigGuyGirlString" or "ChooseStarter" or "HealPlayerParty" or "BufferLeadSpeciesName" or
                    "ChangePokemonNickname" or "CheckPlayerGender" or "DoTimeBasedEvents" or
                    "BufferTrendyPhraseString" or "BufferDeepLinkPhrase" or "IsTrendyPhraseBoring" or
                    "GetDewfordHallPaintingNameIndex",
            EventOpCode.SpecialVar => op.Argument.StartsWith("CheckSourceItem002:", StringComparison.Ordinal) ||
                op.Argument.StartsWith("RemoveSourceItem002:", StringComparison.Ordinal) ||
                op.Argument is "GetNumberSprayStrength" or "GetSprayId" or "GetLastUsedSprayType" or
                    "CountPlayerTrainerStars" or "PlayerNotAtTrainerHillEntrance" or "BufferUnionRoomPlayerName" or
                    "IsPokerusInParty" or "IsStarterInParty" or "TryBufferWaldaPhrase" or "TryGetWallpaperWithWaldaPhrase",
            EventOpCode.SourceNoOp => op.Argument is "TextColorUnused" or "FollowingPokemonDisabled" or
                "NormalContextRematchScanInactive002",
            EventOpCode.WaitMessagePrinted or EventOpCode.WaitMessageButton or EventOpCode.WaitSe or
                EventOpCode.PlayMonCry or EventOpCode.WaitMonCry or EventOpCode.PlayBgm or EventOpCode.SaveBgm or
                EventOpCode.FadeDefaultBgm or EventOpCode.OpenDoor or EventOpCode.CloseDoor or EventOpCode.WaitDoorAnimation or
                EventOpCode.WarpSilent or EventOpCode.WarpToPosition or EventOpCode.WaitState or EventOpCode.PlaySe or
                EventOpCode.HidePlayer or EventOpCode.ShowPlayer or EventOpCode.FadeScreen or EventOpCode.SetMetatile or
                EventOpCode.SetDynamicWarp or EventOpCode.SetRespawn or EventOpCode.InitializeBerryTree or
                EventOpCode.SetGraphicsVariable or EventOpCode.Choice or EventOpCode.PlayFanfare or EventOpCode.WaitFanfare => true,
            _ => false
        };
    }

    public static bool SupportedOperation(EventOpCode code) => code is
        EventOpCode.LockAll or EventOpCode.ReleaseAll or EventOpCode.Message or EventOpCode.CloseMessage or
        EventOpCode.Emote or EventOpCode.Face or EventOpCode.FacePlayer or EventOpCode.SetVar or EventOpCode.CopyVar or EventOpCode.AddVar or
        EventOpCode.SubVar or EventOpCode.SetFlag or EventOpCode.ClearFlag or EventOpCode.BranchIf or EventOpCode.BranchIfNot or
        EventOpCode.BranchIfFlagSet or EventOpCode.BranchIfFlagUnset or EventOpCode.Compare or EventOpCode.BranchIfComparison or
        EventOpCode.Call or EventOpCode.CallIfComparison or EventOpCode.CallIfFlagSet or EventOpCode.CallIfFlagUnset or
        EventOpCode.Jump or EventOpCode.Return or EventOpCode.End;
}
