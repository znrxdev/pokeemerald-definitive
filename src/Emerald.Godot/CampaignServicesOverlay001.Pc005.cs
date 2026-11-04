using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private readonly Dictionary<string,Texture2D> _storageTextures005=[];
    private readonly Dictionary<int,Texture2D> _storageGroupIcons005=[];
    private readonly Dictionary<(int Species,int Scale),Texture2D> _storageReleaseTextures005=[];
    private readonly Dictionary<(ItemId Item,int Scale),Texture2D> _storageItemAffine005=[];
    private static readonly int[] ItemSwitchArc005 = [0,3,6,8,11,13,14,15,16,15,14,13];
    private void DrawStorageIcon005(StorageView005 model,bool party,int slot,int species,int x,int y,bool held=false)
    {
        var texture=NicknameTexture005("icon-"+species);
        if(model.Release is {} release&&release.FromHand==held&&(held||release.Party==party&&release.Position==slot))
        {
            if(!release.Visible)return;
            if(release.ScaleQ8!=256)
            {
                var key=(species,release.ScaleQ8);
                if(!_storageReleaseTextures005.TryGetValue(key,out var scaled))
                {
                    // Sprite ConvertScaleParam plus native affine OAM sampling.
                    // Keep the original 32x32 footprint; no interpolated HD texture.
                    using var original=texture.GetImage();using var image=Image.CreateEmpty(32,32,false,Image.Format.Rgba8);
                    image.Fill(Colors.Transparent);int inverse=65536/release.ScaleQ8;
                    for(int py=0;py<32;py++)for(int px=0;px<32;px++)
                    {
                        int sx=((px-16)*inverse>>8)+16,sy=((py-16)*inverse>>8)+16;
                        if(sx is >=0 and <32&&sy is >=0 and <32)image.SetPixel(px,py,original.GetPixel(sx,sy));
                    }
                    _storageReleaseTextures005[key]=scaled=ImageTexture.CreateFromImage(image);
                }
                DrawObjTexture005(scaled,new(x,y));return;
            }
        }
        DrawObjRegion005(texture,new(x,y,32,32),new(0,0,32,32));
    }
    private Texture2D StorageTexture005(string name)
    {
        if(!_storageTextures005.TryGetValue(name,out var texture))
            _storageTextures005[name]=texture=GD.Load<Texture2D>("res://StorageOriginal005/"+name+".png")
                ??throw new InvalidDataException("Original storage art is absent: "+name);
        return texture;
    }
    private Texture2D StorageGroupIcon005(int species)
    {
        if(_storageGroupIcons005.TryGetValue(species,out var cached))return cached;
        using var original=NicknameTexture005("icon-"+species).GetImage();
        using var icon=Image.CreateEmpty(32,32,false,Image.Format.Rgba8);
        // MultiMove_Start uses BlendPalettes(..., 8, RGB_WHITE) on the
        // original 5-bit icon palette and keeps index zero transparent.
        static float Blend(float component)
        {
            int value=((Mathf.RoundToInt(component*255)>>3)+31)/2;
            return ((value<<3)|(value>>2))/255f;
        }
        for(int y=0;y<32;y++)
        for(int x=0;x<32;x++)
        {
            Color pixel=original.GetPixel(x,y);
            if(pixel.A>0)pixel=new(Blend(pixel.R),Blend(pixel.G),Blend(pixel.B),pixel.A);
            icon.SetPixel(x,y,pixel);
        }
        return _storageGroupIcons005[species]=ImageTexture.CreateFromImage(icon);
    }
    private bool DrawSourcePc005(CampaignMenuView001 view,string? listMessage=null,CampaignItemDefinition001? actedItem=null)
    {
        if(view.Page is "Storage" or "StorageSummary")return DrawSourceStorage005(view);
        bool list=view.Page is "Withdraw" or "TossPc";
        if(view.Page is not("PCMain" or "StorageMenu" or "PlayerPC" or "BedroomPC" or "ItemStorage" or "PcNotice" or "Decoration")&&!list)return false;
        if(list)
        {
            _source.Window(this,new(128,8,104,144),WindowFrame);
            _source.Window(this,new(8,104,104,48),WindowFrame);
            _source.Window(this,new(8,64,24,24),WindowFrame);
            _source.Window(this,new(8,8,104,16),WindowFrame);
            string title=view.Page=="Withdraw"?"WITHDRAW ITEM":"TOSS ITEM";
            SourceText(title,8+(104-_source.Measure(title))/2,9,standard:true);
            int start=Math.Max(0,Math.Min(view.Selection-4,view.PcItems.Count+1-8));
            for(int row=0;row<8&&start+row<=view.PcItems.Count;row++)
            {
                int index=start+row;string name=index==view.PcItems.Count?"CANCEL":view.PcItems[index].Name;
                string font=_source.Measure(name,"narrow")>74?"small_narrower":"narrow";
                SourceText(name,136,17+row*16,font,standard:true);
                if(index<view.PcItems.Count)
                {
                    string quantity="x"+view.PcItems[index].Quantity;
                    SourceText(quantity,232-_source.Measure(quantity,"narrow"),17+row*16,"narrow",standard:true);
                }
            }
            if(view.Commerce?.PcMoveFrom is { } from)
            {
                if(from>=start&&from<start+8)SourceCursor(128,17+(from-start)*16,true);
                var line=_source.Texture("source-bag-swap-line");
                for(int i=0;i<7;i++)
                    DrawTextureRectRegion(line,new(128+i*16,16+(view.Selection-start)*16,16,16),new(0,i==0?0:16,16,16));
                listMessage=view.Commerce.Message;
                actedItem=view.Commerce.Item;
            }
            else SourceCursor(128,17+(view.Selection-start)*16,true);
            if(view.Selection<view.PcItems.Count||actedItem is not null)
            {
                var selected=actedItem is null ? view.PcItems[view.Selection] :
                    new CampaignMenuItemView001(actedItem.Item,actedItem.Name,0,actedItem.Description);
                SourceText(listMessage??selected.Description,8,105,standard:true);
                if(ItemIcon001(selected.Id) is {} icon)DrawTexture(_source.Texture("source-icon-"+icon),new(8,64));
                else if(selected.Id==ItemId.PokeBall)DrawTexture(ShopArt005("poke-ball"),new(8,64));
            }
            return true;
        }
        string message=view.SourcePcMessage??"";
        bool decoration=view.Page=="Decoration"||view.PcBackgroundSelection008 is not null;
        if(view.Page=="PcNotice"&&!decoration)
        { _source.Window(this,new(8,120,224,32),WindowFrame);SourceText(message,8,121,standard:true);return true; }
        var entries=decoration?SourcePcUi005.DecorationEntries008:view.Entries;
        int selection=view.PcBackgroundSelection008??view.Selection;
        int width=((entries.Select(text=>_source.Measure(text)).DefaultIfEmpty().Max()+8+7)/8)*8;
        width=Math.Clamp(width,72,224);
        _source.Window(this,new(8,8,width,entries.Count*16),WindowFrame);
        for(int i=0;i<entries.Count;i++)SourceText(entries[i],16,9+i*16,standard:true);
        SourceCursor(8,9+selection*16,true);
        _source.Window(this,new(8,120,224,32),WindowFrame);SourceText(message,8,121,standard:true);
        return true;
    }
    private bool DrawSourceStorage005(CampaignMenuView001 view)
    {
        if(view.Storage is not {} model)return false;
        EnsureSummaryArt005();
        if(model.Summary is {} summary)
            return DrawSourceSummary005(view with{Page="Summary",Summary=summary});
        DrawTextureRectRegion(StorageTexture005("scroll"),new(0,0,240,160),new((int)(_sourceTicks/2%16),(int)(_sourceTicks/2%16),240,160));
        if(model.BoxScroll is {} scroll)
        {
            DrawBoxScrollLayer005(model.BoxName,model.Wallpaper,model.FriendsWallpaper,model.BoxMembers,scroll.Offset,model.Held?.Personality);
            DrawBoxScrollLayer005(scroll.Name,scroll.Wallpaper,model.FriendsWallpaper,scroll.Members,scroll.IncomingOffset,model.Held?.Personality);
        }
        else DrawTexture(BoxWallpaper005(model.Wallpaper,model.FriendsWallpaper,model.WallpaperFade),new(80,16));
        DrawTexture(StorageTexture005("interface"),Vector2.Zero);
        DrawTexture(StorageTexture005("close-button"),new(168,0));
        if(!model.PartyVisible)DrawTexture(StorageTexture005("party-button"),new(80,0));
        if (model.BoxScroll is null)
        {
            float shadow = ExpandRgb5(7 + (24 * model.WallpaperFade >> 4)) / 255f;
            _source.Text(this,model.BoxName,160-_source.Measure(model.BoxName)/2,21,"normal",Colors.White,new Color(shadow,shadow,shadow),sprite:true);
        }
        DrawBoxArrows005(model);
        var cursor=PcCursorPosition005??SourcePcVisualRules005.CursorPoint(model.Area,model.Position,model.Held is not null);
        int cursorX=cursor.X,cursorY=cursor.Y;
        if(model.Group is {} cursorGroup){cursorX+=cursorGroup.OffsetX;cursorY+=cursorGroup.OffsetY;}
        if(model.Withdrawal is {} withdrawal)cursorY+=withdrawal.HandOffsetY;
        if((_pcClosingView005??View)?.Storage?.Area=="Box"&&model.Group is null)
            DrawObjTexture005(StorageTexture005("hand-shadow"),new(cursorX-8,cursorY+12));
        if(model.BoxScroll is null) foreach(var row in model.BoxMembers)
        {
            int slot=row.Slot.Position;
            if(model.Held?.Personality==row.Member.Personality)continue;
            int species=(int)row.Member.Pokemon.Species,x=84+slot%6*24,y=28+slot/6*24;
            if(model.Group?.Highlighted.Contains(slot)==true)
                DrawObjTexture005(StorageGroupIcon005(species),new(x,y));
            else DrawStorageIcon005(model,false,slot,species,x,y);
        }
        if(model.Group is {} group)
            foreach(var groupIcon in group.Icons)
                DrawObjTexture005(StorageGroupIcon005((int)groupIcon.Species),
                    new(84+groupIcon.Position%6*24+group.OffsetX,28+groupIcon.Position/6*24+group.OffsetY-group.Lift));
        if(model.PartyVisible)
        {
            // Original party tilemap variants are projected separately from live icons.
            int offset=model.Withdrawal?.PartyOffsetY??0;
            int count=model.Party.Count-PartyMemberInHand005(model);
            DrawTexture(StorageTexture005("party-"+count),new(80,offset));
            foreach(var mon in model.Party)
            {
                int slot=mon.Slot;if(model.Held?.Personality==mon.Personality)continue;
                int x=slot==0?88:136,y=slot==0?48:(slot-1)*24;
                DrawStorageIcon005(model,true,slot,(int)mon.Species,x,y+offset);
            }
        }
        var member=model.Held??model.Selected;
        if(member is not null)
        {
            DrawObjTexture005(StoragePortrait005(member.Pokemon.Species),new(8,16));
            SourceText(member.Nickname??SpeciesCatalog.Get(member.Pokemon.Species).Name,6,88,"narrow",standard:true);
            SourceText("/"+SpeciesCatalog.Get(member.Pokemon.Species).Name,6,103,"small_narrower",standard:true);
            SourceText("\uE034"+member.Pokemon.Level,6,117,"normal",standard:true);
            var hand=model.ItemHand;
            bool reserved=hand is not null&&hand.Party==(model.Area=="Party")&&hand.Slot==model.Position&&
                (hand.Party||hand.Box==model.Box);
            if(!reserved&&member.HeldItem is {} item)SourceText(CampaignItemServices001.Describe(item).Name,6,131,"small_narrower",standard:true);
            if(member.Origin005 is {} origin)DrawObjRegion005(StorageTexture005("markings"),new(24,146,32,8),new(0,origin.Markings*8,32,8));
        }
        int handFrame=model.Group is {} groupCursor?groupCursor.Selecting?2:3:
            model.Held is null&&model.ItemHand is null?(_sourceTicks/31)%2==0?0:1:3;
        if(PcCursorBusy005&&!model.QuickAction&&model.Held is null&&model.ItemHand is null)handFrame=0;
        if(model.ItemMotion?.Kind is StorageItemMotionKind005.Take or StorageItemMotionKind005.Give or StorageItemMotionKind005.Switch)
            handFrame=2;
        DrawSetTransform(new(cursorX,cursorY),0,new(1,cursor.Flipped?-1:1));
        DrawObjRegion005(StorageTexture005(model.QuickAction?"hand":"hand-normal"),new(-16,-16,32,32),new(0,handFrame*32,32,32));
        DrawSetTransform(Vector2.Zero);
        if(model.Held is {} held)DrawStorageIcon005(model,false,0,(int)held.Pokemon.Species,cursorX-16,cursorY,true);
        if(model.ItemMotion is {} motion)DrawStorageItemMotion005(motion,cursorX,cursorY);
        else
        {
            if(model.ItemHand is {} moving)DrawStorageItemSprite005(moving.Item,cursorX+4,cursorY+8,256);
            if(model.Mode=="OPTION_MOVE_ITEMS"&&model.Area is "Box" or "Party"&&
                model.Selected?.HeldItem is {} selectedItem&&
                !(model.ItemHand is {} reservedItem&&reservedItem.Party==(model.Area=="Party")&&
                    reservedItem.Slot==model.Position&&(reservedItem.Party||reservedItem.Box==model.Box)))
                DrawStorageItemSprite005(selectedItem,cursorX+12,cursorY+24,128);
        }
        if(model.Actions.Count>0)
        {
            int height=model.Actions.Count*16,width=104,y=152-height;
            _source.Window(this,new(128,y,width,height),WindowFrame);
            for(int i=0;i<model.Actions.Count;i++)SourceText(model.Actions[i],136,y+1+i*16,standard:true);
            SourceCursor(128,y+1+model.ActionSelection*16,true);
        }
        if(model.BoxOptions is {} boxOptions)DrawStorageBoxOptions005(boxOptions,model.Notice);
        else if(model.Notice is {} notice)
        {_source.Window(this,new(88,136,144,16),WindowFrame);SourceText(notice,88,137,"small_narrower",standard:true);}
        if(model.Markings is {} markings)
        {
            _window.Draw(this,new(176,16,64,112),WindowFrame);
            for(int i=0;i<4;i++)
                DrawTextureRectRegion(StorageTexture005("markings-menu"),new(204,28+i*16,8,8),new((i*2+((markings.Draft>>i)&1))*8,0,8,8));
            DrawTextureRectRegion(StorageTexture005("markings-menu"),new(184,28+markings.Selection*16,8,8),new(64,0,8,8));
            DrawTexture(StorageTexture005("markings-menu-text"),new(192,88));
        }
        if(model.Release is { Phase:"Confirm" } prompt)
            DrawStorageYesNo005(prompt.Yes);
        if (model.ExitPrompt is {} exitPrompt)
        {
            _source.Window(this,new(88,136,144,16),WindowFrame);
            SourceText(SourcePcUi005.StorageMessage005(exitPrompt.ContinueQuestion?"MSG_CONTINUE_BOX":"MSG_EXIT_BOX"),
                88,137,"narrow",standard:true);
            DrawStorageYesNo005(exitPrompt.Yes);
        }
        if(model.ItemHand is { PutInBag:true } itemPrompt)
        {
            _source.Window(this,new(88,136,144,16),WindowFrame);
            SourceText(SourcePcUi005.StorageMessage005("MSG_PUT_IN_BAG"),88,137,"narrow",standard:true);
            DrawStorageYesNo005(itemPrompt.Yes);
        }
        if(model.ItemInfo is {} info) DrawStorageItemInfo005(info);
        return true;
    }

    private static int PartyMemberInHand005(StorageView005 model) =>
        model.Held is {} held&&model.Party.Any(mon=>mon.Personality==held.Personality)?1:0;

    private void DrawStorageItemSprite005(ItemId item,int x,int y,int scale)
    {
        var texture=ItemIcon001(item) is {} icon?_source.Texture("source-icon-"+icon):
            item==ItemId.PokeBall?ShopArt005("poke-ball"):null;
        if(texture is null)return;
        var key = (item,scale);
        if (!_storageItemAffine005.TryGetValue(key,out var affine))
        {
            using var source=texture.GetImage();
            using var output=Image.CreateEmpty(32,32,false,Image.Format.Rgba8);
            output.Fill(Colors.Transparent);
            int inverse=65536/scale;
            int originX=source.GetWidth()/2,originY=source.GetHeight()/2;
            for(int py=0;py<32;py++)for(int px=0;px<32;px++)
            {
                int sx=((px-16)*inverse>>8)+originX,sy=((py-16)*inverse>>8)+originY;
                if(sx>=0&&sx<source.GetWidth()&&sy>=0&&sy<source.GetHeight())
                    output.SetPixel(px,py,source.GetPixel(sx,sy));
            }
            _storageItemAffine005[key]=affine=ImageTexture.CreateFromImage(output);
        }
        DrawObjTexture005(affine,new(x-16,y-16));
    }

    private void DrawStorageItemMotion005(StorageItemMotion005 motion,int x,int y)
    {
        int frame=motion.Frame,dx=(frame*10)>>4,dy=(frame*21)>>4;
        int liftX=(frame*10+15)>>4,liftY=(frame*21+15)>>4;
        switch(motion.Kind)
        {
            case StorageItemMotionKind005.Take:
                DrawStorageItemSprite005(motion.Item,x+12-liftX,y+24-liftY,128+10*frame);
                break;
            case StorageItemMotionKind005.Switch:
            case StorageItemMotionKind005.Give:
                int arc=motion.Incoming.HasValue?ItemSwitchArc005[frame]:0;
                DrawStorageItemSprite005(motion.Item,x+4+dx-arc,y+8+dy,256-10*frame);
                if(motion.Incoming is {} incoming)
                    DrawStorageItemSprite005(incoming,x+12-liftX+arc,y+24-liftY,128+10*frame);
                break;
            case StorageItemMotionKind005.Bag:
                DrawStorageItemSprite005(motion.Item,x+12,y+24,128-5*frame);
                break;
            case StorageItemMotionKind005.PutAway:
                DrawStorageItemSprite005(motion.Item,x+4,y+8,256-5*frame);
                break;
        }
    }

    private void DrawStorageItemInfo005(StorageItemInfo005 info)
    {
        var tiles=StorageTexture005("item-info-frame");
        int edge=info.Columns*8;
        if(edge>0)
        {
            DrawRect(new(0,104,edge,56),Colors.White);
            for(int x=0;x<edge;x+=8)
                DrawTextureRectRegion(tiles,new(x,96,8,8),new(0,0,8,8));
            SourceText(info.Description,edge-164,104,standard:true);
        }
        DrawTextureRectRegion(tiles,new(edge,96,8,8),new(0,8,8,8));
        for(int y=104;y<160;y+=8)
            DrawTextureRectRegion(tiles,new(edge,y,8,8),new(8,0,8,8));
    }

    private void DrawStorageYesNo005(bool yes)
    {
        _source.Window(this,new(192,88,40,32),WindowFrame);
        SourceText("YES",200,89,standard:true);SourceText("NO",200,105,standard:true);
        SourceCursor(192,yes?89:105,true);
    }
}
