using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.Content;

public enum NativeTerrain
{
    Walk, Blocked, Grass, Water, Portal,
    LedgeRight, LedgeLeft, LedgeUp, LedgeDown,
    OceanWater, DeepWater, BridgeDeck, Counter, EncounterGround,
    BumpySlope, VerticalBikeRail, HorizontalBikeRail, IsolatedVerticalBikeRail, IsolatedHorizontalBikeRail
}
public enum NativeFacing { Down, Up, Left, Right }
public readonly record struct NativePoint(int X, int Y);

public sealed record NativeTile(string Id, int X, int Y)
{
    public NativeTileAnimation? Animation { get; init; }
}
public sealed record NativeTileAnimation(int Frames, int TicksPerFrame);
public sealed record NativeTileset(string Id, string Image, string Provenance, NativeTile[] Tiles);
public sealed record NativeLayer(string Id, bool Foreground, string?[] Tiles);
public sealed record NativeActor(string Id, NativePoint At, NativeFacing Facing, string? Tile, string Event)
{
    public string? CampaignGraphics { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeActorVisibility? VisibleWhen { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeTrainerSight? TrainerSight { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeActorMovement? Movement { get; init; }
}
// Un actor heredado sigue perteneciendo al mapa de campaña. Se verifica su guion al montar.
public sealed record InheritedCampaignActor(string Id, string Script, string Reason);
public sealed record NativeActorVisibility(string Flag, bool Value = true)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ResetOnExit { get; init; }
}
public sealed record NativeConnection(NativeFacing Direction, string Map, int Offset = 0, bool OneWay = false);
public sealed record NativeWarp(string Id, NativePoint At, string Map, string Destination, bool OneWay = false);
public sealed record NativeFloorDrop(NativePoint At, string Map, NativePoint Arrival, bool AllowRunningCrossing = false)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeFloorCrossing? Crossing { get; init; }

    // Los paquetes anteriores aún se pueden abrir sin modificar su huella.
    [JsonIgnore]
    public NativeFloorCrossing? EffectiveCrossing => Crossing ??
        (AllowRunningCrossing ? new(NativeCrossingMode.Running) : null);

    [JsonIgnore]
    public bool HasValidCrossing => !(AllowRunningCrossing && Crossing is not null) &&
        (Crossing?.IsValid ?? true);
}
public sealed record NativeEvent(string Id, NativeAction[] Actions)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StoryBindings? Story { get; init; }
    // Una escena que ya tiene servicios de campaña conserva su programa y su contador.
    // Una conversación simple puede sustituir solo el texto, manteniendo su ID.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CampaignScript { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CampaignDialogue { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativePokemonCenter? PokemonCenter { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeConditionalDialogue? ConditionalDialogue { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeCampaignScene? Scene { get; init; }
}
public sealed record NativeCampaignScene(Dictionary<string, string> Lines, Dictionary<string, MovementSegment[]> Walks);
public sealed record NativePokemonCenter(string Prompt);
public sealed record NativeConditionalDialogue(string Flag, string Before, string After)
{
    public static bool Supports(string flag) => flag is "FLAG_ADVENTURE_STARTED" or "FLAG_SYS_POKEDEX_GET";
}
public sealed record NativeInteractPoint(string Id, NativePoint At, string Event, string? HideWhenFlag = null)
{
    public bool DetectableHiddenItem { get; init; }
}
public sealed record NativeStepTrigger(string Id, NativePoint At, string Event, string Variable, ushort Value);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "action")]
[JsonDerivedType(typeof(SetActorPositionAction), "setActorPosition")]
[JsonDerivedType(typeof(CameraMoveAction), "cameraMove")]
[JsonDerivedType(typeof(CameraFocusAction), "cameraFocus")]
[JsonDerivedType(typeof(CameraRestoreAction), "cameraRestore")]
[JsonDerivedType(typeof(DoorAction), "door")]
[JsonDerivedType(typeof(FadeScreenAction), "fadeScreen")]
[JsonDerivedType(typeof(CampaignWarpAction), "campaignWarp")]
[JsonDerivedType(typeof(WarpAction), "warp")]
[JsonDerivedType(typeof(ChoiceAction), "choice")]
[JsonDerivedType(typeof(IfAction), "if")]
[JsonDerivedType(typeof(PayMoneyAction), "payMoney")]
[JsonDerivedType(typeof(RemoveItemAction), "removeItem")]
[JsonDerivedType(typeof(ExchangeItemAction), "exchangeItem")]
[JsonDerivedType(typeof(GivePokemonAction), "givePokemon")]
[JsonDerivedType(typeof(TradePokemonAction), "tradePokemon")]
[JsonDerivedType(typeof(NicknamePokemonAction), "nicknamePokemon")]
[JsonDerivedType(typeof(CampaignMessageAction), "campaignMessage")]
[JsonDerivedType(typeof(SayAction), "say")]
[JsonDerivedType(typeof(EmoteAction), "emote")]
[JsonDerivedType(typeof(FacePlayerAction), "facePlayer")]
[JsonDerivedType(typeof(RestoreFacingAction), "restoreFacing")]
[JsonDerivedType(typeof(CloseDialogueAction), "closeDialogue")]
[JsonDerivedType(typeof(ChoosePokemonAction), "choosePokemon")]
[JsonDerivedType(typeof(ChooseStarterAction), "chooseStarter")]
[JsonDerivedType(typeof(CampaignBattleAction), "campaignBattle")]
[JsonDerivedType(typeof(JumpLedgeAction), "jumpLedge")]
[JsonDerivedType(typeof(SceneMusicAction), "sceneMusic")]
[JsonDerivedType(typeof(EndEventAction), "end")]
[JsonDerivedType(typeof(SetFlagAction), "setFlag")]
[JsonDerivedType(typeof(SetVariableAction), "setVariable")]
[JsonDerivedType(typeof(IfFlagAction), "ifFlag")]
[JsonDerivedType(typeof(IfVariableAction), "ifVariable")]
[JsonDerivedType(typeof(FaceActorAction), "face")]
[JsonDerivedType(typeof(MoveActorAction), "move")]
[JsonDerivedType(typeof(ParallelMovementAction), "parallelMovement")]
[JsonDerivedType(typeof(WaitAction), "wait")]
[JsonDerivedType(typeof(SetActorVisibleAction), "setActorVisible")]
[JsonDerivedType(typeof(WildBattleAction), "wildBattle")]
[JsonDerivedType(typeof(TrainerBattleAction), "trainerBattle")]
[JsonDerivedType(typeof(IfTrainerDefeatedAction), "ifTrainerDefeated")]
[JsonDerivedType(typeof(AwardBadgeAction), "awardBadge")]
[JsonDerivedType(typeof(GiveItemAction), "giveItem")]
[JsonDerivedType(typeof(UnlockPokedexAction), "unlockPokedex")]
[JsonDerivedType(typeof(FanfareAction), "fanfare")]
[JsonDerivedType(typeof(WaitFanfareAction), "waitFanfare")]
[JsonDerivedType(typeof(HealPartyAction), "healParty")]
[JsonDerivedType(typeof(DayCareAction), "dayCare")]
[JsonDerivedType(typeof(EditTrendAction), "editTrend")]
public abstract record NativeAction;
public sealed record StoryStep(NativePoint At, string Variable, ushort Value)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativePoint[]? AdditionalTiles { get; init; }

    public IEnumerable<NativePoint> Tiles() => (AdditionalTiles ?? []).Prepend(At);
}
public enum ActivationPhase { Warp, Frame }
public sealed record StoryActivation([property: JsonRequired] ActivationPhase Phase, string Variable,
    [property: JsonRequired] ushort Value);

