using Godot;
using Emerald.World;
using System.Text.Json;

public partial class TraversalHost
{
    /// <summary>Private visual fixture on the production actor layer. Only
    /// sprite poses change; it is not a campaign event or saved world mutation.</summary>
    private async void RunActorDepthProof001()
    {
        _ready=false;_finishing=true;
        try
        {
            if(!WorldFixProof001||!_normalCampaign)throw new InvalidOperationException("Private normal-load context required.");
            Directory.CreateDirectory(_evidence!);
            string Domain()=>JsonSerializer.Serialize(new{State=_session.CaptureGameSave(),_session.WorldSnapshot,_session.GameState.RandomState});
            string before=Domain();
            var mother=_npcs.Values.First(n=>_campaignActorDefinitions.TryGetValue(n,out var d)&&d.GraphicsId=="OBJ_EVENT_GFX_MOM");
            foreach(var npc in _npcs.Values)npc.Visible=false;
            mother.Visible=_avatar.Visible=true;
            var playerDefinition=_campaignActorDefinitions[_avatar];var momDefinition=_campaignActorDefinitions[mother];
            PoseCampaignActor(_avatar,playerDefinition,Facing.Down,false,0);PoseCampaignActor(mother,momDefinition,Facing.Down,false,0);
            var center=_camera.GetScreenCenterPosition();var rows=new List<object>();
            foreach(bool momInFront in new[]{true,false})
            {
                _avatar.Position=center+new Vector2(0,momInFront?-8:8);
                mother.Position=center+new Vector2(0,momInFront?8:-8);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                string label=momInFront?"mother-in-front":"player-in-front";
                using var image=_viewport.GetTexture().GetImage();image.SavePng(Path.Combine(_evidence!,"depth-"+label+"-view.png"));
                using var screen=GetViewport().GetTexture().GetImage();screen.SavePng(Path.Combine(_evidence!,"depth-"+label+"-window.png"));
                var origin=center-new Vector2(120,80);
                object Sprite(Sprite2D sprite)=>new{TopLeft=new[]{sprite.Position.X-origin.X-8,sprite.Position.Y-origin.Y-32},Texture=_campaignActorDefinitions[sprite].Texture,Width=16,Height=32,Frame=0};
                rows.Add(new{Label=label,Front=momInFront?"mother":"player",Player=Sprite(_avatar),Mother=Sprite(mother),YSort=_actorLayer.YSortEnabled,SameParent=mother.GetParent()==_avatar.GetParent(),EqualZ=mother.ZIndex==_avatar.ZIndex});
            }
            if(before!=Domain())throw new InvalidOperationException("Visual depth fixture changed domain state.");
            System.IO.File.WriteAllText(Path.Combine(_evidence!,"actor-depth.json"),JsonSerializer.Serialize(new{Status="PASS_STRUCTURAL_PIXEL_ORACLE_PENDING",Kind="PRODUCTION_RENDERER_PRIVATE_VISUAL_FIXTURE",DomainUnchanged=true,Rows=rows},new JsonSerializerOptions{WriteIndented=true}));
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }
}
