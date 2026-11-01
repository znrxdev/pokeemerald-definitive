using Godot;

public partial class InteriorVisualCapture : Node
{
    public async void Run(string[] maps,string output)
    {
        try
        {
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus,true);
            System.IO.Directory.CreateDirectory(output);
            foreach(string name in maps)
            {
                var map=MapResourceBuilder.Read(name);
                var view=new SubViewport{Size=new(map.Width*16,map.Height*16),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                    CanvasItemDefaultTextureFilter=Viewport.DefaultCanvasItemTextureFilter.Nearest,TransparentBg=false};
                AddChild(view);
                var background=new ColorRect{Size=new(map.Width*16,map.Height*16),Color=Colors.Black};view.AddChild(background);
                view.AddChild(GD.Load<PackedScene>($"res://Imported/{name}/{name}.tscn").Instantiate<Node2D>());
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                view.GetTexture().GetImage().SavePng(System.IO.Path.Combine(output,name+"-map.png"));
                view.QueueFree();
                GD.Print("INTERIOR_VISUAL_CAPTURE "+name);
            }
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
