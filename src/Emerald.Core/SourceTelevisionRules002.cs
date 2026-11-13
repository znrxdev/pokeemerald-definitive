using System.Text.Json;

namespace Emerald.Core;

public sealed record TvMasters002(ushort Caught,ushort CaughtSpecies,ushort Steps,ushort PlayerSpecies,byte Location);
public sealed record TvNumberOne002(byte Action,ushort Count);
public sealed record TvCaught002(ushort Species,string Nickname,byte Ball,byte BallsUsed,byte NicknameLanguage);
public sealed record TvFailed002(ushort PlayerSpecies,ushort OpponentSpecies,byte BallsUsed,byte Outcome,byte Location);
public sealed record TvPurchase002(ushort Item,ushort Quantity);
public sealed record TvShopping002(byte Location,bool PriceReduced,IReadOnlyList<TvPurchase002> Purchases);
public sealed record TvShow002(byte Kind,ushort TrainerId,string PlayerName,byte Language,
    TvMasters002? Masters=null,TvNumberOne002? NumberOne=null,TvCaught002? Caught=null,
    TvFailed002? Failed=null,TvShopping002? Shopping=null);

/// <summary>NewGame-cleared, pre-Champion records. These local Record Mix
/// records remain inactive; they do not invent an on-air show or a broadcast UI.</summary>
public sealed class TelevisionState002
{
    public const string Contract="pre-champion-tv-records-v1";
    public IReadOnlyList<TvShow002?> Shows {get;}
    private TelevisionState002(IReadOnlyList<TvShow002?> shows)
    {
        SourceTelevisionRules002.Validate(shows);
        Shows=Array.AsReadOnly(shows.Select(show=>show?.Shopping is {} shopping
            ?show with{Shopping=shopping with{Purchases=Array.AsReadOnly(shopping.Purchases.ToArray())}}:show).ToArray());
    }
    public static TelevisionState002 NewGame()=>new(new TvShow002?[25]);
    public static TelevisionState002 Restore(IReadOnlyList<TvShow002?> shows)=>new(shows);
}

