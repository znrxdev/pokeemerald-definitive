using Godot;
using Emerald.Application;
using System.Text.Json;

public partial class BootHost
{
    private bool _worldFixFrontendCaptured,_worldFixFrontendPending;
    private bool CaptureWorldFixFrontend001()
    {
        if(_worldFixFrontendPending)return true;
        if(_worldFixFrontendCaptured||_session.Snapshot.Phase!=FrontendPhase.Gender||!OS.GetCmdlineUserArgs().Contains("--world-fixes-proof001"))return false;
        _worldFixFrontendCaptured=true;_worldFixFrontendPending=true;CaptureWorldFixFrontendImage001();return true;
    }
    private async void CaptureWorldFixFrontendImage001()
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(_evidence!,"world-fix-frontend-window.png"));
        var drawn=_canvas.Size*_canvas.Scale;
        System.IO.File.WriteAllText(Path.Combine(_evidence!,"frontend-fit.json"),JsonSerializer.Serialize(new{Window=new[]{Size.X,Size.Y},Drawn=new[]{drawn.X,drawn.Y},Position=new[]{_canvas.Position.X,_canvas.Position.Y},AspectPreserved=Math.Abs(drawn.X/drawn.Y-_canvas.Size.X/_canvas.Size.Y)<.001f,UsesMaximumFit=Math.Abs(drawn.X-Size.X)<.01f||Math.Abs(drawn.Y-Size.Y)<.01f},new JsonSerializerOptions{WriteIndented=true}));
        if(OS.GetCmdlineUserArgs().Contains("--world-fixes-resize001"))
        {
            var results=new List<object>();var original=DisplayServer.WindowGetSize();
            foreach(var target in new[]{new Vector2I(980,820),new Vector2I(1600,900)})
            {
                DisplayServer.WindowSetSize(target);
                for(int i=0;i<4;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                Layout();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var resized=GetViewport().GetTexture().GetImage();resized.SavePng(Path.Combine(_evidence!,"frontend-fit-"+target.X+"x"+target.Y+".png"));
                var actual=_canvas.Size*_canvas.Scale;
                bool fit=Math.Abs(actual.X-Size.X)<.01f||Math.Abs(actual.Y-Size.Y)<.01f;
                if(!fit||actual.X>Size.X+.01f||actual.Y>Size.Y+.01f)throw new InvalidOperationException("Resized frontend no longer fits.");
                results.Add(new{Window=new[]{target.X,target.Y},Root=new[]{Size.X,Size.Y},Drawn=new[]{actual.X,actual.Y},MaximumAspectFit=fit});
            }
            DisplayServer.WindowSetSize(original);for(int i=0;i<4;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);Layout();
            System.IO.File.WriteAllText(Path.Combine(_evidence!,"frontend-resize.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
        }
        _worldFixFrontendPending=false;
    }
}
