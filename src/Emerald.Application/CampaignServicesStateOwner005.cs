using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    public CampaignServicesStateOwner005? CampaignServices005 { get; internal set; }

    internal void HealPlayerParty005()
    {
        Party.HealAll();
        if (Party.Active is null && Party.UsableSlots().FirstOrDefault(-1) is int slot && slot >= 0)
            Party.SelectActive(slot);
        // Effective OW_PC_HEAL is GEN9. HealPlayerParty heals BoxPokemon too.
        CampaignServices005?.Storage.HealAll();
    }
}

/// <summary>One campaign owner for the existing Pokémon storage and its box metadata.</summary>
public sealed class CampaignServicesStateOwner005
{
    private readonly PartyState _party;
    private readonly string[] _boxNames;
    private readonly byte[] _wallpapers;
    public PokemonStorageState067 Storage { get; }
    public IReadOnlyList<string> BoxNames { get; }
    public IReadOnlyList<byte> Wallpapers { get; }
    public WaldaWallpaper005 Walda { get; internal set; } = WaldaWallpaper005.Initial;
    public CampaignAcquisitionState006? Acquisition006 { get; internal set; }
    public EasyChatProfile002? EasyChatProfile002 { get; internal set; }
    public QuestionnaireAnswer002? Questionnaire002 { get; internal set; }
    internal const int MailboxCapacity002 = 10;
    internal WrittenMail002?[] Mailbox002 { get; } = new WrittenMail002?[MailboxCapacity002];
    public IReadOnlyList<WrittenMail002?> MailboxSnapshot002() => Array.AsReadOnly(Mailbox002.ToArray());

    internal CampaignServicesStateOwner005(PartyState party) : this(party, new PokemonStorageState067(),
        Enumerable.Range(1, SourceStorageRules067.BoxCount).Select(box => $"BOX{box}").ToArray(),
        Enumerable.Range(0, SourceStorageRules067.BoxCount).Select(box => (byte)(box % 4)).ToArray()) { }

    internal CampaignServicesStateOwner005(PartyState party, PokemonStorageState067 storage,
        string[] names, byte[] wallpapers)
    {
        if (names is null || names.Length != SourceStorageRules067.BoxCount ||
            names.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > 8 || name.Any(char.IsControl)) ||
            wallpapers is null || wallpapers.Length != SourceStorageRules067.BoxCount ||
            wallpapers.Any(wallpaper => wallpaper >= 17))
            throw new InvalidDataException("Invalid box names or wallpapers.");

        _party = party;
        Storage = storage;
        _boxNames = names.ToArray();
        _wallpapers = wallpapers.ToArray();
        BoxNames = Array.AsReadOnly(_boxNames);
        Wallpapers = Array.AsReadOnly(_wallpapers);
    }

    internal void RenameCurrentBox005(string name)
    {
        if (name.Length > 8) throw new ArgumentException("The original box name accepts up to eight characters.", nameof(name));
        NicknameRules.Validate(name);
        _boxNames[Storage.CurrentBox] = name;
    }

    internal void SetWallpaper005(byte wallpaper)
    {
        if (wallpaper > WaldaWallpaper005.Friends ||
            (wallpaper == WaldaWallpaper005.Friends && !Walda.Unlocked))
            throw new ArgumentOutOfRangeException(nameof(wallpaper));
        _wallpapers[Storage.CurrentBox] = wallpaper;
    }

    public void Deposit(int partySlot, StorageSlot067 destination)
    {
        if (partySlot < 0 || partySlot >= PartyState.MaxPartySize || _party.Slots[partySlot] is not { } member)
            throw new InvalidOperationException("Select an occupied party slot.");
        if (!_party.UsableSlots().Any(slot => slot != partySlot))
            throw new InvalidOperationException("That's your last usable Pokémon.");

        Storage.PlaceFromPc005(destination, member);
        _party.RemoveAndCompact005(partySlot);
    }

    public void Withdraw(StorageSlot067 source)
    {
        var member = Storage.Get(source) ?? throw new InvalidOperationException("Select an occupied box slot.");
        _party.Add(member);
        Storage.Remove(source);
    }
    public void WithdrawToSlot005(StorageSlot067 source,int partySlot)
    {
        if(partySlot is <0 or >=PartyState.MaxPartySize||_party.Slots[partySlot] is not null)
            throw new InvalidOperationException("Select an empty party slot.");
        var member=Storage.Get(source)??throw new InvalidOperationException("Select an occupied box slot.");
        _party.SetSlot(partySlot,member);
        Storage.Remove(source);
    }

    public void Move(StorageSlot067 source, StorageSlot067 destination) => Storage.Move(source, destination);
    public void SetMarkings005(int? partySlot, StorageSlot067? boxSlot, PartyPokemon expected, byte markings)
    {
        if (partySlot.HasValue == boxSlot.HasValue) throw new ArgumentException("Select one Pokémon owner.");
        if (markings > 15) throw new ArgumentOutOfRangeException(nameof(markings));
        if (partySlot is < 0 or >= PartyState.MaxPartySize) throw new ArgumentOutOfRangeException(nameof(partySlot));
        var current = partySlot is { } slot ? _party.Slots[slot] : Storage.Get(boxSlot!.Value);
        if (current is null || !ReferenceEquals(current, expected))
            throw new InvalidOperationException("The selected Pokémon changed while marking.");
        if (current.Origin005 is not { } origin)
            throw new InvalidOperationException("Markings are unavailable in this legacy Pokémon record; acquisition data will not be invented.");
        if (origin.Markings == markings) return;
        var updated = (current with { Origin005 = origin with { Markings = markings } }).Validate();
        if (partySlot is { } target) _party.UpdateSlot(target, _ => updated);
        else Storage.ReplaceFromPc005(boxSlot!.Value, current, updated);
    }
    public void SwapPartyWithBox005(int partySlot,StorageSlot067 boxSlot)
    {
        if(partySlot is <0 or >=PartyState.MaxPartySize||_party.Slots[partySlot] is not {} party)
            throw new InvalidOperationException("Select an occupied party slot.");
        var boxed=Storage.Get(boxSlot)??throw new InvalidOperationException("Select an occupied box slot.");
        // The HM guard in SourceStorageRules067 belongs to catch-time party
        // replacement. CanShiftMon in the ordinary PC checks live party HP.
        if(_party.Slots.Any(mon=>mon?.Personality==boxed.Personality))
            throw new InvalidOperationException("This party/box exchange is not available.");
        if(boxed.IsFainted&&!_party.UsableSlots().Any(slot=>slot!=partySlot))
            throw new InvalidOperationException("That's your last usable Pokémon.");
        boxed.Validate();party.Validate();
        Storage.ReplaceFromPc005(boxSlot,boxed,party);
        _party.SetSlot(partySlot,boxed);
        if(_party.Active is { IsFainted:true })
            _party.SelectActive(_party.UsableSlots().First());
    }
}
