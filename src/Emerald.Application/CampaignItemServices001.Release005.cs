using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record PcReleaseReview005(string Outcome, string? Message);

public static class SourceStorageReleaseRules005
{
    private sealed record Restriction(string? Map, int Move);
    private sealed record Profile(int Schema,int Generation,int MinimumOwned,int[] Mail,Restriction[] Restricted,
        int ShrinkFrames,int ShrinkDelta,int ReturnFrames,int ReturnInitial,int ReturnDelta,bool ReturnHeldItem);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceStorageReleaseRules005).Assembly.GetManifestResourceStream("Emerald.Application.Data.storage-release-005.json")
            ??throw new InvalidDataException("Storage release rules are absent.");
        var p=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Empty storage release rules.");
        if(p.Schema!=1||p.Generation!=9||p.MinimumOwned!=3||p.Mail.Length!=12||p.Restricted.Length!=6||
            p.ShrinkFrames!=120||p.ShrinkDelta!=-2||p.ReturnFrames!=15||p.ReturnInitial!=16||p.ReturnDelta!=16||!p.ReturnHeldItem)
            throw new InvalidDataException("Unrepresented release configuration.");
        return p;
    }
    public static int MinimumOwned=>Data.MinimumOwned;
    public static int ShrinkFrames=>Data.ShrinkFrames;
    public static int ReturnFrames=>Data.ReturnFrames;
    public static int ShrinkScale(int frame)=>256+Data.ShrinkDelta*Math.Clamp(frame,0,Data.ShrinkFrames);
    public static int ReturnScale(int frame)=>Data.ReturnInitial+Data.ReturnDelta*Math.Clamp(frame,0,Data.ReturnFrames);
    public static bool IsMail(ItemId item)=>Data.Mail.Contains((int)item);
    public static IReadOnlyList<int> RestrictedMoves(string map)=>Array.AsReadOnly(Data.Restricted
        .Where(row=>row.Map is null||row.Map==map).Select(row=>row.Move).Distinct().ToArray());
}

public sealed partial class CampaignItemServices001
{
    private PartyPokemon ReleaseMember005(int? partySlot,StorageSlot067? boxSlot,PartyPokemon expected)
    {
        if(partySlot.HasValue==boxSlot.HasValue)throw new ArgumentException("Select one Pokémon owner.");
        if(partySlot is <0 or >=PartyState.MaxPartySize)throw new ArgumentOutOfRangeException(nameof(partySlot));
        var member=partySlot is {} slot?state.Party.Slots[slot]:state.CampaignServices005?.Storage.Get(boxSlot!.Value);
        if(member is null||!ReferenceEquals(member,expected))throw new InvalidOperationException("The selected Pokémon changed before release.");
        return member;
    }
    public PcReleaseReview005 ReviewRelease005(int? partySlot,StorageSlot067? boxSlot,PartyPokemon expected,string map)
    {
        if(state.CampaignServices005 is null)throw new InvalidOperationException("This legacy save has no explicit campaign storage owner.");
        if(string.IsNullOrWhiteSpace(map)||!map.StartsWith("MAP_",StringComparison.Ordinal))
            throw new ArgumentException("Release requires the actual source map.",nameof(map));
        var member=ReleaseMember005(partySlot,boxSlot,expected);
        if(partySlot is {} slot&&!state.Party.UsableSlots().Any(other=>other!=slot))
            return new("Blocked",SourcePcUi005.StorageMessage005("MSG_LAST_POKE"));
        if(member.Origin005?.IsEgg==true)return new("Blocked",SourcePcUi005.StorageMessage005("MSG_CANT_RELEASE_EGG"));
        if(member.HeldItem is {} item&&SourceStorageReleaseRules005.IsMail(item))
            return new("Blocked",SourcePcUi005.StorageMessage005("MSG_PLEASE_REMOVE_MAIL"));
        var others=state.Party.Slots.OfType<PartyPokemon>().Concat(state.CampaignServices005!.Storage.Snapshot().Members.Select(row=>row.Member))
            .Where(mon=>!ReferenceEquals(mon,member)).ToArray();
        if(others.Length+1<SourceStorageReleaseRules005.MinimumOwned)return new("CameBack",null);
        var restricted=SourceStorageReleaseRules005.RestrictedMoves(map).Where(move=>member.Moves.Any(known=>known.MoveId==move));
        if(restricted.Any(move=>!others.Any(mon=>mon.Moves.Any(known=>known.MoveId==move))))return new("CameBack",null);
        return new("Allowed",null);
    }

    public CampaignItemResult001 ReleasePokemon005(int? partySlot,StorageSlot067? boxSlot,PartyPokemon expected,string map,bool fromHand=false)
    {
        var review=ReviewRelease005(partySlot,boxSlot,expected,map);
        if(review.Outcome!="Allowed")return new(false,review.Message??"The Pokémon came back; the native release restriction remains active.");
        // ReleaseMon's MODE_MOVE branch discards the moving record, including
        // its equipped item. Only the stationary branches call AddBagItem.
        if(!fromHand&&expected.HeldItem is {} item)
        {
            // Native ReleaseMon ignores AddBagItem failure. Preserve this explicit
            // restriction instead of silently losing an item in a partial model.
            var preview=InventoryState.FromCheckpoint104(state.Inventory.CaptureCheckpoint104());
            bool fits;try{fits=preview.TryAdd(item,1);}catch(NotSupportedException){fits=false;}
            if(!fits)return new(false,"Release cannot return the held item to this BAG; no Pokémon or item was changed.");
            if(!state.Inventory.TryAdd(item,1))throw new InvalidOperationException("BAG changed after release preflight.");
        }
        if(partySlot is {} slot)state.Party.RemoveForPc005(slot);
        else state.CampaignServices005!.Storage.Remove(boxSlot!.Value);
        return new(true,SourcePcUi005.StorageMessage005("MSG_WAS_RELEASED",expected.Nickname??SpeciesCatalog.Get(expected.Pokemon.Species).Name));
    }
}
