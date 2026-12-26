namespace Emerald.World;
public interface IDialogueService
{
    bool IsOpen { get; }
    bool IsFullyPrinted => true;
    string? CurrentMessage { get; }
    IReadOnlyList<string> History { get; }
    void Show(string messageId);
    void Close();
}

public sealed class RecordingDialogueService : IDialogueService, IResolvedDialogueService
{
    private readonly List<string> _history = [];
    public bool IsOpen { get; private set; }
    public string? CurrentMessage { get; private set; }
    public string? CurrentText { get; private set; }
    public IReadOnlyList<string> History => _history;

    public void Show(string messageId)
    {
        if (string.IsNullOrWhiteSpace(messageId))
            throw new ArgumentException("A source message identifier is required.", nameof(messageId));
        if (IsOpen)
            throw new InvalidOperationException("A dialogue message is already open.");
        CurrentMessage = messageId;
        CurrentText = null;
        IsOpen = true;
        _history.Add(messageId);
    }

    public void Close()
    {
        if (!IsOpen)
            throw new InvalidOperationException("No dialogue message is open.");
        CurrentMessage = null;
        CurrentText = null;
        IsOpen = false;
    }

    public void Show(ResolvedSourceText content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Show(content.Id);
        CurrentText = content.Text;
    }
}

public interface IEventHostService
{
    bool InputLocked { get; }
    void LockAll();
    void ReleaseAll();
}

public sealed class RecordingEventHostService : IEventHostService
{
    public bool InputLocked { get; private set; }
    public int LockCount { get; private set; }
    public int ReleaseCount { get; private set; }

    public void LockAll()
    {
        if (InputLocked) throw new InvalidOperationException("Event host is already locked.");
        InputLocked = true;
        LockCount++;
    }

    public void ReleaseAll()
    {
        if (!InputLocked) throw new InvalidOperationException("Event host is not locked.");
        InputLocked = false;
        ReleaseCount++;
    }
}

public sealed class NoopEventHostService : IEventHostService
{
    public bool InputLocked => false;
    public void LockAll() { }
    public void ReleaseAll() { }
}

public interface IEventEmotes
{
    void Show(string executionId, string actor, string expression);
    bool IsActive(string executionId, string actor);
}

public enum EventPokemonNamingStatus { Unavailable, Waiting, Complete }
public enum EventTradeStatus { Unavailable, Waiting, Cancelled, Complete }
public readonly record struct EventTradeResult(EventTradeStatus Status, EventChoiceMenu? Menu = null);

public sealed record EventSpeciesBinding(string Receipt, bool RecoverSoleMember);

public interface IAuthoredPartyEvents
{
    ushort CountItem(ushort item);
    int Count { get; }
    string? FieldMoveUser(Emerald.Content.FieldMove move);
    bool HasSpecies(ushort species);
    uint? ReceivedPokemon(string receipt);
    void BufferSpecies(EventSpeciesBinding binding);
    bool TryGivePokemon(ushort species, byte level, string receipt);
    EventTradeResult TradePokemon(string execution, string receipt, Emerald.Content.NativeTradeOffer offer, int? selection);
    void CancelTrade(string execution);
    EventPokemonNamingStatus NamePokemon(string execution, string receipt);
    void CancelNaming(string execution);
    bool TryRemoveItem(ushort item, ushort quantity);
    bool TryPayMoney(uint amount);
    bool TryExchangeItem(EventItemExchange exchange);
    bool TryGiveItem(ushort item, ushort quantity, string? receipt = null, bool bufferGift = false);
    void UnlockPokedex();
    void HealParty();
}

public interface IEventCamera
{
    void Move(string execution, int x, int y, int durationTicks, string expectedMap, string? subjectGraphics = null);
    void Focus(string execution, string actor, int durationTicks, bool follow);
    bool IsMoving(string execution);
    void Restore(string execution);
}

public interface IEventDayCare
{
    EventChoiceMenu? Continue(string execution, int? selection);
    void Cancel(string execution);
}

public sealed class NativeEventServices
{
    public IDialogueService Dialogue { get; }
    public IEventHostService Host { get; }
    public IMovementScheduler? Movement { get; }
    public SourceWorldStateService? State { get; }
    public NativeObjectRegistry? Objects { get; }
    public INativeTrainerBattleService? TrainerBattles { get; }
    public SourceDoorService? Doors {get;}
    public SourceSoundService? Sounds {get;}
    public IEventWarpService? Warps {get;}
    public ISourceSpecialService? Specials {get;}
    public SourceFanfareService? Fanfare {get;}
    public IEventEmotes? Emotes { get; init; }
    public IEventCamera? Camera { get; init; }
    public IEventWildBattles? WildBattles { get; init; }
    public IEventPokemonSelection? PokemonSelection { get; init; }
    public IEventDayCare? DayCare { get; init; }
    public IAuthoredPartyEvents? Authored { get; init; }
    public EventContentCatalog? Content { get; init; }

    // Los arneses que ejecutan instrucciones sueltas no necesitan construir una campaña.
    internal TimedMovementProgram MovementProgram(string encoded) =>
        Content?.Movement(encoded) ?? TimedMovementProgramCodec.Read(encoded);

    public NativeEventServices(IDialogueService dialogue,IEventHostService host,IMovementScheduler? movement=null,
        SourceWorldStateService? state=null,NativeObjectRegistry? objects=null,INativeTrainerBattleService? trainerBattles=null,SourceDoorService? doors=null,SourceSoundService? sounds=null,IEventWarpService? warps=null,ISourceSpecialService? specials=null,SourceFanfareService? fanfare=null)
    { Dialogue=dialogue;Host=host;Movement=movement;State=state;Objects=objects;TrainerBattles=trainerBattles;Doors=doors;Sounds=sounds;Warps=warps;Specials=specials;Fanfare=fanfare; }
}
