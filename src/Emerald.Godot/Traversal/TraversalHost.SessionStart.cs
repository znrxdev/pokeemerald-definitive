using Emerald.Application;
using Emerald.World;
using Godot;
using File = System.IO.File;

public partial class TraversalHost
{
    // Solo describe la entrada en esta escena. La sesión activa sigue en OverworldSessionOwner.
    private enum FieldEntry
    {
        Standalone,
        NewGame,
        LoadSave,
        Resume,
        CreateScenario,
        NewForgeSession
    }

    private const uint TestCampaignSeed = 87453;

    private void ReadSessionOwner(string[] args)
    {
        // Es necesario antes de leer archivos para poder recuperar una partida en pausa.
        _overworldOwner = GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner");
        _developerScenario = _overworldOwner?.DeveloperScenario;
        _forgeLaunch = _overworldOwner?.Forge;
        _installedNativeCampaign = _overworldOwner?.NativeCampaign;
        if (_forgeLaunch is null && ForgeLaunch.Requested(args))
            throw new InvalidOperationException("Start Forge packages through BootHost.");
    }

    private FieldEntry SelectFieldEntry()
    {
        if (_overworldOwner is not { } owner)
            return FieldEntry.Standalone;

        if (_forgeLaunch is not null)
            return File.Exists(SaveFile) ? FieldEntry.LoadSave : FieldEntry.NewForgeSession;

        if (_developerScenario is not null)
        {
            bool generate = owner.RestoreDeveloperScenario || !File.Exists(SaveFile);
            return generate ? FieldEntry.CreateScenario : FieldEntry.LoadSave;
        }

        if (owner.NewGameProfile is not null)
            return FieldEntry.NewGame;
        if (owner.RequestedContinue)
            return FieldEntry.LoadSave;

        return owner.Session?.IsCampaign == true ? FieldEntry.Resume : FieldEntry.Standalone;
    }

    private void StartCampaignSession(FieldEntry entry, CampaignResources campaign, string[] args)
    {
        var owner = _overworldOwner ?? throw new InvalidOperationException("Campaign startup requires a session owner.");
        switch (entry)
        {
            case FieldEntry.NewGame when owner.NewGameProfile is { } profile:
                _session = CreateCampaign(campaign, profile);
                owner.NewGameProfile = null;
                break;

            case FieldEntry.LoadSave:
                _session = _forgeLaunch is null && owner.Session is { } existing
                    ? existing
                    : CreateCampaignLoadTemplate(campaign, args);
                _requestedLoad = _saveSlot;
                owner.RequestedContinue = false;
                break;

            case FieldEntry.Resume when owner.Session is { IsCampaign: true } personal:
                // Volver del selector conserva el equipo y los pasos que aún no se han guardado.
                _session = personal;
                break;

            case FieldEntry.CreateScenario when _developerScenario is { } scenario:
                var prepared = CreateCampaign(campaign, new("PRUEBA", PlayerAvatar.Brendan), TestCampaignSeed);
                PublishDeveloperStart(prepared, scenario, owner.RestoreDeveloperScenario);
                owner.RestoreDeveloperScenario = false;
                break;

            case FieldEntry.NewForgeSession when _forgeLaunch is { } package:
                if (package.Standalone)
                    _session = CreateStandaloneForge(campaign, package);
                else
                {
                    _session = CreateCampaign(campaign, new("FORGE", PlayerAvatar.Brendan), TestCampaignSeed);
                    _session.PrepareForgeCampaign(package.Spawn, member => FindFollowerArt(member) is not null);
                }
                break;

            default:
                throw new InvalidOperationException($"The session owner cannot start a campaign with entry {entry}.");
        }

        ApplyGameSaveStartup();
        if (_forgeLaunch is { OverrideSpawn: true } forge && _requestedLoad is not null)
            _session.ApplyForgeSpawn(forge.Spawn);

        owner.InitializeDeveloperAccess(args.Contains("--developer-mode", StringComparer.Ordinal));
        BindActiveSession(owner);
    }

    private TraversalSession CreateCampaign(CampaignResources campaign, PlayerProfile profile, uint? seed = null)
    {
        var reset = campaign.Bundles.SelectMany(bundle => bundle.Events)
            .LastOrDefault(entry => entry.Id == "EventScript_ResetAllMapFlags")?.Program
            ?? throw new InvalidDataException("The new game reset script is missing.");

        return NewGameSessionFactory.Create(campaign.Maps, campaign.Events, profile, reset,
            campaign.Scripts, ReadCampaignDoors(), campaign.WarpResources, _productOptions, seed);
    }

    // La plantilla aporta contenido y servicios al decodificador. Solo se publica el candidato validado.
    private TraversalSession CreateCampaignLoadTemplate(CampaignResources campaign, string[] args)
    {
        if (_forgeLaunch is { Standalone: true } standalone)
            return CreateStandaloneForge(campaign, standalone);
        WorldClock? clock = null;
#if DEBUG
        if (_forgeLaunch is null)
            clock = CreateBerryProofClock(args);
#endif
        return new TraversalSession(campaign.Maps, "MAP_INSIDE_OF_TRUCK", 2, 2,
            eventContent: campaign.Events, warpResources: campaign.WarpResources,
            gameState: ApplicationGameState.Empty(0), mapScripts: campaign.Scripts, doors: ReadCampaignDoors(),
            options: _productOptions, deferLifecycle: true, clockState: clock);
    }

    private TraversalSession CreateStandaloneForge(CampaignResources resources, ForgeLaunch forge)
    {
        // El estado vacío no ejecuta el reinicio de Hoenn ni genera Pokémon de prueba.
        var spawn = forge.Spawn;
        return new TraversalSession(resources.Maps, spawn.Map, spawn.X, spawn.Y, Facing.Down,
            eventContent: resources.Events, warpResources: resources.WarpResources,
            startup: new((int)forge.Avatar, [], "forge-standalone", []),
            gameState: ApplicationGameState.Empty(TestCampaignSeed), mapScripts: resources.Scripts,
            options: _productOptions);
    }

    private void BindActiveSession(OverworldSessionOwner owner) => owner.BindSession(_session);
}
