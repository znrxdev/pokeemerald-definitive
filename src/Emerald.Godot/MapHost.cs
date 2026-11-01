using Godot;
using Emerald.MapImport;
using System.Text.Json;
using System.IO;

public partial class MapHost : Control
{
    private ImportedMap _map = null!;
    private Node2D _mapNode = null!;
    private SubViewport _viewport = null!;
    private TextureRect _picture = null!;
    private Label _title = null!, _status = null!, _details = null!;
    private readonly Dictionary<string,Button> _buttons = [];
    private readonly Dictionary<int,CheckButton> _layerChecks = [];
    private readonly List<object> _actions = [];
    private bool _replay;
    private string? _evidence;
    public override void _Ready()
    {
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            if (args.Contains("--poc-replay")) { GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://Main.tscn");return; }
            if (args.Contains("--build-map-resources"))
            {
                MapResourceBuilder.Build("LittlerootTown");MapResourceBuilder.Build("Route101");GetTree().Quit();return;
            }
            _replay = args.Contains("--map-replay");DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus,_replay);
            _evidence = args.FirstOrDefault(x => x.StartsWith("--evidence-dir=",StringComparison.Ordinal))?["--evidence-dir=".Length..];
            BuildUi();LoadMap("LittlerootTown");if (_replay)RunReplay();
        }
        catch (Exception ex) { Fail(ex); }
    }
    private static Label Text(string value,int size,Color color)
    {
        var label = new Label {Text=value,AutowrapMode=TextServer.AutowrapMode.WordSmart};label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);return label;
    }
    private void BuildUi()
    {
        var bg = new ColorRect { Color=new Color("09181c"),MouseFilter=MouseFilterEnum.Ignore };bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);AddChild(bg);
        var margin = new MarginContainer();margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);foreach (string edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,24);AddChild(margin);
        var root = new VBoxContainer();root.AddThemeConstantOverride("separation",12);margin.AddChild(root);
        root.AddChild(Text("POKÉMON ESMERALDA · EDICIÓN DEFINITIVA",26,new Color("e2f2e9")));
        root.AddChild(Text("Visor de mapas originales 044 · TileMapLayer · sin movimiento de jugador",15,new Color("93c5b8")));
        var body = new HBoxContainer {SizeFlagsVertical=SizeFlags.ExpandFill};body.AddThemeConstantOverride("separation",22);root.AddChild(body);
        var visual = new VBoxContainer();visual.AddThemeConstantOverride("separation",8);body.AddChild(visual);
        _title=Text("",19,new Color("e2f2e9"));visual.AddChild(_title);
        _viewport = new SubViewport {Size=new Vector2I(320,320),TransparentBg=false,RenderTargetUpdateMode=SubViewport.UpdateMode.Always,CanvasItemDefaultTextureFilter=Viewport.DefaultCanvasItemTextureFilter.Nearest};
        _viewport.RenderTargetClearMode=SubViewport.ClearMode.Always;AddChild(_viewport);
        _picture=new TextureRect {CustomMinimumSize=new Vector2(640,640),Texture=_viewport.GetTexture(),TextureFilter=TextureFilterEnum.Nearest,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale};visual.AddChild(_picture);
        _picture.GuiInput += InspectCell;
        visual.AddChild(Text("Vista 2× · Haz clic en una celda para inspeccionar sus datos",14,new Color("a5beb7")));
        var side = new VBoxContainer {CustomMinimumSize=new Vector2(400,0),SizeFlagsHorizontal=SizeFlags.ExpandFill};side.AddThemeConstantOverride("separation",12);body.AddChild(side);
        AddButton(side,"Villa Raíz","town",() => LoadMap("LittlerootTown"));AddButton(side,"Ruta 101 · prueba de reutilización","route",() => LoadMap("Route101"));
        AddButton(side,"Estadísticas 043 · conservar POC","stats",() => GetTree().ChangeSceneToFile("res://Main.tscn"));
        AddButton(side,"Recorrido 049 · nueva sesión","traversal",() => GetTree().ChangeSceneToFile("res://TraversalHost.tscn"));
        side.AddChild(Text("CAPAS ORIGINALES",14,new Color("7ad9b2")));
        foreach (int layer in new[]{3,2,1})
        {
            var check = new CheckButton {Text=$"BG{layer} · {(layer==3 ? "inferior" : layer==2 ? "medio" : "superior")}",ButtonPressed=true};
            check.Toggled += visible => { if (IsInstanceValid(_mapNode))_mapNode.GetNode<TileMapLayer>("BG"+layer).Visible=visible; };side.AddChild(check);_layerChecks[layer]=check;
        }
        _status=Text("",16,new Color("f0cc91"));side.AddChild(_status);
        _details=Text("",15,new Color("d2e3db"));side.AddChild(_details);
        side.AddChild(Text("Los marcadores magenta señalan referencias de fuente sin gráficos disponibles. No son arte de sustitución.\n\nNPC, carteles, puertas y warps conservan sus metadatos; no ejecutan gameplay.\n\nAnimación: primer frame original estático; secuencias y tiempos importados.",14,new Color("a5beb7")));
        root.AddChild(Text("F1: volver al mapa desde estadísticas · C# histórico preservado · Fuente original, sin Enhanced 036/039",13,new Color("93c5b8")));
    }
    private void AddButton(Node parent,string text,string id,Action action)
    {
        var button=new Button {Text=text,CustomMinimumSize=new Vector2(0,42),FocusMode=FocusModeEnum.None};button.Pressed += () => { action();_actions.Add(new { action=id,map=_map.Name }); };parent.AddChild(button);_buttons[id]=button;
    }
    private void LoadMap(string name)
    {
        _map=MapResourceBuilder.Read(name);
        if (IsInstanceValid(_mapNode)) { _viewport.RemoveChild(_mapNode);_mapNode.QueueFree(); }
        _viewport.Size=new Vector2I(_map.Width*16,_map.Height*16);
        _mapNode=GD.Load<PackedScene>($"res://Imported/{name}/{name}.tscn").Instantiate<Node2D>();_viewport.AddChild(_mapNode);
        foreach (var pair in _layerChecks)_mapNode.GetNode<TileMapLayer>("BG"+pair.Key).Visible=pair.Value.ButtonPressed;
        var markers=new Node2D {Name="SourceGapOverlay",ZIndex=100};_mapNode.AddChild(markers);markers.Draw += () => DrawGaps(markers);markers.QueueRedraw();
        _title.Text=$"{(name=="LittlerootTown" ? "Villa Raíz" : "Ruta 101")} · {_map.Width} × {_map.Height} · {_map.Cells.Length} celdas";
        _status.Text=_map.SourceGaps.Length==0 ? "Fuente resuelta para este mapa." : $"PARTIAL: {_map.SourceGaps.Length} referencias de tile sin fuente; 2 metatiles afectados.";
        _details.Text=$"{_map.DrawCells.Length} microtiles en 3 capas\n{_map.Atlas.Length} combinaciones tile/paleta\n{_map.Header.GetProperty("object_events").GetArrayLength()} objetos · {_map.Header.GetProperty("warp_events").GetArrayLength()} warps\n{_map.Header.GetProperty("connections").GetArrayLength()} conexiones\n\nSelecciona una celda.";
        GD.Print($"MAP_LOADED {name} cells={_map.Cells.Length} layers={_mapNode.GetChildren().OfType<TileMapLayer>().Count()} gaps={_map.SourceGaps.Length}");
    }
    private void DrawGaps(CanvasItem target)
    {
        var ids=_map.SourceGaps.Select(g=>g.AtlasIndex).ToHashSet();foreach (var c in _map.DrawCells.Where(c=>ids.Contains(c.AtlasIndex)))
        {
            var rect=new Rect2(c.X*8,c.Y*8,8,8);target.DrawRect(rect,new Color(1,0.1f,0.8f,0.7f));
        }
    }
    private void InspectCell(InputEvent input)
    {
        if (input is not InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} mouse)return;
        int x=(int)(mouse.Position.X/_picture.Size.X*_map.Width),y=(int)(mouse.Position.Y/_picture.Size.Y*_map.Height);
        if (x<0 || x>=_map.Width || y<0 || y>=_map.Height)return;
        var cell=_map.Cells[y*_map.Width+x];var meta=_map.Metatiles.Single(m=>m.Id==cell.MetatileId);
        _details.Text=$"Celda ({x}, {y}) · raw 0x{cell.Raw:X4}\nMetatile {cell.MetatileId}\nColisión {cell.Collision} · Elevación {cell.Elevation}\nBehavior {meta.Behavior} · LayerType {meta.LayerType}\nAtributos 0x{meta.RawAttributes:X4}\n\n{meta.Tileset}";
        _actions.Add(new {action="inspect",map=_map.Name,x,y,cell.MetatileId,cell.Collision,cell.Elevation});
    }
    private async void RunReplay()
    {
        try
        {
            if (_evidence is null)throw new InvalidOperationException("Map replay requires evidence directory.");Directory.CreateDirectory(_evidence);
            await ToSignal(GetTree().CreateTimer(0.5),Godot.Timer.SignalName.Timeout);
            await Capture("LittlerootTown");
            await Click(_layerChecks[1].GetGlobalRect().GetCenter());
            if (_mapNode.GetNode<TileMapLayer>("BG1").Visible)throw new InvalidOperationException("Layer toggle did not hide BG1.");
            await Capture("LittlerootTown-BG1-hidden");await Click(_layerChecks[1].GetGlobalRect().GetCenter());
            await Click(_buttons["route"].GetGlobalRect().GetCenter());
            if (_map.Name!="Route101")throw new InvalidOperationException("Route button did not load map.");await Capture("Route101");
            await Click(_buttons["town"].GetGlobalRect().GetCenter());
            var point=_picture.GetGlobalRect().Position+new Vector2(10*32+16,10*32+16);await Click(point);
            if (!_details.Text.Contains("(10, 10)",StringComparison.Ordinal))throw new InvalidOperationException("Cell inspection did not receive input.");
            await Capture("LittlerootTown-inspected");
            var result=new {status="PASS",scope="Static map viewer; no gameplay",map=_map.Name,cells=_map.Cells.Length,sourceGaps=_map.SourceGaps,actions=_actions,layers=_mapNode.GetChildren().OfType<TileMapLayer>().Select(l=>new {name=l.Name.ToString(),count=l.GetUsedCells().Count}).ToArray(),engine=Engine.GetVersionInfo()["string"].AsString(),runtime=System.Environment.Version.ToString(),physicalUserInput=false,input="Godot Input.ParseInputEvent mouse events through real controls"};
            File.WriteAllText(Path.Combine(_evidence,"runtime-result.json"),JsonSerializer.Serialize(result,MapJson.Options));GD.Print("MAP_REPLAY_PASS "+_evidence);GetTree().Quit();
        }
        catch (Exception ex) { Fail(ex); }
    }
    private async System.Threading.Tasks.Task Click(Vector2 point)
    {
        Input.ParseInputEvent(new InputEventMouseMotion {Position=point,GlobalPosition=point});Input.ParseInputEvent(new InputEventMouseButton {Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true});await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Input.ParseInputEvent(new InputEventMouseButton {Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false});await ToSignal(GetTree().CreateTimer(0.2),Godot.Timer.SignalName.Timeout);
    }
    private async System.Threading.Tasks.Task Capture(string name)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var screenshot=GetViewport().GetTexture().GetImage();if (screenshot.SavePng(Path.Combine(_evidence!,name+"-window.png"))!=Error.Ok)throw new IOException("Screenshot failed.");
        // El recorte de mapa se obtiene del viewport que renderiza TileMapLayer, no de un PNG de fondo.
        using var mapImage=_viewport.GetTexture().GetImage();mapImage.SavePng(Path.Combine(_evidence!,name+"-map.png"));
    }
    private void Fail(Exception ex)
    {
        GD.PushError(ex.ToString());if (_evidence is not null) { Directory.CreateDirectory(_evidence);File.WriteAllText(Path.Combine(_evidence,"runtime-error.txt"),ex.ToString()); }GetTree().Quit(1);
    }
}
