using Godot;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using File = System.IO.File;

public partial class TraversalHost : Control
{
    private static Label Text(string text, int size = 16)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", new Color("dcebe4"));
        return l;
    }

    private void BuildUi()
    {
        var bg = new ColorRect { Color = new Color("101e23"), MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 24);
        AddChild(margin);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);
        root.AddChild(Text("POKÉMON ESMERALDA · EDICIÓN DEFINITIVA", 26));
        root.AddChild(Text("Overworld 049 · recorrido lógico C# · Villa Raíz ↔ Ruta 101 ↔ Pueblo Escaso", 17));
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 24);
        root.AddChild(body);
        var visual = new VBoxContainer();
        body.AddChild(visual);
        BuildWorldViewport();
        _picture = new TextureRect { CustomMinimumSize = new Vector2(720, 480), Texture = _viewport.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Nearest };
        visual.AddChild(_picture);
        _picture.GuiInput += Inspect;
        _dialoguePanel = new PanelContainer { Position = new Vector2(12, 306), Size = new Vector2(696, 162), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _picture.AddChild(_dialoguePanel);
        var dialogueStyle = new StyleBoxFlat { BgColor = new Color("f8f8e8"), BorderColor = new Color("526578"), BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4, BorderWidthBottom = 4, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8 };
        _dialoguePanel.AddThemeStyleboxOverride("panel", dialogueStyle);
        var dialogueBox = new VBoxContainer();
        _dialoguePanel.AddChild(dialogueBox);
        _dialogueSpeaker = Text("", 14);
        _dialogueText = Text("", 17);
        _dialogueHint = Text("", 13);
        foreach (var label in new[] { _dialogueSpeaker, _dialogueText, _dialogueHint })
        {
            label.AddThemeColorOverride("font_color", new Color("263b50"));
            dialogueBox.AddChild(label);
        }
        visual.AddChild(Text("Flechas / WASD: caminar · F2: visor de mapas 044 · F3: estadísticas 043", 14));
        visual.AddChild(Text("Vista original 240 × 160 a escala 3× · clic: inspeccionar celda visible", 14));
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(390, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddThemeConstantOverride("separation", 10);
        body.AddChild(side);
        _status = Text("");
        side.AddChild(_status);
        _details = Text("");
        side.AddChild(_details);
        side.AddChild(Text("CAPAS DE PRESENTACIÓN", 14));
        foreach (int bgIndex in new[] { 3, 2, 1 })
        {
            int layer = bgIndex;
            var check = new CheckButton { Text = "BG" + layer, ButtonPressed = true, FocusMode = FocusModeEnum.None };
            check.Toggled += v => { foreach (var n in _nodes.Values) n.GetNode<TileMapLayer>("BG" + layer).Visible = v; };
            side.AddChild(check);
        }
        var viewer = new Button { Text = "Abrir visor diagnóstico 044", FocusMode = FocusModeEnum.None };
        viewer.Pressed += () => OpenDiagnostic("res://MapHost.tscn");
        side.AddChild(viewer);
        var stats = new Button { Text = "Abrir POC de estadísticas 043", FocusMode = FocusModeEnum.None };
        stats.Pressed += () => OpenDiagnostic("res://Main.tscn");
        side.AddChild(stats);
        _inspect = Text("Selecciona una celda.", 14);
        root.AddChild(_inspect);
        root.AddChild(Text("Z / Enter / Espacio: interactuar o continuar · X / Escape: solicitar cancelación.\nEventos originales 052: niño y carteles. Los servicios narrativos ausentes se diagnostican al completar el paso.\nNPC sin sprite: marcador diagnóstico · Villa Raíz conserva 8 SourceGaps (magenta).", 14));
    }

    private void BuildWorldViewport()
    {
        _viewport = new SubViewport
        {
            Size = new(240, 160),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            RenderTargetClearMode = SubViewport.ClearMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest
        };
        AddChild(_viewport);
        _warpShade = new ColorRect { Size = new(240, 160), Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
        var fade = new CanvasLayer { Layer = 90 };
        _viewport.AddChild(fade);
        fade.AddChild(_warpShade);
    }

    private void BuildWorld()
    {
        _actorLayer = new Node2D { Name = "WorldActors", ZIndex = 15, YSortEnabled = true };
        _viewport.AddChild(_actorLayer);
        foreach (var pair in _placements)
        {
            if (!_maps.TryGetValue(pair.Key, out var map))
                continue;
            if (!ResourceLoader.Exists($"res://Imported/{map.Name}/{map.Name}.tscn") || !ResourceLoader.Exists(MapResourceBuilder.AtlasTexturePath(map)))
            {
                GD.Print($"MAP_PRESENTATION_UNAVAILABLE {map.Name}; warps will reject before commit");
                continue;
            }
            var node = GD.Load<PackedScene>($"res://Imported/{map.Name}/{map.Name}.tscn").Instantiate<Node2D>();
            node.Position = new(pair.Value.X, pair.Value.Y);
            _viewport.AddChild(node);
            _nodes[pair.Key] = node;
            node.GetNodeOrNull<AmbientMapAnimation>("AmbientAnimation136")?.SetPhysicsProcess(false);
            var gaps = new Node2D { Name = "SourceGapOverlay", ZIndex = 100, Visible = !_normalCampaign };
            node.AddChild(gaps);
            gaps.Draw += () =>
            {
                var gapIds = map.SourceGaps.Select(gap => gap.AtlasIndex).ToHashSet();
                foreach (var cell in map.DrawCells.Where(cell => gapIds.Contains(cell.AtlasIndex)))
                    gaps.DrawRect(new Rect2(cell.X * 8, cell.Y * 8, 8, 8), new Color(1, .1f, .8f, .75f));
            };
            gaps.QueueRedraw();
            foreach (var obj in _session.Catalogue.Find(pair.Key)!.Objects)
            {
                string? asset = obj.GraphicsId switch
                {
                    "OBJ_EVENT_GFX_BOY_2" => "boy2",
                    "OBJ_EVENT_GFX_TWIN" => "twin",
                    "OBJ_EVENT_GFX_YOUNGSTER" => "youngster",
                    "OBJ_EVENT_GFX_BUG_CATCHER" => "bug_catcher",
                    _ => null
                };
                var npc = new Sprite2D { Position = node.Position + new Vector2(obj.X * 16 + 8, obj.Y * 16 + 16), Offset = new Vector2(0, -16), TextureFilter = TextureFilterEnum.Nearest };
                if (asset is not null)
                {
                    npc.Texture = GD.Load<Texture2D>($"res://Actors/{asset}.png");
                    npc.RegionEnabled = true;
                    npc.RegionRect = new Rect2(0, 0, 16, 32);
                }
                else
                {
                    var marker = new Polygon2D { Polygon = [new(-4, -8), new(0, -12), new(4, -8), new(0, -4)], Color = new Color("e8b765") };
                    npc.AddChild(marker);
                }
                _actorLayer.AddChild(npc);
                _npcs[$"{pair.Key}:{obj.LocalId}"] = npc;
            }
        }
        BuildWorldBorders();
        foreach (var package in _nativePackages)
            BuildForgeLayers(package);
        AddWorldAvatar();
        _camera = new Camera2D { Enabled = true, PositionSmoothingEnabled = false };
        _viewport.AddChild(_camera);
    }

    private void AddWorldAvatar()
    {
        _avatar = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://Actors/brendan.png"),
            RegionEnabled = true,
            RegionRect = new(0, 0, 16, 32),
            Offset = new(0, -16),
            TextureFilter = TextureFilterEnum.Nearest
        };
        _actorLayer.AddChild(_avatar);
    }
}
