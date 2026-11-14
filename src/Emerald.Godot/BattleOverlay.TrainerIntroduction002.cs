using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private readonly Dictionary<string, Texture2D> _summaryFrames002 = [];
    private readonly Dictionary<ulong, Image> _summaryBackgrounds002 = [];
    private Texture2D? _summaryBar002, _summaryBalls002;

    private void DrawPlayerTrainerBack002(int gender,int centerX,int frame)
    {
        var back=Effect003(gender==0?"player-brendan-back":"player-may-back");
        DrawTextureRectRegion(back,new(centerX-32,48,64,64),new(0,frame*64,64,64));
    }

    private bool DrawTrainerIntroduction002()
    {
        if (Visual003 is not { Event: { } clip } sample ||
            SourceTrainerIntroduction002.For(sample.TrainerSymbol) is not { } source) return false;
        bool entrance = clip.Kind == BattleVisualKind003.TrainerEntrance && clip.Actor == 1;
        bool waiting = clip.Kind == BattleVisualKind003.TrainerPartySummary002 || clip.MessageTag008 == "TrainerChallenge";
        bool leaving = clip.Kind == BattleVisualKind003.TrainerExit;
        bool enemySend = clip is { Kind: BattleVisualKind003.SendOut, Actor: 1 } || clip.MessageTag008 == "TrainerSendOut";
        if (enemySend && sample.PlayerVisible) return false;
        if (!entrance && !waiting && !leaving && !enemySend) return false;
        var centers = entrance ? SourcePartySummary002.TrainerCenters(sample.Tick) : (PlayerX:80,OpponentX:176);
        if (leaving)
        {
            int delta = ((104 << 8) / 35) | 1;
            centers.OpponentX += delta * (sample.Tick + 1) >> 8;
        }
        if (entrance || waiting || leaving)
        {
            string path = source.FrontResource["res://BattleAnimations003/".Length..^4];
            DrawTexture(Effect003(path), new(centers.OpponentX - 32,8));
            _geometry.Add(new { kind="sourceTrainer", player=false, source.Symbol, Frame=0,
                CenterX=centers.OpponentX,CenterY=40,Resource=source.FrontResource });
        }
        string name = sample.PlayerGender == 0 ? "player-brendan-back" : "player-may-back";
        DrawPlayerTrainerBack002(sample.PlayerGender,centers.PlayerX,3);
        _geometry.Add(new { kind="sourceTrainer",player=true,Frame=3,
            CenterX=centers.PlayerX,CenterY=80,Resource="res://BattleAnimations003/"+name+".png" });
        return entrance || waiting || leaving;
    }

    private void DrawPartySummary002()
    {
        if (Visual003?.PartySummary002 is not { } views) return;
        _summaryBar002 ??= GD.Load<Texture2D>("res://TrainerIntroOriginal002/ball_status_bar.png");
        _summaryBalls002 ??= GD.Load<Texture2D>("res://TrainerIntroOriginal002/ball_display.png");
        ulong background = _background.GetInstanceId();
        if (!_summaryBackgrounds002.TryGetValue(background,out var back))
            _summaryBackgrounds002[background] = back = _background.GetImage();
        foreach (var view in views)
        {
            var frame = SourcePartySummary002.At(view);
            _geometry.Add(new { kind="partySummary",view.Player,view.Tick,view.ExitTick,view.Icons,Frame=frame });
            if (frame.Blend == 0) continue;
            string key = $"{background}/{view.Player}/{Math.Min(view.Tick,90)}/{view.ExitTick}/{string.Join(',',view.Icons)}";
            if (!_summaryFrames002.TryGetValue(key,out var texture))
            {
                using var canvas = Image.CreateEmpty(240,112,false,Image.Format.Rgba8);
                canvas.Fill(Colors.Transparent);
                using var bar = _summaryBar002.GetImage();
                using var ball = _summaryBalls002.GetImage();
                void Blit(Image source, int sx, int width, int x, int y, bool flip)
                {
                    for (int py=0;py<8;py++)
                    for (int px=0;px<width;px++)
                    {
                        int dx=x+px,dy=y+py;
                        if (dx is <0 or >=240 || dy is <0 or >=112) continue;
                        var color=source.GetPixel(sx+(flip?width-1-px:px),py);
                        if (color.A==0) continue;
                        if (frame.Blend<16)
                        {
                            var behind=back.GetPixel(dx,dy);
                            static float Mix(float foreground,float behind,int alpha)
                            {
                                int value=Math.Min(31,(((Mathf.RoundToInt(foreground*255)>>3)*alpha)+
                                    ((Mathf.RoundToInt(behind*255)>>3)*(16-alpha)))>>4);
                                return ((value<<3)|(value>>2))/255f;
                            }
                            color=new(Mix(color.R,behind.R,frame.Blend),Mix(color.G,behind.G,frame.Blend),
                                Mix(color.B,behind.B,frame.Blend),1);
                        }
                        canvas.SetPixel(dx,dy,color);
                    }
                }
                int[] tiles=frame.Exiting?[0,1,2,2,2,3]:[0,1,2,3];
                for(int i=0;i<tiles.Length;i++)
                    Blit(bar,tiles[i]*32,32,view.Player?frame.BarX+32*i:frame.BarX+64-32*i,frame.BarY,!view.Player);
                foreach(var point in frame.Balls)
                    if(point.Visible)Blit(ball,point.Tile*8,8,point.X-4,point.Y-4,false);
                _summaryFrames002[key]=texture=ImageTexture.CreateFromImage(canvas);
            }
            base.DrawTexture(texture,Vector2.Zero);
        }
    }

    private void ClearTrainerSummary002()
    {
        foreach(var frame in _summaryFrames002.Values) frame.Dispose();
        foreach(var image in _summaryBackgrounds002.Values) image.Dispose();
        _summaryFrames002.Clear();
        _summaryBackgrounds002.Clear();
    }
}
