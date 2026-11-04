using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay001
{
    private JsonDocument? _boxControlPalettes005;
    private bool _boxArrowsBouncing005;
    private long _boxArrowStarted005;

    private void DrawBoxArrows005(StorageView005 model)
    {
        bool bounce = model.Area == "Title" && model.BoxOptions is null && !model.WallpaperChanging;
        if (bounce && !_boxArrowsBouncing005) _boxArrowStarted005 = _sourceTicks;
        _boxArrowsBouncing005 = bounce;
        int phase = bounce ? (int)((_sourceTicks - _boxArrowStarted005) / 4 % 6) : 0;
        int left = 92 - phase, right = 228 + phase;
        if (model.BoxScroll is { } scroll)
        {
            int frame = Math.Abs(scroll.Offset) / 6;
            bool movesLeft = scroll.IncomingOffset > 0;
            left = BoxArrowScrollX005(92, frame, movesLeft, movesLeft ? 5 : 29);
            right = BoxArrowScrollX005(228, frame, movesLeft, movesLeft ? 29 : 5);
        }
        if (left > 72 && left < 248) DrawObjTexture005(StorageTexture005("scroll-arrow-0"), new(left-4,20));
        if (right > 72 && right < 248) DrawObjTexture005(StorageTexture005("scroll-arrow-1"), new(right-4,20));
    }

    private static int BoxArrowScrollX005(int origin, int frame, bool movesLeft, int reentry)
    {
        int direction = movesLeft ? -6 : 6;
        return frame < reentry ? origin + frame * direction
            : (movesLeft ? 248 : 72) + (frame - reentry) * direction;
    }

    private void DrawBoxScrollLayer005(string name,int wallpaper,WaldaWallpaper005? walda,
        IReadOnlyList<Emerald.Core.StoredPokemon067> members,int offset,uint? held)
    {
        DrawClippedBoxTexture005(BoxWallpaper005(wallpaper,walda),80+offset,16,160,144);
        foreach (var row in members)
        {
            if (row.Member.Personality==held) continue;
            int slot=row.Slot.Position;
            DrawClippedBoxTexture005(NicknameTexture005("icon-"+(int)row.Member.Pokemon.Species),
                84+slot%6*24+offset,28+slot/6*24,32,32,true);
        }
        int width=_source.Measure(name);
        int x=160-width/2+offset;
        _source.Text(this,name,x,21,"normal",Colors.White,new Color(57/255f,57/255f,57/255f),new Rect2(80,16,160,144),sprite:true);
    }

    private void DrawClippedBoxTexture005(Texture2D texture,int x,int y,int width,int height,bool sprite=false)
    {
        int left=Math.Max(80,x),right=Math.Min(240,x+width);
        if(right>left)
        {
            var destination=new Rect2(left,y,right-left,height);var region=new Rect2(left-x,0,right-left,height);
            if(sprite)DrawObjRegion005(texture,destination,region);else DrawTextureRectRegion(texture,destination,region);
        }
    }

    private Color BoxControlColor005(string bank, int index)
    {
        _boxControlPalettes005 ??= JsonDocument.Parse(Godot.FileAccess.GetFileAsString(
            "res://StorageOriginal005/box-control-palettes.json"));
        var rgb = _boxControlPalettes005.RootElement.GetProperty(bank)[index];
        return new(rgb[0].GetInt32()/255f, rgb[1].GetInt32()/255f, rgb[2].GetInt32()/255f);
    }

    private void DrawStorageBoxOptions005(StorageBoxOptions005 view, string? notice)
    {
        if (view.Chooser is { } chooser)
        {
            DrawTexture(StorageTexture005("box-chooser"), new(120,64));
            DrawRect(new(128,72,64,32), BoxControlColor005("Chooser",4));
            Color foreground = BoxControlColor005("Chooser",15);
            Color shadow = BoxControlColor005("Chooser",14);
            _source.Text(this, chooser.Name, 160-_source.Measure(chooser.Name)/2, 73, "normal", foreground, shadow);
            string count = chooser.Occupancy.ToString().PadLeft(2) + "/30";
            _source.Text(this, count, 160-_source.Measure(count)/2, 89, "normal", foreground, shadow);
            int phase = (int)(_sourceTicks/4%6);
            DrawTexture(StorageTexture005("scroll-arrow-0"), new(120-phase,80));
            DrawTexture(StorageTexture005("scroll-arrow-1"), new(192+phase,80));
        }
        else
        {
            int width = (view.Entries.Max(entry=>entry.Length) + 2)*8;
            int x = 232-width, y = 120-view.Entries.Count*16;
            _source.Window(this,new(x,y,width,view.Entries.Count*16),WindowFrame);
            var foreground=BoxControlColor005("Windows",2);
            var shadow=BoxControlColor005("Windows",3);
            for (int row=0; row<view.Entries.Count; row++)
                _source.Text(this,view.Entries[row],x+8,y+1+row*16,"normal",foreground,shadow);
            _source.Selector(this,x,y+1+view.Selection*16,foreground,shadow);
        }
        string message = notice ?? view.Message;
        _source.Window(this,new(88,136,144,16),WindowFrame);
        _source.Text(this,message,88,137,_source.Measure(message)>144?"narrow":"normal",
            BoxControlColor005("Windows",2),BoxControlColor005("Windows",3));
    }
}
