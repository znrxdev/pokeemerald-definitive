using Godot;
using Emerald.Application;
using Emerald.Core;
using System.Text.Json;
using System.IO;
using Timer = Godot.Timer;
using Environment = System.Environment;

public partial class Main : Control
{
    private readonly PreviewSession _session = new();
    private readonly List<PreviewTransition> _transitions = [];
    private readonly Dictionary<PreviewCommand, Button> _buttons = [];
    private Label _name = null!, _parameters = null!, _identity = null!, _status = null!;
    private TextEdit _snapshot = null!;
    private readonly List<Label> _stats = [];
    private static readonly Color Muted = new("a9bdc1"), Accent = new("79e5b2"), Ink = new("e6f1ed");
    private string? _evidenceDirectory;
    private bool _automated;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            _automated = args.Contains("--poc-replay");
            var destination = args.FirstOrDefault(x => x.StartsWith("--evidence-dir=", StringComparison.Ordinal));
            if (destination is not null) _evidenceDirectory = destination["--evidence-dir=".Length..];
            // El arranque no toma el foco; en uso normal el propietario puede activar la ventana.
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, _automated);
            BuildUi();
            Refresh("Sesión inicializada. Datos cargados desde Emerald.Core.");
            if (_automated) RunUiReplay();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void BuildUi()
    {
        Theme = new Theme { DefaultFontSize = 16 };
        AddThemeColorOverride("font_color", Ink);
        var margin = new MarginContainer(); margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "top", "right", "bottom" })margin.AddThemeConstantOverride("margin_" + side, 26);
        AddChild(margin);
        var root = new VBoxContainer();root.AddThemeConstantOverride("separation", 12);margin.AddChild(root);
        root.AddChild(Text("POKÉMON ESMERALDA", 30, Ink));
        root.AddChild(Text("EDICIÓN DEFINITIVA   /   Primer host Godot .NET", 15, Accent));
        root.AddChild(Text("Vista de estadísticas · Datos auténticos de los iniciales de Hoenn", 16, Muted));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);root.AddChild(body);
        var left = Card();left.CustomMinimumSize = new Vector2(340, 0);body.AddChild(left);
        var details = Stack(left);
        details.AddChild(Text("POKÉMON DE LA SESIÓN", 13, Accent));
        _name = Text("", 34, Ink);details.AddChild(_name);
        _parameters = Text("", 18, Ink);details.AddChild(_parameters);
        details.AddChild(Text("IV: 31 en cada estadística\nEV: 0 en cada estadística", 14, Muted));
        details.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        AddButton(details, "Nivel de vista +1   [Espacio]", PreviewCommand.NextLevel);
        AddButton(details, "Alternar naturaleza   [N]", PreviewCommand.ToggleNature);
        AddButton(details, "Restablecer vista   [R]", PreviewCommand.Reset);

        var right = Card();right.SizeFlagsHorizontal = SizeFlags.ExpandFill;body.AddChild(right);
        var result = Stack(right);
        result.AddChild(Text("RESULTADO DEL DOMINIO C#", 13, Accent));
        var starters = new HBoxContainer();starters.AddThemeConstantOverride("separation", 8);result.AddChild(starters);
        AddButton(starters, "Treecko  [1]", PreviewCommand.SelectTreecko);
        AddButton(starters, "Torchic  [2]", PreviewCommand.SelectTorchic);
        AddButton(starters, "Mudkip  [3]", PreviewCommand.SelectMudkip);
        var grid = new GridContainer { Columns = 3, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);grid.AddThemeConstantOverride("v_separation", 10);result.AddChild(grid);
        foreach (var label in new[] { "PS", "Ataque", "Defensa", "Velocidad", "At. especial", "Def. especial" })
        {
            var box = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
            box.AddThemeStyleboxOverride("panel", Box(new Color("163b39"), 14));grid.AddChild(box);
            var col = new VBoxContainer();box.AddChild(col);col.AddChild(Text(label, 14, Muted));
            var value = Text("", 32, Ink);_stats.Add(value);col.AddChild(value);
        }
        _identity = Text("", 13, Muted);result.AddChild(_identity);

        var diagnostic = Card();root.AddChild(diagnostic);
        var diag = Stack(diagnostic);
        diag.AddChild(Text("Emerald.Core → Emerald.Application → Godot", 14, Accent));
        _status = Text("", 14, Ink);_status.AutowrapMode = TextServer.AutowrapMode.WordSmart;diag.AddChild(_status);
        _snapshot = new TextEdit { Editable = false, CustomMinimumSize = new Vector2(0, 128),
            ScrollFitContentHeight = false, WrapMode = TextEdit.LineWrappingMode.Boundary, FocusMode = FocusModeEnum.None };
        _snapshot.AddThemeFontSizeOverride("font_size", 12);diag.AddChild(_snapshot);
        root.AddChild(Text("POC 043 · Cambia parámetros de vista; no concede progreso ni guarda una partida.\nCombate y campaña quedan fuera de esta prueba de integración.", 13, Muted));
    }

    private static Label Text(string text, int size, Color color)
    {
        var node = new Label { Text = text };node.AddThemeFontSizeOverride("font_size", size);
        node.AddThemeColorOverride("font_color", color);return node;
    }
    private static StyleBoxFlat Box(Color color, int margin)
    {
        var box = new StyleBoxFlat { BgColor = color, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12,
            ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin, ContentMarginBottom = margin };
        return box;
    }
    private static PanelContainer Card()
    {
        var panel = new PanelContainer();panel.AddThemeStyleboxOverride("panel", Box(new Color("10272c"), 16));return panel;
    }
    private static VBoxContainer Stack(Node parent)
    {
        var col = new VBoxContainer();col.AddThemeConstantOverride("separation", 10);parent.AddChild(col);return col;
    }
    private void AddButton(Node parent, string title, PreviewCommand command)
    {
        var button = new Button { Text = title, CustomMinimumSize = new Vector2(0, 42), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
        button.AddThemeFontSizeOverride("font_size", 14);
        button.AddThemeStyleboxOverride("normal", Box(new Color("1d4d46"), 10));
        button.AddThemeStyleboxOverride("hover", Box(new Color("286b5a"), 10));
        button.AddThemeStyleboxOverride("pressed", Box(new Color("327b65"), 10));
        button.Pressed += () => Apply(command);parent.AddChild(button);_buttons.Add(command, button);
    }
    private void Apply(PreviewCommand command)
    {
        try
        {
            var transition = _session.Execute(command);_transitions.Add(transition);
            GD.Print("POC_TRANSITION " + JsonSerializer.Serialize(transition));
            Refresh(transition.Success ? $"{command}: revisión {transition.Before.Revision} → {transition.After.Revision}" : transition.Error!);
        }
        catch (Exception ex) { Fail(ex); }
    }
    private void Refresh(string message)
    {
        var s = _session.Snapshot();_name.Text = s.Name;
        _parameters.Text = $"Nivel {s.Level} · {s.PrimaryType}\nNaturaleza: {s.Nature}";
        var values = new[] { s.Stats.Hp, s.Stats.Attack, s.Stats.Defense, s.Stats.Speed, s.Stats.SpecialAttack, s.Stats.SpecialDefense };
        for (int i = 0; i < values.Length; i++) _stats[i].Text = values[i].ToString();
        _identity.Text = $"Species ID {s.SpeciesId} · EXP de nivel {s.Experience} · {s.GrowthRate}";
        _status.Text = message;_snapshot.Text = _session.SnapshotJson();
    }
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)return;
        if (key.Keycode == Key.F1) { GetTree().ChangeSceneToFile("res://MapHost.tscn");GetViewport().SetInputAsHandled();return; }
        PreviewCommand? command = key.Keycode switch
        {
            Key.Space => PreviewCommand.NextLevel, Key.N => PreviewCommand.ToggleNature, Key.R => PreviewCommand.Reset,
            Key.Key1 => PreviewCommand.SelectTreecko, Key.Key2 => PreviewCommand.SelectTorchic, Key.Key3 => PreviewCommand.SelectMudkip, _ => null
        };
        if (command.HasValue) { Apply(command.Value);GetViewport().SetInputAsHandled(); }
    }

    private async void RunUiReplay()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_evidenceDirectory))throw new InvalidOperationException("Replay requires an evidence directory.");
            Directory.CreateDirectory(_evidenceDirectory);
            await ToSignal(GetTree().CreateTimer(0.6), Timer.SignalName.Timeout);
            var initial = _session.Snapshot();await Capture("00-initial.png");
            foreach (var command in new[] { PreviewCommand.NextLevel, PreviewCommand.ToggleNature, PreviewCommand.SelectTreecko })
            {
                var button = _buttons[command];
                var point = button.GetGlobalRect().GetCenter();
                // La prueba recorre el input y la señal real del botón, sin llamar Apply directamente.
                Input.ParseInputEvent(new InputEventMouseMotion { Position = point, GlobalPosition = point });
                Input.ParseInputEvent(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true });
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Input.ParseInputEvent(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false });
                await ToSignal(GetTree().CreateTimer(0.15), Timer.SignalName.Timeout);
                if (_transitions.Count == 0 || _transitions[^1].Command != command.ToString())throw new InvalidOperationException("GUI button did not process " + command);
                await Capture($"{_transitions.Count:00}-{command}.png");
            }
            var final = _session.Snapshot();
            if (final.Revision != 3 || final.Name != "Treecko")throw new InvalidOperationException("Unexpected GUI replay final state.");
            var result = new { status = "PASS", operation = "starter-stat-preview-v1", rng = "NONE", initial,
                transitions = _transitions, final, inputMethod = "Godot Input.ParseInputEvent mouse events through actual Button.Pressed",
                physicalUserInput = false, displayDriver = DisplayServer.GetName(), engine = Engine.GetVersionInfo()["string"].AsString(),
                runtime = Environment.Version.ToString(), domainAssembly = typeof(PersistentPokemon).Assembly.FullName };
            File.WriteAllText(Path.Combine(_evidenceDirectory, "runtime-result.json"), JsonSerializer.Serialize(result, PreviewSession.JsonOptions));
            GD.Print("POC_REPLAY_PASS " + _evidenceDirectory);GetTree().Quit(0);
        }
        catch (Exception ex) { Fail(ex); }
    }
    private async System.Threading.Tasks.Task Capture(string name)
    {
        if (DisplayServer.GetName() == "headless")return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var error = image.SavePng(Path.Combine(_evidenceDirectory!, name));
        if (error != Error.Ok)throw new IOException("Screenshot failed: " + error);
    }
    private void Fail(Exception ex)
    {
        GD.PushError(ex.ToString());
        if (IsInstanceValid(_status))_status.Text = "Error: " + ex.Message;
        if (_evidenceDirectory is not null)
        {
            Directory.CreateDirectory(_evidenceDirectory);
            File.WriteAllText(Path.Combine(_evidenceDirectory, "runtime-error.txt"), ex.ToString());
        }
        if (_automated)GetTree().Quit(1);
    }
}