public static class SourceTelevisionRules002
{
    private sealed record Document(int Schema,string Profile,int Slots,int TemporarySlot,
        Dictionary<string,int> Constants,Dictionary<string,string> SourceHashes,Dictionary<string,byte> ShopSections);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        using var stream=typeof(SourceTelevisionRules002).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.television-rules-002.json")??throw new InvalidDataException("TV source contract absent.");
        var d=JsonSerializer.Deserialize<Document>(stream);
        if(d is not{Schema:1,Profile:TelevisionState002.Contract,Slots:25,TemporarySlot:24,SourceHashes.Count:17,ShopSections.Count:2}||
            !new[]{5,3,21,22,23,25,37}.SequenceEqual(new[]{"NUM_NORMAL_TVSHOW_SLOTS","SMARTSHOPPER_NUM_ITEMS",
                "TVSHOW_POKEMON_TODAY_CAUGHT","TVSHOW_SMART_SHOPPER","TVSHOW_POKEMON_TODAY_FAILED",
                "TVSHOW_WORLD_OF_MASTERS","TVSHOW_NUMBER_ONE"}.Select(k=>d.Constants[k])))
            throw new InvalidDataException("Unreviewed TV source contract.");
        return d;
    }
    public static byte ShopSection(string map)=>Data.ShopSections.TryGetValue(map,out byte section)?section:
        throw new NotSupportedException("TV shop header has not been source-projected: "+map);
    public static void Validate(IReadOnlyList<TvShow002?> shows)
    {
        if(shows is null||shows.Count!=Data.Slots)throw new InvalidDataException("TV needs exactly 25 source slots.");
        for(int i=0;i<shows.Count;i++)
        {
            if(shows[i] is not {} show)continue;
            if(i<5||new object?[]{show.Masters,show.NumberOne,show.Caught,show.Failed,show.Shopping}.Count(p=>p is not null)!=1)
                throw new InvalidDataException("Invalid or ambiguous pre-Champion TV record.");
            if(i==24)
            {
                if(show is not{Kind:25,Masters:not null,TrainerId:0,PlayerName:"",Language:0})
                    throw new InvalidDataException("The temporary slot belongs to World of Masters.");
            }
            else if(string.IsNullOrEmpty(show.PlayerName)||show.PlayerName.Length>7||
                show.PlayerName.Any(c=>!char.IsLetterOrDigit(c))||show.Language!=2)
                throw new InvalidDataException("TV record identity/language absent.");
            bool valid=show.Kind switch
            {
                25=>show.Masters is{CaughtSpecies:>0,PlayerSpecies:>0},
                37=>show.NumberOne is{Action:<7,Count:>0} && i<24,
                21=>show.Caught is{Species:>0,Nickname.Length:>0 and <=10,Ball:>0,BallsUsed:>0,NicknameLanguage:2}&&i<24,
                23=>show.Failed is{PlayerSpecies:>0,OpponentSpecies:>0,BallsUsed:>2,Outcome:1 or 6}&&i<24,
                22=>show.Shopping is{PriceReduced:false,Purchases.Count:3} shopping &&
                    shopping.Purchases.All(p=>p is not null&&(p.Quantity==0)==(p.Item==0))&&i<24,
                _=>false
            };
            if(!valid)throw new InvalidDataException("Unsupported TV record payload.");
        }
    }
    private static int Empty(TvShow002?[] shows)=>Array.FindIndex(shows,5,19,p=>p is null);
    private static bool Own(TvShow002? show,byte kind,ushort playerId)=>show is not null&&show.Kind==kind&&show.TrainerId==playerId;
    private static void Compact(TvShow002?[] shows)
    {
        int target=5;
        for(int i=5;i<24;i++)if(shows[i] is {} show){shows[target++]=show;}
        while(target<24)shows[target++]=null;
    }
    private static TvShow002 Header(byte kind,uint otid,string name)=>new(kind,unchecked((ushort)otid),name,2);
    private static void ValidateContext(uint steps,string name)
    {
        if(steps>0xFFFFFF||string.IsNullOrEmpty(name)||name.Length>7||name.Any(c=>!char.IsLetterOrDigit(c)))
            throw new InvalidDataException("Invalid native TV identity or step context.");
    }
    public static TelevisionState002 Daily(TelevisionState002 state,IReadOnlyList<ushort> counters,
        uint steps,uint otid,string name)
    {
        ValidateContext(steps,name);
        if(counters.Count!=7)throw new ArgumentException("Seven Number One counters are required.");
        var shows=state.Shows.ToArray();
        if(shows[24]?.Masters is {} temporary)
        {
            int slot=Empty(shows);
            if(temporary.Caught>=20&&slot!=-1&&!shows.Skip(5).Take(19).Any(s=>Own(s,25,(ushort)otid)))
                shows[slot]=Header(25,otid,name) with{Masters=temporary with{Steps=unchecked((ushort)(steps-temporary.Steps))}};
            shows[24]=null; // Always retired, even below threshold, duplicate or full.
        }
        int[] thresholds=SourceDailyCalendarRules002.NumberOneThresholds.Values.ToArray();
        int action=Enumerable.Range(0,7).FirstOrDefault(i=>counters[i]>=thresholds[i],-1);
        if(action!=-1)
        {
            int old=Array.FindIndex(shows,5,19,s=>Own(s,37,(ushort)otid));
            if(old!=-1){shows[old]=null;Compact(shows);}
            int slot=Empty(shows);
            if(slot!=-1)shows[slot]=Header(37,otid,name) with{NumberOne=new((byte)action,counters[action])};
        }
        return TelevisionState002.Restore(shows);
    }
    public static TelevisionState002 EndBattle(TelevisionState002 state,ushort playerSpecies,ushort opponentSpecies,
        ushort? caughtSpecies,string? nickname,string sourceSpeciesName,byte ball,ushort attempts,byte outcome,
        byte location,uint steps,uint otid,string name)
    {
        ValidateContext(steps,name);
        if(playerSpecies==0||opponentSpecies==0)throw new ArgumentException("TV needs the real end-of-battle species.");
        var shows=state.Shows.ToArray();
        byte used=(byte)Math.Min(255,(int)attempts);
        if(caughtSpecies is {} species)
        {
            if(species==0)throw new ArgumentException("Caught species cannot be empty.");
            var old=shows[24]?.Masters;
            var temporary=new TvMasters002(unchecked((ushort)((old?.Caught??0)+1)),species,
                old?.Steps??unchecked((ushort)steps),playerSpecies,location);
            shows[24]=new(25,0,"",0,Masters:temporary);
            int slot=Empty(shows);
            if(slot!=-1&&used>0&&!string.IsNullOrEmpty(nickname)&&nickname!=sourceSpeciesName&&
                !shows.Skip(5).Take(19).Any(s=>Own(s,21,(ushort)otid)))
                shows[slot]=Header(21,otid,name) with{Caught=new(species,nickname,ball,used,2)};
        }
        else if(used>2&&outcome is 1 or 6)
        {
            int slot=Empty(shows);
            if(slot!=-1&&!shows.Skip(5).Take(19).Any(s=>Own(s,23,(ushort)otid)))
                shows[slot]=Header(23,otid,name) with{Failed=new(playerSpecies,opponentSpecies,used,outcome,location)};
        }
        return TelevisionState002.Restore(shows);
    }
    public static TvPurchase002[] RecordPurchase(IReadOnlyList<TvPurchase002> history,ushort item,ushort quantity)
    {
        ValidatePurchases(history);
        if(item==0||quantity==0)throw new ArgumentException("Only a committed purchase can enter history.");
        var rows=history.ToArray();
        int slot=Array.FindIndex(rows,p=>p.Item==item&&p.Quantity!=0);
        if(slot!=-1)rows[slot]=new(item,(ushort)Math.Min(255,rows[slot].Quantity+(int)quantity));
        else if((slot=Array.FindIndex(rows,p=>p.Quantity==0))!=-1)rows[slot]=new(item,quantity);
        return rows;
    }
    private static void ValidatePurchases(IReadOnlyList<TvPurchase002> history)
    {
        if(history is null||history.Count!=3||history.Any(p=>p is null||(p.Item==0)!=(p.Quantity==0)))
            throw new InvalidDataException("Invalid source purchase history.");
    }
    public static TelevisionState002 QuitShop(TelevisionState002 state,IReadOnlyList<TvPurchase002> history,
        string map,byte location,uint otid,string name,ref Sfc32Random random)
    {
        ValidateContext(0,name);
        ValidatePurchases(history);
        if(map is "MAP_TRAINER_HILL_ENTRANCE" or "MAP_BATTLE_FRONTIER_MART")return state;
        var pending=random;
        // RandomChance(NONE,1,3) -> RandomWeighted(2,1), last bucket succeeds.
        bool selected=(3u*pending.Next16()>>16)==2;
        var shows=state.Shows.ToArray();int slot=Empty(shows);
        if(selected&&slot!=-1&&!shows.Skip(5).Take(19).Any(s=>Own(s,22,(ushort)otid)))
        {
            var rows=history.ToArray();
            for(int i=0;i<2;i++)for(int j=i+1;j<3;j++)
                if(rows[i].Quantity<rows[j].Quantity)(rows[i],rows[j])=(rows[j],rows[i]);
            if(rows[0].Quantity>=20)
                shows[slot]=Header(22,otid,name) with{Shopping=new(location,false,rows)};
        }
        var result=TelevisionState002.Restore(shows);
        random=pending;
        return result;
    }
}
