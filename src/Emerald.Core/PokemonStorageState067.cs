using System.Text.Json;
namespace Emerald.Core;

public readonly record struct StorageSlot067(int Box,int Position);
public sealed record StoredPokemon067(StorageSlot067 Slot,PartyPokemon Member);
public sealed record PokemonStorageSnapshot067(int CurrentBox,IReadOnlyList<StoredPokemon067> Members);

public static class SourceStorageRules067
{
    private sealed record Profile(int Schema,int BoxCount,int Rows,int Columns,bool SwapIntoParty,bool BlockHmSwap,int[] HmMoves);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceStorageRules067).Assembly.GetManifestResourceStream("Emerald.Core.Data.storage-rules-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1)throw new InvalidDataException("Unknown source storage profile.");return data;
    }
    public static int BoxCount=>Data.BoxCount;
    public static int BoxSize=>Data.Rows*Data.Columns;
    public static bool SwapIntoParty=>Data.SwapIntoParty;
    public static bool CanSwapOut(PartyPokemon member)=>!Data.BlockHmSwap||!member.Moves.Any(m=>Data.HmMoves.Contains(m.MoveId));
}

/// <summary>Session-owned source-capacity storage, shared by encounters. Reuses the
/// existing Pokémon record; HP/status remain because this source's BoxPokemon stores them.
/// No disk save, native box layout or full PC management UI is implied.</summary>
public sealed class PokemonStorageState067
{
    private readonly PartyPokemon?[] _members=new PartyPokemon?[SourceStorageRules067.BoxCount*SourceStorageRules067.BoxSize];
    public int CurrentBox {get;private set;}
    public int Count=>_members.Count(m=>m is not null);
    public bool Contains(uint identity)=>_members.Any(m=>m?.Personality==identity);
    public void SelectBox(int box)
    {
        if(box<0||box>=SourceStorageRules067.BoxCount)throw new ArgumentOutOfRangeException(nameof(box));CurrentBox=box;
    }
    private static int Index(StorageSlot067 slot)
    {
        if(slot.Box<0||slot.Box>=SourceStorageRules067.BoxCount||slot.Position<0||slot.Position>=SourceStorageRules067.BoxSize)throw new ArgumentOutOfRangeException(nameof(slot));
        return slot.Box*SourceStorageRules067.BoxSize+slot.Position;
    }
    public PartyPokemon? Get(StorageSlot067 slot)=>_members[Index(slot)];
    public bool TryFindFree(out StorageSlot067 slot)
    {
        for(int offset=0;offset<SourceStorageRules067.BoxCount;offset++)
        {
            int box=(CurrentBox+offset)%SourceStorageRules067.BoxCount;
            for(int position=0;position<SourceStorageRules067.BoxSize;position++)
            {
                slot=new(box,position);if(_members[Index(slot)] is null)return true;
            }
        }
        slot=default;return false;
    }
    public void Deposit(StorageSlot067 slot,PartyPokemon member)
    {
        member.Validate();int index=Index(slot);
        if(_members[index] is not null)throw new InvalidOperationException("Storage destination is occupied.");
        if(Contains(member.Personality))throw new InvalidOperationException("This Pokémon identity is already stored.");
        // CopyMonToPC explicitly calls MonRestorePP before copying the boxed data.
        _members[index]=member with{Moves=Array.AsReadOnly(member.Moves.Select(m=>m with{CurrentPp=m.MaxPp}).ToArray())};
    }
    public PokemonStorageSnapshot067 Snapshot()=>new(CurrentBox,Array.AsReadOnly(_members.Select((member,index)=>member is null?null:new StoredPokemon067(new(index/SourceStorageRules067.BoxSize,index%SourceStorageRules067.BoxSize),member)).OfType<StoredPokemon067>().ToArray()));
    /// <summary>Restore stored state, without repeating the PP-restoring deposit
    /// operation. The new owner is published only after every slot is valid.</summary>
    public static PokemonStorageState067 FromCheckpoint105(PokemonStorageSnapshot067 checkpoint)
    {
        if(checkpoint.CurrentBox<0||checkpoint.CurrentBox>=SourceStorageRules067.BoxCount||checkpoint.Members is null)
            throw new InvalidDataException("Invalid storage checkpoint.");
        var restored=new PokemonStorageState067();var identities=new HashSet<uint>();
        foreach(var stored in checkpoint.Members)
        {
            if(stored is null||stored.Member is null)throw new InvalidDataException("Missing stored Pokémon.");
            int index=Index(stored.Slot);var member=stored.Member.Validate();
            if(restored._members[index] is not null||!identities.Add(member.Personality))throw new InvalidDataException("Duplicate storage slot or Pokémon identity.");
            restored._members[index]=member with{Moves=Array.AsReadOnly(member.Moves.ToArray())};
        }
        restored.CurrentBox=checkpoint.CurrentBox;return restored;
    }
}
