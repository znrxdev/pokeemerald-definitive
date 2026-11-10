using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private readonly Dictionary<string,Texture2D> _shopArt005=[];

    private Texture2D ShopArt005(string name)
    {
        if (!_shopArt005.TryGetValue(name,out var texture))
            _shopArt005[name]=texture=GD.Load<Texture2D>("res://ShopOriginal005/"+name+".png")
                ??throw new InvalidDataException("Missing Expansion shop texture: "+name);
        return texture;
    }

    private bool DrawSourceCommerce005(CampaignMenuView001 view)
    {
        if(view.Page=="Sprays")
        {
            int top=64-(view.Entries.Count-2)*16;
            _source.Window(this,new(144,top,80,view.Entries.Count*16),WindowFrame);
            for(int index=0;index<view.Entries.Count;index++)
                SourceText(view.Entries[index],152,top+1+index*16,"narrow",standard:true);
            SourceCursor(144,top+1+view.Selection*16,true);
            return true;
        }
        if (view.Commerce is not { } commerce) return false;
        switch (commerce.List)
        {
            case "Mart":
                if (view.Page=="Mart")
                {
                    _source.Window(this,new(16,8,40,48),WindowFrame);
                    for (int i=0;i<view.Entries.Count;i++) SourceText(view.Entries[i],24,9+i*16,standard:true);
                    SourceCursor(16,9+view.Selection*16,true);
                }
                _source.Window(this,new(16,120,216,32),WindowFrame);
                SourceText(commerce.Message??"How may I serve you?",16,121,standard:true);
                return true;
            case "Buy":
                DrawShopBuy005(view,commerce);
                return true;
            case "Sell":
            case "Deposit":
                if (view.Page==commerce.List) return false;
                int selection=Math.Min(commerce.Selection,view.Items.Count);
                int scroll=Math.Clamp(view.BagScroll,Math.Max(0,selection-7),selection);
                bool selling=commerce.List=="Sell";
                DrawSourceBag001(view with {Page=commerce.List,Selection=selection,BagScroll=scroll},
                    selling?null:commerce.Message);
                if (selling)
                {
                    DrawShopMoney005(commerce.Money);
                    if (commerce.Message is { } message)
                    {
                        _source.Window(this,new(16,120,216,32),WindowFrame);
                        SourceText(message,16,121,standard:true);
                    }
                }
                if (view.Page=="Quantity")
                    DrawCommerceQuantity005(commerce.List=="Sell"?new(144,88,80,16):new(192,136,40,16),
                        view.Quantity,commerce.List=="Sell"?commerce.Total:null);
                if (view.Page=="Confirm") DrawCommerceYesNo005(new(168,72,40,32),view.Selection);
                return true;
            case "Withdraw":
            case "TossPc":
                if (view.Page==commerce.List) return false;
                DrawSourcePc005(view with {Page=commerce.List,Selection=Math.Min(commerce.Selection,view.PcItems.Count)},
                    commerce.Message,commerce.Item);
                if (view.Page=="Quantity") DrawCommerceQuantity005(new(64,72,48,16),view.Quantity,null);
                if (view.Page=="Confirm") DrawCommerceYesNo005(new(72,56,40,32),view.Selection);
                return true;
            default:return false;
        }
    }

    private void DrawShopMoney005(uint amount)
    {
        _source.Window(this,new(8,8,80,16),WindowFrame);
        DrawTexture(ShopArt005("money"),new(3,3));
        RightShopText005("¥"+amount,88,9);
    }

    private void DrawShopBuy005(CampaignMenuView001 view,CampaignCommerceView005 commerce)
    {
        DrawTexture(ShopArt005("menu"),Vector2.Zero);
        DrawShopMoney005(commerce.Money);
        for (int i=commerce.Scroll;i<=commerce.Stock.Count && i<commerce.Scroll+8;i++)
        {
            int y=17+(i-commerce.Scroll)*16;
            if (i==commerce.Stock.Count) SourceText("CANCEL",120,y,"narrow",standard:true);
            else
            {
                var item=commerce.Stock[i];
                SourceText(item.Name,120,y,"narrow",standard:true);
                RightShopText005(item.SoldOut?"SOLD OUT":"¥"+item.Price,232,y,"narrow");
            }
        }
        SourceCursor(112,17+(commerce.Selection-commerce.Scroll)*16,true,gray:view.Page!="Buy");
        int offset=_source.ScrollOffset(_sourceTicks);
        if(commerce.Scroll>0)DrawObjTexture005(_source.Texture("source-scroll-up"),new(172,12-offset));
        if(commerce.Scroll+8<commerce.Stock.Count+1)DrawObjTexture005(_source.Texture("source-scroll-down"),new(172,148+offset));
        var selected=commerce.Item;
        if (selected is not null)
        {
            var icon=ItemIcon001(selected.Item);
            if (icon is not null) DrawTexture(_source.Texture("source-icon-"+icon),new(8,72));
            else if (selected.Item==ItemId.PokeBall) DrawTexture(ShopArt005("poke-ball"),new(8,72));
        }
        else DrawTexture(_source.Texture("source-icon-return_to_field_arrow"),new(8,72));
        SourceText(selected?.Description??"Quit shopping.",3,105,standard:true);
        if (commerce.Message is { } message)
        {
            _source.Window(this,new(16,120,216,32),WindowFrame);
            SourceText(message,16,121,standard:true);
        }
        if (view.Page=="Quantity")
        {
            _source.Window(this,new(8,88,96,16),WindowFrame);
            SourceText("IN BAG: "+commerce.BagCount,8,89,standard:true);
            DrawCommerceQuantity005(new(144,88,80,16),view.Quantity,commerce.Total);
        }
        if (view.Page=="Confirm") DrawCommerceYesNo005(new(168,72,40,32),view.Selection);
    }

    private void DrawCommerceQuantity005(Rect2I area,int quantity,uint? price)
    {
        _source.Window(this,area,WindowFrame);
        string text="×"+quantity.ToString("D3");
        int x=price.HasValue?area.Position.X:area.Position.X+(area.Size.X-_source.Measure(text))/2;
        SourceText(text,x,area.Position.Y+1,standard:true);
        if (price is { } value) RightShopText005("¥"+value,area.End.X,area.Position.Y+1);
    }

    private void DrawCommerceYesNo005(Rect2I area,int selection)
    {
        _source.Window(this,area,WindowFrame);
        SourceText("YES",area.Position.X+8,area.Position.Y+1,standard:true);
        SourceText("NO",area.Position.X+8,area.Position.Y+17,standard:true);
        SourceCursor(area.Position.X,area.Position.Y+1+16*selection,true);
    }

    private void RightShopText005(string text,int edge,int y,string font="normal") =>
        SourceText(text,edge-_source.Measure(text,font),y,font,standard:true);
}
