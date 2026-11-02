using Godot;
using Emerald.Application;
using Emerald.World;
using Emerald.MapImport;
using System.Text.Json;

public partial class TraversalHost
{
    private Label? _campaignSaveStatus;
    private LineEdit? _campaignNicknameInput;
    private string? _nicknameOwner;
    private SourceActorCatalog? _campaignActors;
    private readonly Dictionary<Sprite2D,SourceActorDefinition> _campaignActorDefinitions=[];
    private readonly Dictionary<Sprite2D,SourceActorAnimationClock> _campaignActorClocks=[];
    private readonly DoorPresenter066 _campaignDoors=new();
    private readonly Dictionary<string,Sprite2D> _campaignEmotes=[];
    private readonly HashSet<SourceMetatileChange> _drawnCampaignMetatiles=[];
    private static readonly string[] CampaignBundles=["source-events.json","interior-events-054.json","movement-events-057.json",
        "new-game-events-065.json","town-transition-events-065.json","mother-events-066.json","clock-events-066.json","story-events-066.json","rescue-events-066.json","lab-start-events-001.json","whiteout-events-067.json","route103-events-001.json","mom-heal-001.json"];
    private static SourceEventBundle[] ReadCampaignBundles()=>CampaignBundles.Select(f=>JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/"+f),EventContentCatalog.JsonOptions)!).ToArray();
    private static EventContentCatalog ReadCampaignContent()
    {
        var bundles=ReadCampaignBundles();
        return new(new(1,bundles.SelectMany(b=>b.Events).GroupBy(e=>e.Id).Select(g=>g.Last()).ToArray(),
            bundles.SelectMany(b=>b.Dialogues).GroupBy(d=>d.Id).Select(g=>g.Last()).ToArray(),bundles[0].MacroSourceSha256),
            movementEnabled:true,trainerBattlesEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
    }
    private static DataDrivenEventProgram ReadCampaignReset()=>ReadCampaignBundles().SelectMany(b=>b.Events).Last(e=>e.Id=="EventScript_ResetAllMapFlags").Program!;
    private static SourceMapScriptDefinition[] ReadCampaignScripts()=>JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(Godot.FileAccess.GetFileAsString("res://Events/lifecycle-066.json"))!.Concat(JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(Godot.FileAccess.GetFileAsString("res://Events/lab-lifecycle-001.json"))!).Concat(JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(Godot.FileAccess.GetFileAsString("res://Events/route103-lifecycle-001.json"))!).ToArray();
    private static SourceDoorCatalog ReadCampaignDoors()=>JsonSerializer.Deserialize<SourceDoorCatalog>(Godot.FileAccess.GetFileAsString("res://Doors066/door-assets.json"))!;
    private void SetupCampaignPresentation()
    {
        if(!_normalCampaign)return;
        foreach(var child in GetChildren())if(child is Control control)control.Visible=false;
        _picture.GetParent().RemoveChild(_picture);AddChild(_picture);_picture.Visible=true;
        void CenterWorld()
        {
            var nativeDisplay=new Vector2(720,480);
            float scale=Math.Min(Size.X/nativeDisplay.X,Size.Y/nativeDisplay.Y);
            _picture.Size=nativeDisplay;_picture.Scale=new(scale,scale);
            _picture.Position=(Size-nativeDisplay*scale)/2;
            if(_campaignSaveStatus is not null)
            {_campaignSaveStatus.Position=new(24,Size.Y-25);_campaignSaveStatus.Size=new(Size.X-48,20);}
        }
        CenterWorld();Resized+=CenterWorld;
        _dialogueSpeaker.Visible=false;
        _campaignSaveStatus=Text($"F5: guardar · F9: cargar · {_productBindings.Start}: menú · {_productBindings.A}: interactuar",15);
        _campaignSaveStatus.Position=new(24,Size.Y-42);AddChild(_campaignSaveStatus);
        _campaignSaveStatus.AutowrapMode=TextServer.AutowrapMode.Off;CenterWorld();
        _campaignActors=new(Godot.FileAccess.GetFileAsString("res://Actors066/catalog.json"));
        BindCampaignActor(_avatar,_campaignActors.Find(_session.PlayerGender==0?"OBJ_EVENT_GFX_BRENDAN_NORMAL":"OBJ_EVENT_GFX_MAY_NORMAL")!);
        SetupProductUi();
        _campaignNicknameInput=new(){Position=new(180,270),Size=new(340,40),MaxLength=12,PlaceholderText="Apodo (Enter confirma, Escape conserva)"};
        _campaignNicknameInput.TextSubmitted+=name=>{if(_session.Events?.Nickname is {} request&&_session.Events.SubmitNickname(request.ExecutionId,string.IsNullOrWhiteSpace(name)?null:name)){_campaignNicknameInput.ReleaseFocus();_campaignNicknameInput.Visible=false;}};
        _picture.AddChild(_campaignNicknameInput);_campaignNicknameInput.Visible=false;
        _clockOverlay=new(){Size=new(240,160),Visible=false};var layer=new CanvasLayer{Layer=101};_viewport.AddChild(layer);layer.AddChild(_clockOverlay);
    }
    private bool HandleCampaignSceneKey(Key code)
    {
        if(_session.Events?.Choice is {} choice)
        {
            if(code is Key.Up or Key.Down or Key.Left or Key.Right)_session.Events.NavigateChoice();
            else if(code is Key.Z or Key.Enter or Key.Space)_session.Events.SelectChoice(choice.ExecutionId,choice.Revision);
            else if(code is Key.X or Key.Escape)_session.Events.SelectChoice(choice.ExecutionId,choice.Revision,false);return true;
        }
        if(_session.Events?.Nickname is {} request)
        {if(code is Key.X or Key.Escape){_session.Events.SubmitNickname(request.ExecutionId,null);_campaignNicknameInput?.ReleaseFocus();}return true;}
        if(_session.Events?.Clock.Snapshot is {} clock)
        {
            if(code is Key.Z or Key.Enter or Key.Space)_session.Events.Clock.Confirm();
            else if(code is Key.Up or Key.Down)_session.Events.Clock.Navigate();
            else if(code is Key.X or Key.Escape)_session.Events.Clock.Cancel();
            return true;
        }
        if(_session.Events?.StarterBattle?.Snapshot is not {} view)return false;
        CampaignBattleCommand? command=code switch{Key.Up or Key.W=>CampaignBattleCommand.Up,Key.Down or Key.S=>CampaignBattleCommand.Down,
            Key.Left or Key.A=>CampaignBattleCommand.Left,Key.Right or Key.D=>CampaignBattleCommand.Right,
            Key.Z or Key.Enter or Key.Space=>CampaignBattleCommand.Confirm,Key.X or Key.Escape=>CampaignBattleCommand.Cancel,_=>null};
        if(command is {} c)_session.Events.SubmitStarterCommand(view.ExecutionId,view.Revision,c);return true;
    }
    private void UpdateCampaignPresentation()
    {
        if(!_normalCampaign)return;
        _campaignSaveStatus!.Visible=_session.Events?.Clock.Snapshot is null&&RawBattle003() is null;
        if(_session.WildFailure is not null)_campaignSaveStatus!.Text="Este contexto de encuentro todavía no está disponible.";
        _avatar.Visible=!_session.IsPlayerHidden;
        if(_session.Events?.Choice is {} choice)
        {_dialoguePanel.Visible=true;_dialogueSpeaker.Text="";_dialogueText.Text=choice.Prompt.Replace("\f","\n");_dialogueHint.Text=(choice.Yes?"> SÍ     NO":"  SÍ   > NO")+"    Z / Enter: aceptar";}
        if(_session.Events?.Nickname is {} nickname)
        {
            _campaignNicknameInput!.Visible=true;
            if(_nicknameOwner!=nickname.ExecutionId){_nicknameOwner=nickname.ExecutionId;_campaignNicknameInput.Text=nickname.Current;_campaignNicknameInput.CallDeferred(Control.MethodName.GrabFocus);}
        }
        else if(_campaignNicknameInput is not null){_campaignNicknameInput.Visible=false;_nicknameOwner=null;}
        var world=_session.Snapshot;
        var moving=_session.Events?.MovementPoses.FirstOrDefault(p=>p.ObjectId=="PLAYER");
        bool playerWalking=moving?.Command.StartsWith("walk",StringComparison.Ordinal)==true||world.Phase is "Walking" or "Transition";
        var playerFacing=moving?.Facing??world.Facing;
        int playerElapsed=_campaignActorClocks[_avatar].Sample(world.Tick,playerFacing,playerWalking,moving is null&&world.Phase=="Idle"&&HeldDirection()==playerFacing);
        PoseCampaignActor(_avatar,_campaignActorDefinitions[_avatar],playerFacing,playerWalking,playerElapsed);
        foreach(var pair in _npcs)
        {
            var map=_session.Catalogue.Maps.FirstOrDefault(m=>pair.Key.StartsWith(m.Id+":",StringComparison.Ordinal));
            var definition=map?.Objects.FirstOrDefault(o=>pair.Key==map.Id+":"+o.LocalId);if(definition is null)continue;
            string symbol=_session.SourceGraphics.GetValueOrDefault(definition.GraphicsId)??definition.GraphicsId;
            if(_campaignActors!.Find(symbol) is not {} asset)continue;
            if(!_campaignActorDefinitions.TryGetValue(pair.Value,out var prior)||prior.GraphicsId!=symbol)BindCampaignActor(pair.Value,asset);
            var actor=_session.Actors.FirstOrDefault(a=>pair.Key==a.Map+":"+a.LocalId);
            if(actor is null)continue;
            var pose=_session.Events?.MovementPoses.FirstOrDefault(p=>p.ObjectId==actor.LocalId);
            bool idle=definition.MovementType.StartsWith("MOVEMENT_TYPE_WALK_IN_PLACE",StringComparison.Ordinal);
            var facing=pose?.Facing??actor.Facing;
            bool walking=pose?.Command.StartsWith("walk",StringComparison.Ordinal)==true||idle;
            int elapsed=_campaignActorClocks[pair.Value].Sample(world.Tick,facing,walking);
            PoseCampaignActor(pair.Value,asset,facing,walking,elapsed);
            if(world.Map=="MAP_INSIDE_OF_TRUCK"&&_session.Truck is {} truck)
            {
                var t=truck.Snapshot;var offset=actor.LocalId=="LOCALID_TRUCK_BOX_TOP"?new Vector2(3-t.CameraX,t.BoxTopY):actor.LocalId=="LOCALID_TRUCK_BOX_BOTTOM_L"?new Vector2(-t.CameraX,t.BoxLeftY):new Vector2(-3-t.CameraX,t.BoxRightY);
                pair.Value.Position=Pixel(new(actor.Map,actor.X,actor.Y))+offset;
            }
        }
        if(world.Map=="MAP_INSIDE_OF_TRUCK"&&_session.Truck is {} sequence)_camera.Offset=new(sequence.Snapshot.CameraX,sequence.Snapshot.CameraY);else _camera.Offset=Vector2.Zero;
        _campaignDoors.Update(_session.Events?.Doors?.Poses??[],_nodes,_maps);
        _clockOverlay?.Present(_session.Events?.Clock.Snapshot,_session.PlayerGender);
        if(_session.Snapshot.Map=="MAP_INSIDE_OF_TRUCK")UpdateTruckDoor();
        _warpShade.Color=new(0,0,0,Math.Max(_session.Events?.SceneDarkness??0,_session.Truck?.Snapshot.Darkness??0));
        foreach(var old in _drawnCampaignMetatiles.Where(m=>!_session.MetatileChanges.Contains(m)).ToArray())
        {
            var m=_maps[old.Position.Map];var node=_nodes[old.Position.Map];
            foreach(var cell in m.DrawCells.Where(c=>c.X/2==old.Position.X&&c.Y/2==old.Position.Y))
            {int flip=(cell.FlipH?(int)TileSetAtlasSource.TransformFlipH:0)|(cell.FlipV?(int)TileSetAtlasSource.TransformFlipV:0);node.GetNode<TileMapLayer>("BG"+cell.Background).SetCell(new(cell.X,cell.Y),0,new(cell.AtlasIndex%32,cell.AtlasIndex/32),flip);}
            _drawnCampaignMetatiles.Remove(old);
        }
        foreach(var change in _session.MetatileChanges)if(_drawnCampaignMetatiles.Add(change))ApplySourceMetatile(change.Position.Map,change.Position.X,change.Position.Y,change.MetatileId);
        var effects=(_session.Events?.Emotes??[]).ToDictionary(e=>$"{e.ExecutionId}:{e.ObjectId}:{e.StartTick}");
        foreach(string key in _campaignEmotes.Keys.Where(k=>!effects.ContainsKey(k)).ToArray()){_campaignEmotes[key].QueueFree();_campaignEmotes.Remove(key);}
        foreach(var pair in effects)
        {
            if(!_campaignEmotes.TryGetValue(pair.Key,out var icon)){icon=new(){Texture=GD.Load<Texture2D>("res://Effects066/exclamation.png"),ZIndex=40,TextureFilter=TextureFilterEnum.Nearest};_viewport.AddChild(icon);_campaignEmotes[pair.Key]=icon;}
            var effect=pair.Value;var actor=effect.ObjectId=="PLAYER"?_avatar:_npcs[effect.Map+":"+effect.ObjectId];
            int height=_campaignActorDefinitions.TryGetValue(actor,out var d)?d.Height:32;icon.Position=actor.Position+new Vector2(0,-height/2f-16+effect.OffsetY);
        }
        UpdateNativeCampaignDialogue();
    }
    private void BindCampaignActor(Sprite2D sprite,SourceActorDefinition definition)
    {
        foreach(var marker in sprite.GetChildren())marker.QueueFree();
        sprite.Texture=GD.Load<Texture2D>(definition.Texture)??throw new InvalidDataException("Original actor texture missing.");sprite.Scale=Vector2.One;sprite.Offset=new(0,-definition.Height/2f);sprite.RegionEnabled=true;sprite.RegionRect=new(0,0,definition.Width,definition.Height);_campaignActorDefinitions[sprite]=definition;
        _campaignActorClocks[sprite]=new();
    }
    private static void PoseCampaignActor(Sprite2D sprite,SourceActorDefinition definition,Facing facing,bool walk,int elapsed)
    {var frame=SourceActorCatalog.Pose(definition,facing,walk,elapsed);sprite.RegionRect=new(frame.Frame*definition.Width,0,definition.Width,definition.Height);sprite.FlipH=frame.FlipH;}
    private void UpdateTruckDoor()
    {
        int state=_session.Truck?.Snapshot.DoorOpen==false?0:1;if(state==_truckDoorState)return;_truckDoorState=state;
        for(int y=1;y<=3;y++)ApplySourceMetatile("MAP_INSIDE_OF_TRUCK",4,y,(state==1?520:525)+(y-1)*8);
    }
    private void ApplySourceMetatile(string mapId,int x,int y,int id)
    {
        var map=_maps[mapId];var node=_nodes[mapId];var meta=map.Metatiles.Single(m=>m.Id==id);
        int unused=meta.LayerType switch{0=>3,1=>1,2=>2,_=>throw new InvalidDataException("Unknown metatile layer")};
        var filler=MapImporter.DecodeTile(meta.LayerType==0?(ushort)0x3014:(ushort)0);
        for(int q=0;q<4;q++)SetTruckTile(node,map,unused,x*2+q%2,y*2+q/2,filler);
        for(int q=0;q<8;q++)SetTruckTile(node,map,MapImporter.BackgroundFor(meta.LayerType,q),x*2+q%2,y*2+q%4/2,meta.Tiles[q]);
    }
    private static void SetTruckTile(Node2D node,ImportedMap map,int bg,int x,int y,TileReference tile)
    {
        var atlas=map.Atlas.Single(a=>a.TileId==tile.TileId&&a.Palette==tile.Palette);
        int transform=(tile.FlipH?(int)TileSetAtlasSource.TransformFlipH:0)|(tile.FlipV?(int)TileSetAtlasSource.TransformFlipV:0);
        node.GetNode<TileMapLayer>("BG"+bg).SetCell(new(x,y),0,new(atlas.Index%32,atlas.Index/32),transform);
    }
}
