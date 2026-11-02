using Godot;
using System.Text.Json;
using File=System.IO.File;

/// <summary>Explicit asset gallery; not evidence of a trainer-sendout implementation.</summary>
public partial class HeroArtGallery001 : Control
{
    private string _hero="brendan";private int _backFrame;private SourceBitmapFont066 _font=null!;
    public override void _Ready(){TextureFilter=TextureFilterEnum.Nearest;Size=new(240,160);Scale=new(3,3);Position=(GetViewportRect().Size-new Vector2(720,480))/2;_font=new();}
    public override void _Draw()
    {
        if(_font is null)return;DrawRect(new(0,0,240,160),new Color("d8e8e0"));_font.Draw(this,_hero.ToUpperInvariant()+"   BACK "+(_backFrame+1)+" / 4",8,1);
        var front=GD.Load<Texture2D>($"res://Startup001/{_hero}-front.png");var back=GD.Load<Texture2D>($"res://Startup001/{_hero}-back.png");var walk=GD.Load<Texture2D>($"res://Startup001/{_hero}-walk.png");
        DrawTexture(front,new(20,24));DrawTextureRectRegion(back,new(122,24,64,64),new(0,_backFrame*64,64,64));_font.Draw(this,"ALL9 NATIVE WALK FRAMES",8,91);
        for(int i=0;i<9;i++)DrawTextureRectRegion(walk,new(8+i*18,111,16,32),new(i*16,0,16,32));
        int[] east=[2,7,8];for(int i=0;i<3;i++)DrawTextureRectRegion(walk,new(185+i*18,111,-16,32),new(east[i]*16,0,16,32));
    }
    public async void Run(string output)
    {
        try
        {
            if(Directory.Exists(output))throw new IOException("Preserve gallery output.");Directory.CreateDirectory(output);
            foreach(string hero in new[]{"brendan","may"})for(int frame=0;frame<4;frame++)
            {
                _hero=hero;_backFrame=frame;QueueRedraw();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();using var logical=image.GetRegion(new Rect2I((Vector2I)Position,new(720,480)));logical.Resize(240,160,Image.Interpolation.Nearest);logical.SavePng(Path.Combine(output,$"{hero}-back{frame}.png"));
            }
            File.WriteAllText(Path.Combine(output,"art-result.json"),JsonSerializer.Serialize(new{status="PASS",kind="ASSET_GALLERY_NOT_TRAINER_BATTLE_RUNTIME",heroes=2,backFramesEach=4,sourceWalkFramesEach=9,eastFrames="2/7/8 mirrored; source actor direction mapping",sourceAlphaAndHeadPreservation="Separate independent pixel receipt"}));GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
