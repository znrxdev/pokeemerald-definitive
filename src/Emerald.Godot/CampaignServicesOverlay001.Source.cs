using Godot;
using Emerald.Application;
using Emerald.Core;

public partial class CampaignServicesOverlay001
{
    private SourceMenuArt001 _source=null!;
    private long _sourceTicks;
    private long _bagEpoch001,_partyEpoch001;
    public long SourceRenderTicks001 {get;private set;}
    public long BagRenderTicks001=>SourceRenderTicks001-_bagEpoch001;
    public long PartyRenderTicks001=>SourceRenderTicks001-_partyEpoch001;
    private static readonly string[] PocketNames001=["ITEMS","POKé BALLS","TMs & HMs","BERRIES","KEY ITEMS"];
    private static readonly int[] BagFrames001=[1,3,4,5,2];
    public override void _PhysicsProcess(double delta){if(Visible){_sourceTicks++;TickPcPresentation005();QueueRedraw();}}
    private void SourceText(string text,int x,int y,string font="normal",bool standard=false,bool pocket=false)
    {
        string palette=standard?"StandardMenuPalette":View!.Avatar==PlayerAvatar.May?"Palette-female":"Palette-male";
        int offset=standard?0:16;
        _source.Text(this,text,x,y,font,_source.Color(palette,offset+(standard?2:1)),_source.Color(palette,offset+(pocket?4:3)));
    }
    private void SourceCursor(int x,int y,bool standard=false,bool gray=false)
    {
        string palette=standard?"StandardMenuPalette":View!.Avatar==PlayerAvatar.May?"Palette-female":"Palette-male";
        int offset=standard?0:16;
        _source.Selector(this,x,y,_source.Color(palette,offset+(standard?2:gray?3:1)),_source.Color(palette,offset+(gray?6:3)));
    }
    private static string? ItemIcon001(ItemId id)=>id switch
    {
        ItemId.Potion=>"potion",ItemId.Antidote=>"antidote",ItemId.ParalyzeHeal=>"paralyze_heal",ItemId.Awakening=>"awakening",
        ItemId.PremierBall=>"premier_ball",ItemId.GreatBall=>"great_ball",ItemId.SuperPotion=>"super_potion",
        ItemId.EscapeRope=>"escape_rope",ItemId.Repel=>"repel",ItemId.XSpeed=>"x_speed",
        ItemId.XAttack=>"x_attack",ItemId.XDefense=>"x_defense",ItemId.OrangeMail=>"orange_mail",
        ItemId.MysticWater=>"mystic_water",ItemId.PoisonBarb=>"poison_barb",
        ItemId.WailmerPail=>"wailmer_pail",_=>null
    };
    private bool DrawSourceBag001(CampaignMenuView001 view,string? descriptionOverride=null)
    {
        bool sorting = view.Page == "SortBag";
        bool moving = view.Page == "MoveBag";
        bool notice = view.Page == "BagSortNotice" || view.Page=="Notice" && view.ParentPage=="Bag";
        bool battleContext=view.Page=="BattleBagAction";
        bool context = view.Page == "BagAction" || battleContext || sorting;
        bool planting = view.Page=="BerryPlantBag002";
        if(view.Page is not("Bag"or"GiveBag"or"Deposit"or"Sell") && !planting && !context && !moving && !notice) return false;
        string gender=view.Avatar==PlayerAvatar.May?"female":"male";
        DrawTexture(_source.Texture($"source-bg-{gender}-p{view.Pocket}"),Vector2.Zero);
        DrawObjRegion005(_source.Texture($"source-bag-{gender}-rgba"),new(36,34,64,64),new(0,BagFrames001[view.Pocket]*64,64,64));
        string pocket=PocketNames001[view.Pocket];SourceText(pocket,64-_source.Measure(pocket)/2,9,pocket:true);
        int selection=context||notice?view.BagSelection:view.Selection;
        int start=view.BagScroll;
        for(int row=0;row<8&&start+row<=view.Items.Count;row++)
        {
            int index=start+row,y=17+row*16;
            string name=index==view.Items.Count?"CLOSE BAG":view.Items[index].Name;
            SourceText(name,120,y,"narrow");
            if(index<view.Items.Count)
            {
                if(view.Pocket==4)
                {
                    if(view.RegisteredKeyItem002==view.Items[index].Id)
                        DrawTexture(_source.Texture("source-registered-key-"+gender+"-003"),new(208,y-1));
                }
                else
                {
                    string quantity="×"+view.Items[index].Quantity.ToString().PadLeft(3,'\uE077');
                    SourceText(quantity,231-_source.Measure(quantity,"narrow"),y,"narrow");
                }
            }
            if (moving ? index == view.BagMoveFrom : index == selection) SourceCursor(112,y,gray:context||moving);
        }
        string description="Return to\nthe "+(view.Page=="Sell"?"shop.":view.Page=="Deposit"?"PC.":view.Page=="GiveBag"?"party.":"field.");
        int described = view.BagMoveFrom ?? selection;
        if(described<view.Items.Count)
        {
            var item=view.Items[described];
            description = moving ? "Move the\n" + item.Name + "\nwhere?"
                : sorting ? "Sort items how?"
                : context ? item.Name+"\nis selected." : item.Description;
            if(SourceBerryItemCatalog002.TryGet(item.Id,out var berry))
            {
                int columns=SourceBerryItemCatalog002.AtlasColumns;
                DrawObjRegion005(_source.Texture("source-berry-icons-002"),new(8,72,32,32),
                    new(berry.AtlasIndex%columns*32,berry.AtlasIndex/columns*32,32,32));
            }
            else if(ItemIcon001(item.Id) is{} icon)DrawObjTexture005(_source.Texture("source-icon-"+icon),new(8,72));
            else if(item.Id==ItemId.PokeBall)DrawObjTexture005(ShopArt005("poke-ball"),new(8,72));
        }
        else DrawObjTexture005(_source.Texture("source-icon-return_to_field_arrow"),new(8,72));
        SourceText(descriptionOverride??description,3,105);
        int offset=_source.ScrollOffset(_sourceTicks-_bagEpoch001);
        if (!moving && !sorting && !planting)
        {
            DrawObjTexture005(_source.Texture("source-scroll-left"),new(20-offset,8));
            DrawObjTexture005(_source.Texture("source-scroll-right"),new(92+offset,8));
        }
        if(start>0)DrawObjTexture005(_source.Texture("source-scroll-up"),new(164,4-offset));
        if(start+8<view.Items.Count+1)DrawObjTexture005(_source.Texture("source-scroll-down"),new(164,140+offset));
        if(context)
        {
            int columns = battleContext || view.Entries.Count == 2 ? 1 : 2;
            int left = columns == 1 ? 176 : 120;
            int height = battleContext ? 16*view.Entries.Count : 32;
            int top = 152-height;
            _source.Window(this,new(left,top,columns*56,height),WindowFrame);
            for(int i=0;i<view.Entries.Count;i++)
                SourceText(view.Entries[i],left+8+i%columns*56,top+1+i/columns*16,"narrow",standard:true);
            SourceCursor(left+view.Selection%columns*56,top+1+view.Selection/columns*16,true);
        }
        if (moving)
        {
            var line = _source.Texture("source-bag-swap-line");
            for (int i = 0; i < 8; i++)
                DrawTextureRectRegion(line, new(112+i*16-(i==7?8:0),9+(selection-start)*16,16,16),
                    new(0,i==0?0:16,16,16));
        }
        if (notice)
        {
            _source.Window(this, new(8,120,224,32), WindowFrame);
            SourceText(view.Details[0], 8, 121, standard:true);
        }
        return true;
    }
    private static string IconSpecies001(SpeciesId id)=>id switch
    {
        SpeciesId.Treecko=>"treecko",SpeciesId.Torchic=>"torchic",SpeciesId.Mudkip=>"mudkip",_=>throw new NotSupportedException("Party icon not imported from source: "+id)
    };
    private Texture2D PartyIcon006(SpeciesId species) => species is SpeciesId.Treecko or SpeciesId.Torchic or SpeciesId.Mudkip
        ? _source.Texture(IconSpecies001(species)+"-icon-source")
        : NicknameTexture005("icon-"+(int)species);
    private void PartyText001(string text,int x,int y,string font="small",int foreground=51,int shadow=50)
        =>_source.Text(this,text,x,y,font,_source.Color("Party",foreground),_source.Color("Party",shadow));
    private bool DrawSourceParty001(CampaignMenuView001 view)
    {
        if (!IsSourcePartyPage001(view.Page)) return false;
        DrawTexture(_source.Texture("party-background"),Vector2.Zero);
        bool picking=view.Page is "Party"or"Swap"or"ItemTarget"or"GiveTarget"or"MoveHeld"or"MailboxGive002";
        int selected=view.PartySelection;
        for(int slot=0;slot<6;slot++)
        {
            var mon=view.Party.SingleOrDefault(p=>p.Slot==slot);
            bool main=slot==0,chosen=selected==slot;
            int left=main?8:96,top=main?24:8+(slot-1)*24;
            if(mon is null)
            {if(!main)DrawTexture(_source.Texture("party-wide-empty"),new(left,top));continue;}
            string variant=mon.Fainted?chosen?"fainted-selected":"fainted":chosen?"selected":"normal";
            DrawTexture(_source.Texture("party-"+(main?"main":"wide")+"-"+variant),new(left,top));
            int iconX=main?16:104,iconY=main?40:18+(slot-1)*24;
            var icon=CampaignSourceUi001.PartyIcon(mon.Hp,mon.MaxHp,chosen,slot,_sourceTicks-_partyEpoch001);
            int ballX=main?16:102,ballY=main?34:25+(slot-1)*24;
            DrawTextureRectRegion(_source.Texture("party-pokeball-source"),new(ballX-16,ballY-16,32,32),new(0,chosen?32:0,32,32));
            DrawTextureRectRegion(PartyIcon006(mon.Species),new(iconX-16+icon.X,iconY-16+icon.Y,32,32),new(0,icon.Frame*32,32,32));
            string name=mon.Nickname??SpeciesCatalog.Get(mon.Species).Name;
            string font="small";
            if(_source.Measure(name,font)>50)font="small_narrow";
            if(_source.Measure(name,font)>50)font="small_narrower";
            PartyText001(name,left+(main?24:22),top+(main?11:3),font);
            if(CampaignSourceUi001.StatusIcon(mon.Hp,mon.Status.Condition)<0)
            {
                int levelX=left+(main?32:30),levelY=top+(main?20:12);
                _source.Glyph(this,0x34,levelX,levelY,"small",_source.Color("Party",51),_source.Color("Party",50));
                PartyText001(mon.Level.ToString(),levelX+8,levelY);
            }
            var gender=BattleCardData001.Gender(mon.Personality,SpeciesCatalog.Get(mon.Species).GenderRatio);
            if(gender!=BattleDisplayGender001.Genderless)PartyText001(gender==BattleDisplayGender001.Female?"♀":"♂",left+(main?64:62),top+(main?20:12),foreground:gender==BattleDisplayGender001.Female?75:59,shadow:gender==BattleDisplayGender001.Female?76:60);
            int textY=top+(main?37:12);
            PartyText001(mon.Hp.ToString().PadLeft(3,'\uE077')+"/",left+(main?38:102),textY);
            PartyText001("/"+mon.MaxHp.ToString().PadLeft(3,'\uE077'),left+(main?53:117),textY);
            int hpX=left+(main?24:88),hpY=top+(main?35:10);
            int filled=CampaignSourceUi001.HpPixels(mon.Hp,mon.MaxHp);
            int color=CampaignSourceUi001.HpColor(mon.Hp,mon.MaxHp) switch{0=>57,1=>73,_=>89};
            for(int y=0;y<3;y++)
            {
                DrawRect(new(hpX,hpY+y,48,1),_source.Color("Party",y==0?61:50));
                if(filled>0)DrawRect(new(hpX,hpY+y,filled,1),_source.Color("Party",color+(y==0?1:0)));
            }
            if (mon.HeldItem is { } item)
                DrawTextureRectRegion(_source.Texture("party-held-icons-source"), new(iconX, iconY + 6, 8, 8),
                    new(0, SourceStorageReleaseRules005.IsMail(item) ? 8 : 0, 8, 8));
            int status=CampaignSourceUi001.StatusIcon(mon.Hp,mon.Status.Condition);
            if(status>=0)
            {
                int x=main?50:136,y=main?52:27+(slot-1)*24;
                DrawTextureRectRegion(_source.Texture("party-status-icons-source"),new(x-16,y-4,32,8),new(0,status*8,32,8));
            }
        }
        bool cancel=selected==6;
        DrawTexture(_source.Texture(cancel?"party-cancel-selected":"party-cancel-normal"),new(184,136));
        DrawTextureRectRegion(_source.Texture("party-pokeball-source"),new(182,132,32,32),new(0,cancel?32:0,32,32));
        string cancelText="CANCEL";PartyText001(cancelText,195+(48-_source.Measure(cancelText,"small"))/2,137,"small",cancel?33:17,cancel?34:18);
        if (view.Page is "PartyNotice" or "ReplaceHeldIntro" or "ReplaceHeld" or "MailSend002" or "MailDiscard002")
        {
            _source.Window(this, new(8, 120, 224, 32), WindowFrame);
            SourceText(view.Details[0], 8, 121, standard: true);
            if (view.Page is "ReplaceHeld" or "MailSend002" or "MailDiscard002")
            {
                _source.Window(this, new(168, 72, 40, 32), WindowFrame);
                for (int i = 0; i < view.Entries.Count; i++)
                    SourceText(view.Entries[i], 176, 73 + i * 16, standard: true);
                SourceCursor(168, 73 + view.Selection * 16, true);
            }
            return true;
        }
        bool mailMenu = view.Page == "PartyMail002";
        _source.Window(this,new(8,136,picking?168:mailMenu?144:128,16),WindowFrame);
        string prompt=view.Page switch{"Swap"=>"Move to where?","MoveHeld"=>"Move item to where?","PartyAction"=>"Do what with this \uE053\uE054?","HeldItem"=>"Do what with an item?","PartyMail002"=>"Do what with the MAIL?","ItemTarget"=>"Use on which POKéMON?","GiveTarget" or "MailboxGive002"=>"Give to which POKéMON?",_=>"Choose a POKéMON."};
        SourceText(view.ParentPage=="CaptureParty"&&view.Page=="Party"?"Send which Pokémon to the PC?":prompt,8,137,standard:true);
        if(!picking)
        {
            int height=view.Entries.Count*16;
            bool held = view.Page == "HeldItem";
            int x = held ? 184 : mailMenu ? 168 : 152;
            int y = held ? 88 : 152 - height;
            _source.Window(this, new(x, y, held ? 48 : mailMenu ? 64 : 80, held ? 64 : height), WindowFrame);
            for (int i = 0; i < view.Entries.Count; i++)
                SourceText(view.Entries[i], x + 8, y + 1 + i * 16, standard: true);
            SourceCursor(x, y + 1 + view.Selection * 16, true);
        }
        return true;
    }
}
