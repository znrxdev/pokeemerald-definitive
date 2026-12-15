using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private Label? _developerInspector;
    private Label? _developerNotice;
    private double _developerNoticeSeconds;
    private double _developerInspectorSeconds;

    private void ShowDeveloperSystem() => _developerFieldMenu!.ShowEntries(DeveloperText.System,
    [
        new(DeveloperText.SessionInspector, DeveloperText.SessionInspectorDetails, ShowDeveloperSessionInspector),
        new(DeveloperText.RuntimeOverlay, DeveloperText.RuntimeOverlayDetails, ToggleDeveloperInspector),
        new(DeveloperText.DisableDeveloperMode, DeveloperText.DisableDeveloperDetails, () =>
        {
            DisableDeveloperMode();
            _developerInspector?.Hide();
            _developerCollision?.Hide();
            CloseDeveloperField();
        })
    ], ShowDeveloperTools);

    private void ShowDeveloperSessionInspector()
    {
        var view = _session.Snapshot;
        _developerFieldMenu!.ShowEntries(DeveloperText.SessionInspector,
        [
            new(DeveloperText.SessionType, _developerScenario is null ? DeveloperText.PersonalSession : _developerScenario.Name, null),
            new(DeveloperText.InputOwner, DeveloperInputOwner(), null),
            new(DeveloperText.Tile, $"{view.Map} ({view.X}, {view.Y})", null),
            new(DeveloperText.SaveStatus, _session.SaveBlockedReason ?? DeveloperText.SaveAvailable, null),
            new(DeveloperText.Runtime, DeveloperText.RuntimeStatus(Engine.GetFramesPerSecond()), null),
            new(DeveloperText.CurrentBattle, CurrentBattleSnapshot()?.Phase ?? DeveloperText.None, null),
            new(DeveloperText.BattlePresentation, DeveloperPresentation(), null),
            new(DeveloperText.CurrentEvolution, _session.CurrentEvolution?.Phase.ToString() ?? DeveloperText.None, null)
        ], ShowDeveloperSystem);
    }

    private string DeveloperInputOwner()
    {
        if (_finishing) return DeveloperText.LoadingOwner;
        if (_fieldCodeDialog?.Visible == true || _developerFieldMenu?.AcceptingText == true) return DeveloperText.TextOwner;
        if (_developerFieldMenu?.Visible == true) return DeveloperText.OpenMenuOwner;
        if (_fieldOptions008 is not null) return DeveloperText.OptionsOwner;
        if (_battleVisual003.Busy) return DeveloperText.BattlePresentation;
        if (_session.EvolutionOwnsInput) return DeveloperText.CurrentEvolution;
        if (CurrentBattleSnapshot() is not null) return DeveloperText.CurrentBattle;
        if (_productPause) return DeveloperText.PauseOwner;
        if (_session.WarpSnapshot.InputLocked || _session.Lifecycle?.InputLocked == true) return DeveloperText.LoadingOwner;
        if (_session.Events?.IsActive == true || _session.RecoveryOwnsInput) return DeveloperText.EventState;
        return DeveloperText.RestingFieldOwner;
    }

    private string DeveloperPresentation() => DeveloperText.PlaybackStatus(
        _battleVisual003.Sample.Event?.Kind.ToString(), _battleVisual003.PendingCount, _battleVisual003.WaitingForConfirmation);

    private void ToggleDeveloperInspector()
    {
        _developerInspector ??= CreateDeveloperDiagnosticLabel(bottom: false);
        _developerInspector.Visible = !_developerInspector.Visible;
        _developerInspectorSeconds = 0;
        _developerFieldMenu!.Status(_developerInspector.Visible ? DeveloperText.RuntimeOverlayOn : DeveloperText.RuntimeOverlayOff);
    }

    private Label CreateDeveloperDiagnosticLabel(bool bottom)
    {
        var label = Text("", 16);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.Hide();
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.AddThemeColorOverride("font_shadow_color", new(0, 0, 0, 1));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(label);
        label.SetAnchorsAndOffsetsPreset(bottom ? LayoutPreset.BottomLeft : LayoutPreset.TopLeft);
        label.Position += bottom ? new Vector2(16, -40) : new Vector2(16, 14);
        return label;
    }

    private void UpdateDeveloperDiagnostics(double delta)
    {
        if (_developerNotice?.Visible == true && (_developerNoticeSeconds -= delta) <= 0) _developerNotice.Hide();
        if (_developerInspector is not { Visible: true } inspector) return;
        if (!ShowFieldDeveloperOptions) { inspector.Hide(); return; }
        if ((_developerInspectorSeconds -= delta) > 0) return;
        _developerInspectorSeconds = 0.12;
        inspector.Text = DeveloperText.LiveInspection(DeveloperInputOwner(), CurrentBattleSnapshot()?.Phase,
            DeveloperPresentation(), _session.CurrentEvolution?.Phase.ToString());
    }

    private bool RecoverPersonalPlayAfterScenarioFailure(Exception error)
    {
        if (_developerScenario is null || _overworldOwner is not { HasParkedPersonalSession: true } owner)
            return false;

        GD.PushWarning(DeveloperText.ScenarioOpenFailed + " " + error.Message);
        if (!owner.ReturnToPersonalPlay())
            return false;

        _ready = false;
        owner.ScenarioOpenFailed = true;
        ChangeDeveloperHost("res://TraversalHost.tscn");
        return true;
    }

    private void ShowScenarioRecoveryNotice()
    {
        if (_overworldOwner is not { ScenarioOpenFailed: true } owner) return;
        owner.ScenarioOpenFailed = false;
        _developerNotice ??= CreateDeveloperDiagnosticLabel(bottom: true);
        _developerNotice.Text = DeveloperText.ScenarioOpenFailed;
        _developerNoticeSeconds = 7;
        _developerNotice.Show();
    }
}
