using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    public CampaignServicesStateOwner? CampaignServices { get; internal set; }

    internal void HealPlayerParty()
    {
        Party.HealAll();
        if (Party.Active is null && Party.UsableSlots().FirstOrDefault(-1) is int slot && slot >= 0)
            Party.SelectActive(slot);
        // Effective OW_PC_HEAL is GEN9. HealPlayerParty heals BoxPokemon too.
        CampaignServices?.Storage.HealAll();
    }
}

/// <summary>One campaign owner for the existing Pokémon storage and its box metadata.</summary>
public sealed class CampaignServicesStateOwner
{
    private readonly PartyState _party;
    private readonly string[] _boxNames;
    private readonly byte[] _wallpapers;
    public PokemonStorageState Storage { get; }
    public IReadOnlyList<string> BoxNames { get; }
    public IReadOnlyList<byte> Wallpapers { get; }
    public WaldaWallpaper Walda { get; internal set; } = WaldaWallpaper.Initial;
    public CampaignAcquisitionState? Acquisition { get; internal set; }
    public EasyChatProfile? EasyChatProfile { get; internal set; }
    public QuestionnaireAnswer? Questionnaire { get; internal set; }
    internal const int MailboxCapacity = 10;
    internal WrittenMail?[] Mailbox { get; } = new WrittenMail?[MailboxCapacity];
    public IReadOnlyList<WrittenMail?> MailboxSnapshot() => Array.AsReadOnly(Mailbox.ToArray());

    internal CampaignServicesStateOwner(PartyState party) : this(party, new PokemonStorageState(),
        Enumerable.Range(1, PokemonStorageRules.BoxCount).Select(box => $"BOX{box}").ToArray(),
        Enumerable.Range(0, PokemonStorageRules.BoxCount).Select(box => (byte)(box % 4)).ToArray()) { }

    internal CampaignServicesStateOwner(PartyState party, PokemonStorageState storage,
        string[] names, byte[] wallpapers)
    {
        if (names is null || names.Length != PokemonStorageRules.BoxCount ||
            names.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > 8 || name.Any(char.IsControl)) ||
            wallpapers is null || wallpapers.Length != PokemonStorageRules.BoxCount ||
            wallpapers.Any(wallpaper => wallpaper >= 17))
            throw new InvalidDataException("Invalid box names or wallpapers.");

        _party = party;
        Storage = storage;
        _boxNames = names.ToArray();
        _wallpapers = wallpapers.ToArray();
        BoxNames = Array.AsReadOnly(_boxNames);
        Wallpapers = Array.AsReadOnly(_wallpapers);
    }

    internal void RenameCurrentBox(string name)
    {
        if (name.Length > 8) throw new ArgumentException("The original box name accepts up to eight characters.", nameof(name));
        NicknameRules.Validate(name);
        _boxNames[Storage.CurrentBox] = name;
    }

    internal void SetWallpaper(byte wallpaper)
    {
        if (wallpaper > WaldaWallpaper.Friends ||
            (wallpaper == WaldaWallpaper.Friends && !Walda.Unlocked))
            throw new ArgumentOutOfRangeException(nameof(wallpaper));
        _wallpapers[Storage.CurrentBox] = wallpaper;
    }

    public void Deposit(int partySlot, StorageSlot destination)
    {
        if (partySlot < 0 || partySlot >= PartyState.MaxPartySize || _party.Slots[partySlot] is not { } member)
            throw new InvalidOperationException("Select an occupied party slot.");
        if (!_party.UsableSlots().Any(slot => slot != partySlot))
            throw new InvalidOperationException("That's your last usable Pokémon.");

        Storage.PlaceFromPc(destination, member);
        _party.RemoveAndCompact(partySlot);
    }

    public void Withdraw(StorageSlot source)
    {
        var member = Storage.Get(source) ?? throw new InvalidOperationException("Select an occupied box slot.");
        _party.Add(member);
        Storage.Remove(source);
    }
    public void WithdrawToSlot(StorageSlot source,int partySlot)
    {
        if(partySlot is <0 or >=PartyState.MaxPartySize||_party.Slots[partySlot] is not null)
            throw new InvalidOperationException("Select an empty party slot.");
        var member=Storage.Get(source)??throw new InvalidOperationException("Select an occupied box slot.");
        _party.SetSlot(partySlot,member);
        Storage.Remove(source);
    }

    public void Move(StorageSlot source, StorageSlot destination) => Storage.Move(source, destination);
    public void SetMarkings(int? partySlot, StorageSlot? boxSlot, PartyPokemon expected, byte markings)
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
        else Storage.ReplaceFromPc(boxSlot!.Value, current, updated);
    }
    public void SwapPartyWithBox(int partySlot,StorageSlot boxSlot)
    {
        if(partySlot is <0 or >=PartyState.MaxPartySize||_party.Slots[partySlot] is not {} party)
            throw new InvalidOperationException("Select an occupied party slot.");
        var boxed=Storage.Get(boxSlot)??throw new InvalidOperationException("Select an occupied box slot.");
        // The HM guard in PokemonStorageRules belongs to catch-time party
        // replacement. CanShiftMon in the ordinary PC checks live party HP.
        if(_party.Slots.Any(mon=>mon?.Personality==boxed.Personality))
            throw new InvalidOperationException("This party/box exchange is not available.");
        if(boxed.IsFainted&&!_party.UsableSlots().Any(slot=>slot!=partySlot))
            throw new InvalidOperationException("That's your last usable Pokémon.");
        boxed.Validate();party.Validate();
        Storage.ReplaceFromPc(boxSlot,boxed,party);
        _party.SetSlot(partySlot,boxed);
        if(_party.Active is { IsFainted:true })
            _party.SelectActive(_party.UsableSlots().First());
    }
}
