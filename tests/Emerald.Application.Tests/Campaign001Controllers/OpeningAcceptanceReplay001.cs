using System.Text.Json;
using Emerald.World;

namespace Emerald.Application;

public sealed record OpeningAcceptanceDecision001(StoryReplayDecision Story,CampaignMenuCommand001? Menu=null,bool OpenMenu=false);

/// <summary>Directed acceptance controller only. Proposes normal controls by
/// observing the live session. Never writes party, coordinates, flags, money or RNG.</summary>
public sealed class OpeningAcceptanceReplay001(PlayerAvatar avatar,int starter=2,bool resumeRival=false)
{
    private readonly OpeningStoryAcceptanceReplay002 _opening=new(avatar,true,true,starter);
    private readonly CampaignRoute103AcceptanceReplay002 _route=new(avatar,starter,resumeRival,inspectOpeningSurface008:!resumeRival);
    public IReadOnlyList<string> ObservedOpeningEvents008=>_route.ObservedOpeningEvents008;
    private string _phase=resumeRival?"Rival":"Opening";
    private bool _pcWithdrawn,_bought,_sold,_visitSeen;
    private int _visit,_menuStep;
    private int _pcEmptyStep008;
    private uint? _shopInitialMoney;
    public string Stage=>_phase;
    public bool Complete(TraversalSession s)=>_phase=="Rival"&&_route.Complete(s);
    private string Home=>"MAP_LITTLEROOT_TOWN_"+(avatar==PlayerAvatar.Brendan?"BRENDANS":"MAYS")+"_HOUSE_";
    private static readonly (string Map,string Script)[] Visits=
    [
        ("MAP_OLDALE_TOWN","OldaleTown_EventScript_MartEmployee"),
        ("MAP_OLDALE_TOWN_HOUSE1","OldaleTown_House1_EventScript_Woman"),
        ("MAP_OLDALE_TOWN_HOUSE2","OldaleTown_House2_EventScript_Woman"),
        ("MAP_OLDALE_TOWN_HOUSE2","OldaleTown_House2_EventScript_Man"),
        ("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",PokemonCenterMaintenance001.EventId)
    ];
    private static OpeningAcceptanceDecision001 Input(StoryReplayDecision d)=>new(d);
    private static OpeningAcceptanceDecision001 Menu(CampaignMenuCommand001 c)=>new(new(),c);
    private static CampaignMenuCommand001 Pick(CampaignMenuSession001 menu,string prefix)
    {
        var v=menu.Snapshot;
        int wanted=Array.FindIndex(v.Entries.ToArray(),s=>s.StartsWith(prefix,StringComparison.Ordinal));
        if(wanted<0)throw new InvalidOperationException("Missing acceptance menu entry: "+v.Page+" / "+prefix);
        return v.Selection==wanted?CampaignMenuCommand001.Confirm:CampaignMenuCommand001.Down;
    }
    public OpeningAcceptanceDecision001 Decide(TraversalSession s,CampaignBattleSnapshot? trainer=null)
    {
        if(_phase=="Opening")
        {
            if(!_opening.Complete(s))return Input(_opening.Decide(s));
            _phase="HomePC";
        }
        var e=s.Events!;
        _route.ObserveOpeningEvents008(s);
        var menus=e.Menus001??throw new InvalidOperationException("Shared campaign menus absent.");
        if(trainer is not null||s.WildMenu is not null||_phase=="Rival"&&s.RecoveryOwnsInput)
            return Input(_route.Decide(s,trainer));
        if(_phase=="Visit"&&_visit<Visits.Length&&e.Snapshot.EventId==Visits[_visit].Script&&e.Snapshot.Dialogue is not null)_visitSeen=true;
        if(menus.IsOpen)
        {
            if(_phase=="HomePC")return DrivePc(s,menus);
            if(_phase=="Mart")return DriveMart(s,menus);
            if(_phase=="FieldMenus")return DriveFieldMenus(menus);
            throw new InvalidOperationException("Unexpected menu owner during "+_phase);
        }
        if(e.Choice is {} choice)return Input(new(SourceAnswer:true));
        if(e.Snapshot.Dialogue is not null && !e.CanConfirmDialogue)return Input(new());
        if(e.Snapshot.Dialogue is not null)return Input(new(Confirm:true));
        if(e.IsActive||e.RequiresNeutralInput||s.WildRequiresNeutralInput||s.Snapshot.Phase!="Idle"||s.WarpSnapshot.InputLocked||s.WarpSnapshot.RequiresNeutralInput||s.Lifecycle?.InputLocked==true)return Input(new());
        string map=s.Snapshot.Map;
        if(_phase=="HomePC")
        {
            if(_pcWithdrawn){_phase="LeaveHome";return Input(new());}
            if(map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")return Input(ToWarp(s,"MAP_LITTLEROOT_TOWN"));
            if(map=="MAP_LITTLEROOT_TOWN")return Input(ToWarp(s,Home+"1F"));
            if(map==Home+"1F")return Input(ToWarp(s,Home+"2F"));
            if(map==Home+"2F")
            {
                using var json=JsonDocument.Parse(s.Catalogue.Find(map)!.OriginalHeaderJson);
                var pc=json.RootElement.GetProperty("bg_events").EnumerateArray().Single(b=>b.GetProperty("script").GetString()!.EndsWith("EventScript_PC",StringComparison.Ordinal));
                return Input(At(s,pc.GetProperty("x").GetInt32(),pc.GetProperty("y").GetInt32()+1,Facing.Up));
            }
            throw new InvalidOperationException("Unexpected home-PC map "+map);
        }
        if(_phase=="LeaveHome")
        {
            if(map==Home+"2F")return Input(ToWarp(s,Home+"1F"));
            if(map==Home+"1F")return Input(ToWarp(s,"MAP_LITTLEROOT_TOWN"));
            _phase="FieldMenus";
        }
        if(_phase=="FieldMenus")
        {
            if(_menuStep<12)return new(new(),OpenMenu:true);
            _phase="ToOldale";
        }
        if(_phase=="ToOldale")
        {
            if(map=="MAP_OLDALE_TOWN")_phase="Mart";
            else return Input(_route.Decide(s,trainer));
        }
        if(_phase=="Mart")
        {
            if(_sold)
            {
                if(map!="MAP_OLDALE_TOWN")return Input(ToWarp(s,"MAP_OLDALE_TOWN"));
                _phase="Visit";
            }
            else
            {
                if(map=="MAP_OLDALE_TOWN")return Input(ToWarp(s,"MAP_OLDALE_TOWN_MART"));
                return Input(ToActor(s,"OldaleTown_Mart_EventScript_Clerk"));
            }
        }
        if(_phase=="Visit")
        {
            if(_visitSeen){_visit++;_visitSeen=false;}
            if(_visit==Visits.Length)
            {
                if(map!="MAP_OLDALE_TOWN")return Input(ToWarp(s,"MAP_OLDALE_TOWN"));
                _phase="Rival";
            }
            else
            {
                var target=Visits[_visit];
                if(map!=target.Map)
                    return Input(ToWarp(s,map=="MAP_OLDALE_TOWN"?target.Map:"MAP_OLDALE_TOWN"));
                return Input(ToActor(s,target.Script));
            }
        }
        if(_phase=="Rival")return Input(_route.Decide(s,trainer));
        return Input(new());
    }
    private OpeningAcceptanceDecision001 DrivePc(TraversalSession s,CampaignMenuSession001 menu)
    {
        (string Page,string? Entry,CampaignMenuCommand001? Command)[] emptyChecks=
        [("BedroomPC","MAILBOX",null),("PcNotice",null,CampaignMenuCommand001.Confirm),
         ("BedroomPC","DECORATION",null),("Decoration","DECORATE",null),("PcNotice",null,CampaignMenuCommand001.Confirm),
         ("Decoration","PUT AWAY",null),("PcNotice",null,CampaignMenuCommand001.Cancel),
         ("Decoration","TOSS",null),("PcNotice",null,CampaignMenuCommand001.Confirm),("Decoration","CANCEL",null)];
        if(_pcEmptyStep008<emptyChecks.Length)
        {
            var step=emptyChecks[_pcEmptyStep008];
            if(menu.Page!=step.Page)throw new InvalidOperationException($"Opening PC check {_pcEmptyStep008}: expected {step.Page}, got {menu.Page}.");
            var command=step.Command??Pick(menu,step.Entry!);
            if(step.Command is not null||command==CampaignMenuCommand001.Confirm)_pcEmptyStep008++;
            return Menu(command);
        }
        _pcWithdrawn=s.GameState.PcItems001.Count(Emerald.Core.ItemId.Potion)==0&&s.GameState.Inventory.Count(Emerald.Core.ItemId.Potion)==1;
        return menu.Page switch
        {
            "BedroomPC"=>Menu(Pick(menu,_pcWithdrawn?"TURN OFF":"ITEM STORAGE")),
            "ItemStorage"=>Menu(_pcWithdrawn?CampaignMenuCommand001.Cancel:Pick(menu,"WITHDRAW")),
            "Withdraw"=>Menu(_pcWithdrawn?CampaignMenuCommand001.Cancel:Pick(menu,"Potion")),
            "Quantity"=>Menu(CampaignMenuCommand001.Confirm),"Confirm"=>Menu(Pick(menu,"YES")),
            "Notice"=>Menu(CampaignMenuCommand001.Confirm),_=>throw new InvalidOperationException("Unexpected source PC menu "+menu.Page)
        };
    }
    private OpeningAcceptanceDecision001 DriveMart(TraversalSession s,CampaignMenuSession001 menu)
    {
        _shopInitialMoney??=s.GameState.Wallet.Money;
        _bought|=_shopInitialMoney>=200&&s.GameState.Wallet.Money==_shopInitialMoney-200;
        _sold|=_bought&&s.GameState.Wallet.Money==_shopInitialMoney-150;
        if(menu.Page=="Notice")return Menu(CampaignMenuCommand001.Confirm);
        if(menu.Page=="Quantity")return Menu(CampaignMenuCommand001.Confirm);
        if(menu.Page=="Confirm")return Menu(Pick(menu,"YES"));
        if(menu.Page=="Mart")return Menu(Pick(menu,_sold?"QUIT":_bought?"SELL":"BUY"));
        if(menu.Page=="Buy")return Menu(_bought?CampaignMenuCommand001.Cancel:Pick(menu,"Potion"));
        if(menu.Page=="Sell")return Menu(_sold?CampaignMenuCommand001.Cancel:Pick(menu,"Potion"));
        throw new InvalidOperationException("Unexpected source Mart menu "+menu.Page);
    }
    private OpeningAcceptanceDecision001 DriveFieldMenus(CampaignMenuSession001 m)
    {
        var steps=new (string Page,CampaignMenuCommand001? Command,string? Entry)[]
        {
            ("Pause",null,"POKéMON"),("Party",CampaignMenuCommand001.Confirm,null),("PartyAction",null,"SUMMARY"),
            ("Summary",CampaignMenuCommand001.Right,null),("Summary",CampaignMenuCommand001.Right,null),("Summary",CampaignMenuCommand001.Cancel,null),
            ("Party",CampaignMenuCommand001.Cancel,null),("Pause",null,"BAG"),("Bag",CampaignMenuCommand001.Right,null),
            ("Bag",CampaignMenuCommand001.Left,null),("Bag",CampaignMenuCommand001.Cancel,null),("Pause",CampaignMenuCommand001.Cancel,null)
        };
        var step=steps[_menuStep];
        if(m.Page!=step.Page)throw new InvalidOperationException($"Field menu acceptance expected {step.Page}, got {m.Page} at {_menuStep}.");
        var command=step.Command??Pick(m,step.Entry!);
        if(step.Command is not null||command==CampaignMenuCommand001.Confirm)_menuStep++;
        return Menu(command);
    }
    public static StoryReplayDecision ApproachOldaleNurse005(TraversalSession session)
    {
        var position = session.Snapshot;
        return position.Map switch
        {
            "MAP_ROUTE103" => new(position is { X: 10, Y: 21 }
                ? Facing.Down : StoryReplay066.Toward(session, 10, 21)),
            "MAP_OLDALE_TOWN" => ToWarp(session, "MAP_OLDALE_TOWN_POKEMON_CENTER_1F"),
            "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" => ToActor(session, "OldaleTown_PokemonCenter_1F_EventScript_Nurse"),
            _ => throw new NotSupportedException("The nurse probe starts from the Route 103 checkpoint.")
        };
    }
    public static StoryReplayDecision ApproachMaintenance005(TraversalSession session)
        =>session.Snapshot.Map=="MAP_OLDALE_TOWN_POKEMON_CENTER_1F"
            ?ToActor(session,PokemonCenterMaintenance001.EventId):ApproachOldaleNurse005(session);
    public static StoryReplayDecision ApproachOldalePc005(TraversalSession session)
    {
        if(session.Snapshot.Map!="MAP_OLDALE_TOWN_POKEMON_CENTER_1F")return ApproachOldaleNurse005(session);
        var pc=session.Catalogue.Find(session.Snapshot.Map)!.Cells.Single(cell=>cell.Behavior==SourcePcUi005.PcBehavior);
        return At(session,pc.X,pc.Y+1,Facing.Up);
    }
    public static StoryReplayDecision ApproachOldaleRegionMap008(TraversalSession session)
    {
        if(session.Snapshot.Map!="MAP_OLDALE_TOWN_POKEMON_CENTER_1F")return ApproachOldaleNurse005(session);
        var map=session.Catalogue.Find(session.Snapshot.Map)!;
        var wall=map.Cells.Where(cell=>cell.Behavior==0x85).OrderBy(cell=>cell.X).First();
        return At(session,wall.X,wall.Y+1,Facing.Up);
    }

    public static StoryReplayDecision ApproachOldaleMart005(TraversalSession session) => session.Snapshot.Map switch
    {
        "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" => ToWarp(session,"MAP_OLDALE_TOWN"),
        "MAP_OLDALE_TOWN" => ToWarp(session,"MAP_OLDALE_TOWN_MART"),
        "MAP_OLDALE_TOWN_MART" => ToActor(session,"OldaleTown_Mart_EventScript_Clerk"),
        _ => throw new InvalidOperationException("The commerce proof must begin in Oldale.")
    };

    internal static StoryReplayDecision ToWarp(TraversalSession s,string destination)
    {
        var warp=s.Catalogue.Find(s.Snapshot.Map)!.Warps.First(w=>w.DestinationMap==destination);
        return new(StoryReplay066.Toward(s,warp.X,warp.Y));
    }
    internal static StoryReplayDecision At(TraversalSession s,int x,int y,Facing facing)
    {
        if(s.Snapshot.X!=x||s.Snapshot.Y!=y)return new(StoryReplay066.Toward(s,x,y));
        return s.Snapshot.Facing==facing?new(Interact:true):new(facing);
    }
    internal static StoryReplayDecision ToActor(TraversalSession s,string script)
    {
        var map=s.Catalogue.Find(s.Snapshot.Map)!;
        var definition=script==PokemonCenterMaintenance001.EventId?map.Objects.Single(o=>o.LocalId==PokemonCenterMaintenance001.LocalId):
            map.Objects.Single(o=>ActorScript(o)==script);
        // Source entry callbacks and previous scripts can move the object far
        // from its map template. Propose controls against its live position.
        var actor=s.Actors.Single(a=>a.LocalId==definition.LocalId&&!a.IsInvisible);
        foreach(var facing in new[]{Facing.Up,Facing.Down,Facing.Left,Facing.Right})
        {
            int dx=facing==Facing.Left?-1:facing==Facing.Right?1:0,dy=facing==Facing.Up?-1:facing==Facing.Down?1:0;
            for(int distance=1;distance<=2;distance++)
            {
                int x=actor.X-dx*distance,y=actor.Y-dy*distance;
                if(distance==2&&s.EffectiveCell(actor.X-dx,actor.Y-dy)?.Behavior!=0x80)continue;
                if(s.EffectiveCell(x,y) is not{Collision:0}||s.Actors.Any(a=>a.X==x&&a.Y==y))continue;
                try{return At(s,x,y,facing);}catch(InvalidOperationException){}
            }
        }
        throw new InvalidOperationException("No ordinary approach to "+script);
    }
    private static string? ActorScript(WorldObject actor)
    {using var json=JsonDocument.Parse(actor.RawJson);return json.RootElement.GetProperty("script").GetString();}
}
