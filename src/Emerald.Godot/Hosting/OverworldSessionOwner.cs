using Godot;
using Emerald.Application;
using Emerald.Content;
using ResourceFile = Godot.FileAccess;

public partial class OverworldSessionOwner : Node
{
    private bool _developerAccessInitialized;
    private bool _requestedDeveloperScenarios;
    private bool _requestedPersonalMenu;
    private bool _nativeCampaignResolved;
    private ParkedPersonalSession? _personal;

    // El dominio puede sobrevivir a la sustitución del nodo visual mientras hay una continuación pendiente.
    public TraversalSession? Session { get; private set; }
    public PlayerProfile? NewGameProfile { get; set; }
    public GameOptions? Options { get; set; }
    public GameKeyBindings? Bindings { get; set; }
    public bool RequestedContinue { get; set; }
    public bool DeveloperAccessEnabled { get; private set; }
    public bool DeveloperLauncherFrontend { get; private set; }
    public bool HasParkedPersonalSession => _personal is not null;
    public DeveloperScenario? DeveloperScenario { get; private set; }
    public bool RestoreDeveloperScenario { get; set; }
    public bool ScenarioOpenFailed { get; set; }
    internal ForgeLaunch? Forge { get; set; }
    internal InstalledNativeCampaign? NativeCampaign { get; private set; }

    internal void ResolveNativeCampaign()
    {
        if (_nativeCampaignResolved)
            return;

        string manifest = CampaignRoot + InstalledNativeCampaign.ManifestName;
        if (ResourceFile.FileExists(manifest))
            NativeCampaign = InstalledNativeCampaign.Open(ReadCampaignResource);
        else if (OS.HasFeature("built_in_campaign"))
            throw new FileNotFoundException($"Missing built-in campaign manifest '{manifest}'.");
        else
        {
            // Los despliegues de desarrollo anteriores se leen junto al ejecutable.
            // Si el PCK incluye campaña, nunca se mezclan sus recursos con esa carpeta.
            string installation = OS.HasFeature("editor")
                ? ProjectSettings.GlobalizePath("res://")
                : Path.GetDirectoryName(OS.GetExecutablePath())!;
            NativeCampaign = InstalledNativeCampaign.OpenIfInstalled(installation);
        }
        _nativeCampaignResolved = true;
    }

    private const string CampaignRoot = "res://" + InstalledNativeCampaign.DirectoryName + "/";

    private static byte[] ReadCampaignResource(string relative, int limit)
    {
        string path = CampaignRoot + relative;
        // El sufijo .bytes conserva el PNG original para verificar su SHA-256 tras exportar.
        if (relative.EndsWith(".png", StringComparison.Ordinal) &&
            (!OS.HasFeature("editor") || ResourceFile.FileExists(path + ".bytes")))
            path += ".bytes";

        using var file = ResourceFile.Open(path, ResourceFile.ModeFlags.Read)
            ?? throw new IOException($"Cannot open campaign resource '{path}': {ResourceFile.GetOpenError()}.");
        ulong length = file.GetLength();
        if (length == 0 || length > (ulong)limit)
            throw new InvalidDataException($"Campaign resource '{path}' is empty or exceeds {limit} bytes.");

        byte[] bytes = file.GetBuffer((long)length);
        if ((ulong)bytes.Length != length || file.GetLength() != length)
            throw new IOException($"Incomplete read of campaign resource '{path}'.");
        return bytes;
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

    // La recarga y el cambio de escena publican el mismo candidato que usa el campo.
    internal void BindSession(TraversalSession session)
    {
        Session = session;
        if (session.IsCampaign)
            session.BindDeveloperAccess(() => DeveloperAccessEnabled);
    }

    internal void StartDeveloperScenario(DeveloperScenario scenario, bool restore, GameOptions options, GameKeyBindings bindings)
    {
        // El selector ya dejó en pausa la campaña personal. Solo se sustituye la sesión activa.
        ClearActiveSession();
        Options = options;
        Bindings = bindings;
        DeveloperScenario = scenario;
        RestoreDeveloperScenario = restore;
    }

    internal void RestartDeveloperScenario(GameOptions? options)
    {
        if (DeveloperScenario is null)
            throw new InvalidOperationException(DeveloperText.NoCurrentScenarios);
        Session = null;
        Options = options;
        RestoreDeveloperScenario = true;
    }

    internal void RequestDeveloperScenarios(GameOptions options, GameKeyBindings bindings)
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

    private sealed record ParkedPersonalSession(TraversalSession Session, GameOptions Options, GameKeyBindings Bindings);
}
