using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.World;

public sealed record SourceEventEntry(string Id,DataDrivenEventProgram? Program,string? BlockReason);
public sealed record SourceEventBundle(int SchemaVersion,SourceEventEntry[] Events,SourceDialogueEntry[] Dialogues,string MacroSourceSha256);
public sealed class EventContentCatalog
{
    public static JsonSerializerOptions JsonOptions { get; }=new(){WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase,Converters={new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)}};
    private readonly IReadOnlyDictionary<string,SourceEventEntry> _events;
    private readonly IReadOnlyDictionary<string,SourceDialogueEntry> _dialogues;
    private readonly IReadOnlyDictionary<string, UnifiedSourceProgram> _authored = new Dictionary<string, UnifiedSourceProgram>();
    private readonly IReadOnlyDictionary<string, WorldAuthoredTrainer> _trainers = new Dictionary<string, WorldAuthoredTrainer>();
    public bool HasAuthoredPrograms => _authored.Count != 0;
    public bool MovementEnabled { get; }
    public bool TrainerBattlesEnabled { get; }
    public bool SourceObjectsEnabled {get;}
    public bool SceneServicesEnabled {get;}
    public EventContentCatalog(SourceEventBundle bundle,bool movementEnabled=false,bool trainerBattlesEnabled=false,bool sourceObjectsEnabled=false,bool sceneServicesEnabled=false)
    {
        MovementEnabled=movementEnabled;TrainerBattlesEnabled=trainerBattlesEnabled;SourceObjectsEnabled=sourceObjectsEnabled;SceneServicesEnabled=sceneServicesEnabled;
        if(bundle.SchemaVersion!=1 || bundle.MacroSourceSha256.Length!=64)throw new InvalidDataException("Invalid event bundle provenance.");
        _events=bundle.Events.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        _dialogues=bundle.Dialogues.ToDictionary(e=>e.Id,StringComparer.Ordinal);
    }
    internal EventContentCatalog(EventContentCatalog? campaign, IEnumerable<UnifiedSourceProgram> authored,
        IEnumerable<SourceDialogueEntry> dialogues, IReadOnlyDictionary<string, WorldAuthoredTrainer> trainers)
    {
        _events = campaign?._events ?? new Dictionary<string, SourceEventEntry>();
        MovementEnabled = campaign?.MovementEnabled == true;
        TrainerBattlesEnabled = campaign?.TrainerBattlesEnabled == true;
        SourceObjectsEnabled = campaign?.SourceObjectsEnabled == true;
        SceneServicesEnabled = campaign?.SceneServicesEnabled == true;
        var programs = new Dictionary<string, UnifiedSourceProgram>(campaign?._authored ?? _authored, StringComparer.Ordinal);
        foreach (var program in authored) programs.Add(program.Label, program);
        _authored = programs;
        var allTrainers = new Dictionary<string, WorldAuthoredTrainer>(campaign?._trainers ?? _trainers, StringComparer.Ordinal);
        foreach (var trainer in trainers) allTrainers.Add(trainer.Key, trainer.Value);
        _trainers = allTrainers;
        var all = new Dictionary<string, SourceDialogueEntry>(campaign?._dialogues ?? new Dictionary<string, SourceDialogueEntry>(), StringComparer.Ordinal);
        foreach (var dialogue in dialogues) all.Add(dialogue.Id, dialogue);
        _dialogues = all;
    }
    public bool IsAuthoredDialogue(string id) => HasAuthoredPrograms && id.StartsWith("forge:", StringComparison.Ordinal);
    public bool IsAuthoredProgram(string? id) => id is not null && _authored.ContainsKey(id);
    public bool HasAuthoredTrainers => _trainers.Count != 0;
    public WorldAuthoredTrainer? AuthoredTrainer(string key) => _trainers.GetValueOrDefault(key);
    public static EventContentCatalog Read(string json)=>new(JsonSerializer.Deserialize<SourceEventBundle>(json,JsonOptions)??throw new InvalidDataException("Empty event bundle."));
    public SourceDialogueEntry Dialogue(string id)=>_dialogues.GetValueOrDefault(id)??throw new InvalidDataException("Missing source dialogue: "+id);
    public UnifiedSourceProgram GetExecutable(string id,WorldState? world=null)
    {
        if (_authored.TryGetValue(id, out var authored)) return authored;
        if(!_events.TryGetValue(id,out var entry))throw new NotSupportedException("Unimported source event: "+id);
        if(entry.BlockReason is not null || entry.Program is null)throw new NotSupportedException(entry.BlockReason??"No compiled program.");
        var result=DataDrivenEventProgramCodec.ToCompiled(entry.Program);
        DataDrivenEventProgramCodec.VerifyEntry(result,world);
        if (SceneServicesEnabled && result.Label == SourceTelevisionLowering002.Entry &&
            result.SourcePath == SourceTelevisionLowering002.PathInSource &&
            result.SourceSha256.Equals(SourceTelevisionLowering002.SourceHash,StringComparison.OrdinalIgnoreCase))
            SourceTelevisionLowering002.ValidateContext(world);
        foreach(var op in result.Operations)
        {
            if (SceneServicesEnabled && result.Label == SourceQuestionnaireLowering002.Entry &&
                result.SourcePath == SourceQuestionnaireLowering002.PathInSource &&
                result.SourceSha256.Equals(SourceQuestionnaireLowering002.SourceHash,StringComparison.OrdinalIgnoreCase) &&
                (op.Code == EventOpCode.Special && op.Argument == "ShowEasyChatScreen" ||
                 op.Code == EventOpCode.SpecialVar && op.Argument == "GetMartEmployeeObjectEventId")) continue;
            if (SceneServicesEnabled && result.Label == SourceTelevisionLowering002.Entry &&
                result.SourcePath == SourceTelevisionLowering002.PathInSource &&
                result.SourceSha256.Equals(SourceTelevisionLowering002.SourceHash,StringComparison.OrdinalIgnoreCase) &&
                SourceTelevisionLowering002.AllowsOperation(op)) continue;
            if (SceneServicesEnabled && SourceObjectsEnabled && result.Label == SourceItemBallLowering002.Entry &&
                result.SourcePath == SourceItemBallLowering002.PathInSource &&
                result.SourceSha256.Equals(SourceItemBallLowering002.SourceHash,StringComparison.OrdinalIgnoreCase) &&
                SourceItemBallLowering002.AllowsOperation(op)) continue;
            if(SceneServicesEnabled&&op.Code==EventOpCode.Special&&(op.Argument is "BedroomPC" or "PlayerPC" or "DoPCTurnOnEffect" or "DoPCTurnOffEffect" or "ScriptMenu_CreatePCMultichoice" or "ShowPokemonStorageSystemPC"||op.Argument.StartsWith("Pokemart:",StringComparison.Ordinal)))
            {
                if(op.Argument.StartsWith("Pokemart:",StringComparison.Ordinal))SourceCampaignServiceLowering001.ValidatePublishedPokemart(op);
                continue;
            }
            if (SceneServicesEnabled && op.Code is EventOpCode.WaitMessagePrinted or EventOpCode.WaitMessageButton or
                EventOpCode.WaitSe or EventOpCode.PlayMonCry or EventOpCode.WaitMonCry)
                continue;
            if (SceneServicesEnabled && result.SourcePath == SourceCampaignServiceLowering001.EasyChatProfilePath002 &&
                op.Code == EventOpCode.Special && op.Argument is SourceCampaignServiceLowering001.YesNoInfo002 or "ShowEasyChatScreen" or "ShowEasyChatProfile")
                continue;
            if(SceneServicesEnabled && (op.Code==EventOpCode.Special &&
                (op.Argument.StartsWith("BufferSourceItem002:",StringComparison.Ordinal) ||
                    op.Argument is "DrawSprayMenu002" or "HandleSprayMenuChoice002") ||
                op.Code==EventOpCode.SpecialVar &&
                    (op.Argument.StartsWith("CheckSourceItem002:",StringComparison.Ordinal) ||
                     op.Argument.StartsWith("RemoveSourceItem002:",StringComparison.Ordinal) ||
                     op.Argument is "GetNumberSprayStrength" or "GetSprayId" or "GetLastUsedSprayType")))
                continue;
            if (SourceObjectsEnabled && op.Code == EventOpCode.SetObjectHidden)
            {
                if (op.Argument.Length != 0 && (!op.Argument.StartsWith("MAP_", StringComparison.Ordinal) || op.Value is not (0 or 1)))
                    throw new InvalidDataException("Invalid source object visibility operation.");
                continue;
            }
            if (SceneServicesEnabled &&
                (op.Code == EventOpCode.Special && op.Argument is "StartPokemonCenterHeal" or "WaitPokemonCenterHeal" or "InitUnionRoom" ||
                 op.Code == EventOpCode.SpecialVar && op.Argument is "CountPlayerTrainerStars" or
                     "PlayerNotAtTrainerHillEntrance" or "BufferUnionRoomPlayerName" or "IsPokerusInParty" or "IsStarterInParty" or
                     "TryBufferWaldaPhrase" or "TryGetWallpaperWithWaldaPhrase" ||
                 op.Code == EventOpCode.Special && op.Argument is "DoWaldaNamingScreen" or "SetUnlockedPokedexFlags" or "AddSourcePokeBalls006" or "AddSourceGift008" or "FieldShowRegionMap"))
                continue;
            // No comenzar una escena cuyo siguiente servicio no puede completarse en este host.
            if(SceneServicesEnabled&&op.Code==EventOpCode.SourceNoOp&&op.Argument=="NormalContextRematchScanInactive002")continue;
            if(SceneServicesEnabled && SourceBerryLowering002.AllowsOperation(op) &&
                (op.Code==EventOpCode.SourceNoOp || result.SourcePath==SourceBerryLowering002.PathInSource)) continue;
            if(SceneServicesEnabled && result.SourcePath==SourceSurfLowering002.PathInSource &&
                SourceSurfLowering002.AllowsOperation(op))continue;
            if(SceneServicesEnabled && op.Code==EventOpCode.Special &&
                op.Argument is "SavePlayerParty" or "LoadWallyZigzagoon" or "StartWallyTutorialBattle" or "LoadPlayerParty" or "InitBirchState")
                continue;
            bool sceneSpecial=SceneServicesEnabled&&(op.Code==EventOpCode.SourceNoOp&&op.Argument is "TextColorUnused" or "FollowingPokemonDisabled"||op.Code==EventOpCode.Special&&op.Argument is "HardwareFade:FADE_TO_BLACK" or "HardwareFade:FADE_FROM_BLACK"||op.Code==EventOpCode.Special&&op.Argument is "StartWallClock" or "Special_ViewWallClock" or "InitSecretBaseDecorationSprites" or "TurnOffTVScreen" or "GetRivalSonDaughterString" or "GetPlayerBigGuyGirlString" or "ChooseStarter" or "HealPlayerParty" or "BufferLeadSpeciesName" or "ChangePokemonNickname"||op.Code is EventOpCode.PlayBgm or EventOpCode.SaveBgm or EventOpCode.FadeDefaultBgm);
            if(!(TrainerBattlesEnabled&&op.Code==EventOpCode.StartTrainerBattle)&&!sceneSpecial&&!(SceneServicesEnabled&&op.Code==EventOpCode.Special && op.Argument=="CheckPlayerGender") && !(SceneServicesEnabled&&op.Code is EventOpCode.OpenDoor or EventOpCode.CloseDoor or EventOpCode.WaitDoorAnimation or EventOpCode.WarpSilent or EventOpCode.WarpToPosition or EventOpCode.WaitState or EventOpCode.PlaySe or EventOpCode.HidePlayer or EventOpCode.ShowPlayer or EventOpCode.FadeScreen or EventOpCode.SetMetatile or EventOpCode.SetDynamicWarp or EventOpCode.SetRespawn or EventOpCode.InitializeBerryTree or EventOpCode.SetGraphicsVariable or EventOpCode.Choice or EventOpCode.PlayFanfare or EventOpCode.WaitFanfare) && !(SourceObjectsEnabled && op.Code is EventOpCode.SetObjectPosition or EventOpCode.SetObjectPermanentPosition or EventOpCode.SetObjectMovementType or EventOpCode.AddObject or EventOpCode.RemoveObject) && !SupportedOperation(op.Code) && !(MovementEnabled && op.Code is EventOpCode.ApplyMovement or EventOpCode.Delay or EventOpCode.WaitMovement or EventOpCode.WaitMovementAll))throw new NotSupportedException("Unavailable host capability: "+op.Code);
            if(MovementEnabled && op.Code==EventOpCode.ApplyMovement && string.IsNullOrEmpty(op.Argument2))throw new NotSupportedException("Legacy movement requires timed source compilation.");
            if(op.Code==EventOpCode.ApplyMovement && !string.IsNullOrEmpty(op.Argument2))_=TimedMovementProgramCodec.Read(op.Argument2);
            if(op.Code==EventOpCode.StartTrainerBattle)
            {
                if (op.Value != TrainerBattleEntry.NoIntro) _ = Dialogue(op.Target);
                _ = Dialogue(op.Argument2);
            }
            if(op.Code==EventOpCode.Message)
            {
                var text=Dialogue(op.Argument);
                if(SceneServicesEnabled)SourceTextVariables.Validate(text.RawText);
                if(text.SourceSha256.Length!=64 || !SceneServicesEnabled&&text.RawText.Contains('{') || System.Text.RegularExpressions.Regex.IsMatch(text.RawText,@"\\(?![npl])"))throw new NotSupportedException("Unsupported text controls/placeholders: "+text.Id);
            }
        }
        return result;
    }
    public static bool SupportedOperation(EventOpCode code)=>code is EventOpCode.LockAll or EventOpCode.ReleaseAll or EventOpCode.Message or EventOpCode.CloseMessage
        or EventOpCode.Face or EventOpCode.FacePlayer or EventOpCode.SetVar or EventOpCode.CopyVar or EventOpCode.AddVar or EventOpCode.SubVar
        or EventOpCode.SetFlag or EventOpCode.ClearFlag or EventOpCode.BranchIf or EventOpCode.BranchIfNot or EventOpCode.BranchIfFlagSet or EventOpCode.BranchIfFlagUnset
        or EventOpCode.Compare or EventOpCode.BranchIfComparison or EventOpCode.Call or EventOpCode.CallIfComparison or EventOpCode.CallIfFlagSet or EventOpCode.CallIfFlagUnset
        or EventOpCode.Jump or EventOpCode.Return or EventOpCode.End;
}