public sealed record StoryBindings(string[] Flags)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Variables { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StoryStep? Step { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StoryActivation? Activation { get; init; }
}
public enum EmoteExpression { Exclamation }
public sealed record EmoteAction(string Actor, EmoteExpression Expression = EmoteExpression.Exclamation,
    bool WaitForCompletion = true) : NativeAction;
public sealed record FacePlayerAction(string Actor) : NativeAction;
public sealed record RestoreFacingAction(string Actor) : NativeAction;
public sealed record CloseDialogueAction : NativeAction;
public sealed record CampaignBattleAction(string Trainer, string Defeat) : NativeAction;
public sealed record JumpLedgeAction(string Actor, [property: JsonRequired] NativeFacing Direction) : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ushort? TurnPlayerAfterTicks { get; init; }
}
public sealed record SceneMusicAction(string? Track = null) : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Persist { get; init; }
}
public sealed record EndEventAction : NativeAction;
public sealed record CampaignMessageAction(string TextId) : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SpeciesReceipt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RecoverSoleMember { get; init; }
}
public sealed record SayAction(string Text) : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TextId { get; init; }
}
public sealed record SetFlagAction(string Flag, bool Value = true) : NativeAction;
public sealed record SetVariableAction(string Variable, ushort Value) : NativeAction;
public sealed record IfFlagAction(string Flag, bool Value, NativeAction[] Then, NativeAction[]? Otherwise = null) : NativeAction;
public sealed record IfVariableAction(string Variable, ushort Value, NativeAction[] Then, NativeAction[]? Otherwise = null) : NativeAction;
public sealed record FaceActorAction(string Actor, NativeFacing Direction) : NativeAction;
public sealed record WaitAction([property: JsonRequired] int Ticks) : NativeAction
{
    public const int MaxTicks = 3600;
}
public sealed record ParallelMovementAction([property: JsonRequired] MoveActorAction[] Movements) : NativeAction
{
    public const int MaxActors = 8;
}
public enum NativeWalkSpeed { Normal, Fast, Slow, Faster }
public sealed record MovementSegment(
    [property: JsonRequired] NativeFacing Direction,
    [property: JsonRequired] int Tiles);

