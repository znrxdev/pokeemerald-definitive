using Godot;
using Emerald.Application;
using Emerald.Content;

public partial class OverworldSessionOwner : Node
{
    private bool _developerAccessInitialized;
    private bool _requestedDeveloperScenarios;
    private bool _requestedPersonalMenu;
    private bool _nativeCampaignResolved;
    private ParkedPersonalSession? _personal;

    // El dominio puede sobrevivir a la sustitución del nodo visual mientras hay una continuación pendiente.
    public TraversalSession? Session { get; set; }
    public PlayerProfile? NewGameProfile { get; set; }
    public GameOptions? Options { get; set; }
    public GameKeyBindings001? Bindings { get; set; }
    public bool RequestedContinue { get; set; }
    public bool DeveloperAccessEnabled { get; private set; }
    public bool DeveloperLauncherFrontend { get; private set; }
    public bool HasParkedPersonalSession => _personal is not null;
    public DeveloperScenario? DeveloperScenario { get; set; }
    public bool RestoreDeveloperScenario { get; set; }
    public bool ScenarioOpenFailed { get; set; }
    internal ForgeLaunch? Forge { get; set; }
    internal InstalledNativeCampaign? NativeCampaign { get; private set; }

    internal void ResolveNativeCampaign()
    {
        if (_nativeCampaignResolved)
            return;
        string installation = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://")
            : Path.GetDirectoryName(OS.GetExecutablePath())!;
        NativeCampaign = InstalledNativeCampaign.OpenIfInstalled(installation);
        _nativeCampaignResolved = true;
    }

    internal static OverworldSessionOwner ForTree(SceneTree tree)
    {
        if (tree.Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner") is { } existing)
            return existing;
        var owner = new OverworldSessionOwner { Name = "OverworldSessionOwner" };
        tree.Root.CallDeferred(Node.MethodName.AddChild, owner);
        return owner;
    }

    public void InitializeDeveloperAccess(bool commandLineOptIn)
    {
        if (_developerAccessInitialized)
            return;
        _developerAccessInitialized = true;
        DeveloperAccessEnabled = commandLineOptIn;
        DeveloperLauncherFrontend = commandLineOptIn;
    }

    public void EnableDeveloperAccess() => DeveloperAccessEnabled = true;
    public void DisableDeveloperAccess() => DeveloperAccessEnabled = false;

    internal void RequestDeveloperScenarios(GameOptions options, GameKeyBindings001 bindings)
    {
        if (!DeveloperAccessEnabled || Session is not { IsCampaign: true } active ||
            active.SaveBlockedReason is not null)
            throw new InvalidOperationException(DeveloperText.FieldBusy);

        if (DeveloperScenario is null)
            _personal = new(active, options, bindings);
        ClearActiveSession();
        _requestedDeveloperScenarios = true;
    }

    internal bool TakeDeveloperScenarioRequest()
    {
        bool request = _requestedDeveloperScenarios;
        _requestedDeveloperScenarios = false;
        return request && DeveloperAccessEnabled;
    }

    internal bool TakePersonalMenuRequest()
    {
        bool request = _requestedPersonalMenu;
        _requestedPersonalMenu = false;
        return request;
    }

    internal bool ReturnToPersonalPlay()
    {
        ClearActiveSession();
        _requestedDeveloperScenarios = false;
        DeveloperLauncherFrontend = false;
        if (_personal is not { } personal)
        {
            _requestedPersonalMenu = true;
            return false;
        }
        _personal = null;
        Session = personal.Session;
        Options = personal.Options;
        Bindings = personal.Bindings;
        return true;
    }

    private void ClearActiveSession()
    {
        Session = null;
        Options = null;
        Bindings = null;
        NewGameProfile = null;
        RequestedContinue = false;
        DeveloperScenario = null;
        RestoreDeveloperScenario = false;
    }

    private sealed record ParkedPersonalSession(TraversalSession Session, GameOptions Options, GameKeyBindings001 Bindings);
}