public sealed record MoveActorAction : NativeAction
{
    public const int MaxSteps = 64;
    private readonly NativeFacing[]? _steps;
    private readonly MovementSegment[]? _path;

    [JsonConstructor]
    public MoveActorAction(string actor) => Actor = actor;
    public MoveActorAction(string Actor, NativeFacing[] Steps) : this(Actor) => this.Steps = Steps;
    public static MoveActorAction FromPath(string actor, MovementSegment[] path) => new(actor) { Path = path };
    public string Actor { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public NativeWalkSpeed Speed { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int StartDelayTicks { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeFacing? FinishFacing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeWalkSpeed? FinishSpeed { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FinishCount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectedMap { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnterDoor { get; init; }

    [JsonIgnore]
    public int TicksPerTile => Speed switch
    {
        NativeWalkSpeed.Faster => 4,
        NativeWalkSpeed.Fast => 8,
        NativeWalkSpeed.Slow => 31,
        _ => 16
    };

    [JsonIgnore]
    public int DurationTicks => StartDelayTicks + Segments.Sum(segment => segment.Tiles) * TicksPerTile +
        (FinishFacing is null ? 0 : (FinishCount ?? 1) * (FinishSpeed == NativeWalkSpeed.Fast ? 8 : 4));

    // Conserva el formato de los documentos anteriores al editar otras acciones.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeFacing[]? Steps
    {
        get => _steps;
        init => _steps = value ?? throw new JsonException("Provide an array of steps.");
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MovementSegment[]? Path
    {
        get => _path;
        init => _path = value ?? throw new JsonException("Provide an array of movement segments.");
    }

    [JsonIgnore]
    public MovementSegment[] Segments
    {
        get
        {
            if (Path is not null) return Path;
            if (Steps is null) return [];
            var result = new List<MovementSegment>();
            for (int start = 0; start < Steps.Length;)
            {
                int end = start + 1;
                while (end < Steps.Length && Steps[end] == Steps[start])
                    end++;
                result.Add(new(Steps[start], end - start));
                start = end;
            }
            return result.ToArray();
        }
    }

    public string? ValidatePath()
    {
        if (EnterDoor && (ConnectedMap is not null || Segments.Length == 0))
            return "Door entry requires a local walk with a final step.";
        if (ConnectedMap is not null && (Actor == "PLAYER" || string.IsNullOrWhiteSpace(ConnectedMap)))
            return "Choose an NPC and a neighboring map for a connected walk.";
        if (!Enum.IsDefined(Speed) || FinishFacing is { } facing && !Enum.IsDefined(facing))
            return "Choose a supported speed and final facing.";
        if (FinishCount is not null && (FinishFacing is null || FinishCount is < 1 or > MaxSteps))
            return $"Choose a final facing and 1 to {MaxSteps} repetitions.";
        if (FinishSpeed is not null && (FinishFacing is null || FinishSpeed is not (NativeWalkSpeed.Fast or NativeWalkSpeed.Faster)))
            return "finishSpeed requires finishFacing and must be fast or faster.";
        if (StartDelayTicks is < 0 or > WaitAction.MaxTicks)
            return $"Use an initial delay from 0 to {WaitAction.MaxTicks} ticks.";
        if ((Steps is null) == (Path is null))
            return "Use exactly one of path or steps.";
        if (Steps is not null)
            return Steps.Length is >= 1 and <= MaxSteps && Steps.All(Enum.IsDefined)
                ? null : $"Provide 1 to {MaxSteps} cardinal steps.";
        if (Path is { Length: 0 } && FinishFacing is not null && ConnectedMap is null)
            return null;
        if (Path is not { Length: >= 1 and <= MaxSteps })
            return $"Provide 1 to {MaxSteps} movement segments.";

        int remaining = MaxSteps;
        for (int index = 0; index < Path.Length; index++)
        {
            var segment = Path[index];
            if (segment is null || !Enum.IsDefined(segment.Direction))
                return $"path/{index}: Choose a cardinal direction.";
            if (segment.Tiles < 1 || segment.Tiles > remaining)
                return $"path/{index}/tiles: Use positive distances totaling at most {MaxSteps} tiles.";
            remaining -= segment.Tiles;
        }
        return null;
    }
}
public sealed record SetActorVisibleAction(string Actor, bool Visible) : NativeAction;
public sealed record TrainerBattleAction(string Trainer, string Defeat, string? Intro = null) : NativeAction;
public sealed record IfTrainerDefeatedAction(string Trainer, NativeAction[] Then, NativeAction[]? Otherwise = null) : NativeAction;
public sealed record AwardBadgeAction(string Trainer, int Badge) : NativeAction;
public sealed record GiveItemAction(ushort Item, ushort Quantity, NativeAction[]? IfFull = null) : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Receipt { get; init; }
}
public sealed record EditTrendAction(string ResultVariable) : NativeAction;
public sealed record DayCareAction : NativeAction;
public sealed record HealPartyAction : NativeAction
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nurse { get; init; }
}

public sealed record NativeLighting(int Radius, bool AllowFlash = true, int PixelsPerVictory = 0, int? ClearOnBadge = null)
{
    [JsonIgnore]
    public bool IsValid => Radius is >= 8 and <= 112 && PixelsPerVictory is >= 0 and <= 64 &&
        ClearOnBadge is null or >= 1 and <= 8;
}

public sealed record NativeMap(string Id, string Name, int Width, int Height, string Tileset, NativePoint Spawn,
    NativeTerrain[] Terrain, NativeLayer[] Layers)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeLighting? Lighting { get; init; }
    public string? CampaignMusic { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeShop? Shop { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CampaignBase { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeMapEntry? OnTransition { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InheritedCampaignActor[]? InheritedActors { get; init; }
    [JsonConverter(typeof(ElevationArrayConverter))]
    public byte[]? Elevations { get; init; }
    public NativeActor[] Actors { get; init; } = [];
    public NativeConnection[] Connections { get; init; } = [];
    public NativeWarp[] Warps { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeFloorDrop[]? FloorDrops { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowCycling { get; init; }
    public NativeEvent[] Events { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeStepTrigger[]? StepTriggers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeInteractPoint[]? InteractPoints { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CampaignRegion { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeCampaignMapType? CampaignMapType { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeWildEncounterTable[]? Encounters { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeCellVariant[]? CellVariants { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeMapAuthoring? Authoring { get; init; }
    [JsonIgnore]
    public NativePrefabInstance[] PrefabInstances => Authoring?.Prefabs ?? [];
    public IEnumerable<string> EventActorIds() =>
        (Actors ?? []).OfType<NativeActor>().Select(actor => actor.Id)
            .Concat((InheritedActors ?? []).OfType<InheritedCampaignActor>().Select(actor => actor.Id));

    public bool Contains(NativePoint point) => point.X >= 0 && point.Y >= 0 && point.X < Width && point.Y < Height;
    public int Index(NativePoint point) => point.Y * Width + point.X;
    public byte ElevationAt(int index) => Elevations?[index] ?? 3;
}

public sealed class ElevationArrayConverter : JsonConverter<byte[]>
{
    public override byte[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Elevations must be an array of numbers.");
        var elevations = new List<byte>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (!reader.TryGetByte(out byte elevation) || elevations.Count >= 128 * 128)
                throw new JsonException("Invalid elevation array.");
            elevations.Add(elevation);
        }
        if (reader.TokenType != JsonTokenType.EndArray) throw new JsonException("Incomplete elevation array.");
        return elevations.ToArray();
    }

    public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (byte elevation in value) writer.WriteNumberValue(elevation);
        writer.WriteEndArray();
    }
}

public sealed record NativeProject(int SchemaVersion, string Id, string Name, NativeTileset[] Tilesets, NativeMap[] Maps)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeTrainerDefinition[]? Trainers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeAuthoringCatalog? Authoring { get; init; }
    [JsonIgnore]
    public NativePrefab[] Prefabs => Authoring?.Prefabs ?? [];
    [JsonIgnore]
    public NativeTerrainBrush[] TerrainBrushes => Authoring?.TerrainBrushes ?? [];
}

public static class NativeContentJson
{
    public const int SchemaVersion = 1;
    public const int CellSize = 16;
    public const string PackageFileName = "forge-package.json";

    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        // Una condición válida puede estar dentro de ocho niveles de acciones.
        MaxDepth = 48,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };
}
