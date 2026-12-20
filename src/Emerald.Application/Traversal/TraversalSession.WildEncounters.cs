using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
namespace Emerald.Application;

public sealed record WildEncounterObservation(long Tick,long Step,string Map,int X,int Y,int Behavior,WildStepResult Result);
public sealed partial class TraversalSession
{
    private LandWildEncounter? _wildEncounters;
    public EncounterBattleSession? WildBattle {get;private set;}
    public EncounterBattleMenu? WildMenu {get;private set;}
    public string? WildFailure {get;private set;}
    private long _encounterSequence;
    private bool _wildNeutral;
    private readonly List<WildEncounterObservation> _wildObservations=[];
    public IReadOnlyList<WildEncounterObservation> WildObservations=>_wildObservations.AsReadOnly();
    public IReadOnlyList<EncounterActionResult> LastWildResults {get;private set;}=[];
    public bool WildOwnsInput=>WildBattle is not null;
    public bool WildRequiresNeutralInput=>_wildNeutral;
    private void ResetWildOnMapEntry()=>_wildEncounters?.ResetOnEntry();
    private void TryWildOnCompletedStep(bool coordinateCandidate)
    {
        if(!IsCampaign||coordinateCandidate||Events?.IsActive==true||Events?.RequiresNeutralInput==true||_lifecycle?.Snapshot.InputLocked==true||_warpTicks!=0||_warpNeutral||_wildNeutral||WildOwnsInput)return;
        var usable = Party.UsableSlots();
        if (usable.Count == 0) return;
        bool surfing = IsSurfing;
        var map = Catalogue.Find(_world.CurrentMap)!;
        int behavior = _world.EffectiveCell(_world.CurrentMap, _world.Position.X, _world.Position.Y)!.Behavior;
        if (surfing && !SourceSurfRules.IsOrdinaryWater(behavior)) return;

        _wildEncounters??=new(GameState);var before=GameState.CaptureBattleRollback();var checkpoint=_wildEncounters.CaptureCheckpoint();
        try
        {
            if(GameState.Television is not null)
            {
                if(_world.HasFlag("FLAG_SYS_GAME_CLEAR"))
                    throw new NotSupportedException("Post-Champion wild news/outbreaks need their verified TV context before encounter RNG.");
                _=SourceSteps();
                if(_world.GetVar("VAR_DAILY_WILDS") is <0 or >65535)
                    throw new InvalidDataException("Invalid native daily wild counter.");
            }
            // Overworld abilities are read from the first party slot, including
            // a fainted lead. Battle still uses the first usable participant.
            var active = Party.Active is { IsFainted: false } member ? member : Party.Slots[usable[0]]!;
            var result = _wildEncounters.Step(_world.CurrentMap, behavior, Party.Slots[0] ?? active,
                repelSteps: _world.GetVar("VAR_REPEL_STEP_COUNT"), surfing: surfing,
                authoredLand: map.LandEncounters, authoredWater: map.WaterEncounters);
            var observation = new WildEncounterObservation(_tick, _step, _world.CurrentMap, _world.Position.X,
                _world.Position.Y, behavior, result);
            if (result.Opponent is not { } opponent)
            {
                _wildObservations.Add(observation);
                if (result.Status == WildStepStatus.Unsupported) WildFailure = result.Reason;
                return;
            }
            var terrain = surfing ? CampaignBattleTerrainRules.ForSurfTile(behavior) : CampaignBattleTerrain.Grass;
            ushort? region = (surfing ? map.WaterEncounters : map.LandEncounters) is not null
                ? CampaignSummaryMetadata.Instance.LocationId(map) ?? ushort.MaxValue : null;
            BeginFieldEncounter(opponent, terrain, region);
            _wildObservations.Add(observation);
        }
        catch(Exception ex) when(ex is NotSupportedException or InvalidOperationException or KeyNotFoundException or InvalidDataException)
        {
            GameState.RestoreBattleRollback(before);_wildEncounters.RestoreTransient(checkpoint);WildBattle=null;WildMenu=null;WildFailure=ex.Message;
            _signals.Add(new(_tick,_step,"WildEncounterRejected",_world.CurrentMap,_world.Position.X,_world.Position.Y,ex.Message));
        }
    }

    private bool TryCastOldRod(bool commit)
    {
        if (FishingOwnsInput || WildOwnsInput || EvolutionOwnsInput || SurfOwnsInput || RecoveryOwnsInput ||
            Party.UsableSlots().Count == 0 || Events?.IsActive == true ||
            Catalogue.Find(_world.CurrentMap) is not { OldRodEncounters: { } table } map)
            return false;

        int x = _world.Position.X + (_world.Facing == Facing.Left ? -1 : _world.Facing == Facing.Right ? 1 : 0);
        int y = _world.Position.Y + (_world.Facing == Facing.Up ? -1 : _world.Facing == Facing.Down ? 1 : 0);
        if (map.Cell(x, y) is null || _world.EffectiveCell(map.Id, x, y) is not { } cell ||
            !SourceSurfRules.IsOrdinaryWater(cell.Behavior))
            return false;
        if (!commit) return true;

        _fishingCast = new(table, CampaignBattleTerrainRules.ForSurfTile(cell.Behavior),
            CampaignSummaryMetadata.Instance.LocationId(map) ?? ushort.MaxValue);
        _fishing = new(FishingPhase.Casting, 0, _world.Facing);
        return true;
    }

    private void StartFishingEncounter(FishingCast cast)
    {
        var random = GameState.Random;
        int roll = random.Next16() % 100;
        var slot = cast.Table.Slots.First(entry => (roll -= entry.Weight) < 0);
        byte level = (byte)(slot.MinLevel + random.Next16() % (slot.MaxLevel - slot.MinLevel + 1));
        var opponent = SourceProgressionRules.CreateOrdinaryWild(slot.Species, level, ref random)
            with { OriginalTrainerId = GameState.PlayerIdentity?.OriginalTrainerId };
        BeginFieldEncounter(opponent, cast.Terrain, cast.Region);
        GameState.Random = random;
    }

    private void BeginFieldEncounter(PartyPokemon opponent, CampaignBattleTerrain terrain, ushort? originRegion = null,
        bool allowCapture = true, bool allowEscape = true)
    {
        _wildEncounters ??= new(GameState);
        if (Party.Active is null || Party.Active.IsFainted) Party.SelectActive(Party.UsableSlots()[0]);
        if (GameState.PlayerIdentity is not null && GameState.CampaignServices is not null)
        {
            ushort section = originRegion ?? LandWildEncounter.RegionMapSection(_world.CurrentMap);
            opponent = opponent with { Pokerus = 0, Origin005 = new(PlayerName, (byte)PlayerGender,
                opponent.Pokemon.Level, section, 3, 1,
                opponent.Origin005?.Friendship ?? SpeciesCatalog.Get(opponent.Pokemon.Species).Friendship,
                0, 0, false, opponent.Origin005?.ShinyModifier ?? false) };
        }
        bool capture = allowCapture && GameState.CampaignServices?.Acquisition?.Pokedex is { Obtained: true } &&
            _world.HasFlag("FLAG_SYS_POKEDEX_GET") && _world.HasFlag("FLAG_ADVENTURE_STARTED");
        int badges = Enumerable.Range(1, 8).Count(badge => _world.HasFlag($"FLAG_BADGE{badge:00}_GET"));
        bool charm = GameState.Inventory.Snapshot().Keys.Any(item => ItemCatalog.TryGet((ushort)item, out var data) &&
            data.Identifier == "ITEM_CATCHING_CHARM");
        var rules = _authoredWildBattle?.Request;
        var battle = new EncounterBattleSession("wild:" + (_encounterSequence + 1), GameState, opponent,
            new(badges, 0, charm), captureAllowed: capture, runAllowed: allowEscape, terrain: terrain,
            regionMapSection: CampaignSummaryMetadata.Instance.LocationId(_world.Maps.Find(_world.CurrentMap)),
            allowBag: rules?.AllowBag ?? true, allowPartySwitch: rules?.AllowPartySwitch ?? true,
            firstBattle: rules?.FirstBattle ?? false, fleeOnLowPlayerHp: rules?.FleeOnLowPlayerHp ?? false);
        WildMenu = new(battle, GameState.PlayerIdentity, PlayerName, (PlayerAvatar)PlayerGender);
        WildBattle = battle;
        // Un combate de evento no alimenta los contadores del ciclo de encuentros de campo.
        if (_authoredWildBattle is null)
            RecordWildTelevisionStart();
        _encounterSequence++;
        WildFailure = null;
        _signals.Add(new(_tick, _step, "WildBattleStarted", _world.CurrentMap, _world.Position.X, _world.Position.Y,
            opponent.Pokemon.Species.ToString()));
    }
    public bool SubmitWildCommand(string owner,long revision,CampaignBattleCommand command)
    {
        if(WildMenu is null||!WildMenu.Handle(owner,revision,command))return false;
        if(WildMenu.ReturnRequested)
        {
            if (_authoredWildBattle is null)
                FinishWildTelevision();
            LastWildResults=WildMenu.Results.ToArray();
            if (WildBattle!.Outcome != EncounterOutcome.Interrupted &&
                QueueEvolution(new(GameState, WildBattle.EvolutionEntry), FinishWildReturn,
                    wildResult: WildMenu.Snapshot))
            {
                WildMenu = null;
                return true;
            }
            FinishWildReturn();
        }
        return true;
    }
    private void FinishWildReturn()
    {
        if (_authoredWildBattle is { } authored)
        {
            FinishAuthoredWildBattle(authored);
            return;
        }
        if (WildBattle!.Outcome == EncounterOutcome.Lost)
        {
            BeginWildWhiteout();
            return;
        }
        ReleaseWildBattle(WildBattle);
    }

    private void ReleaseWildBattle(EncounterBattleSession battle)
    {
        battle.CompleteNormalReturn();
        if (battle.FatalFailure is { } failure)
            WildFailure = "Capture transaction aborted: " + failure;
        _signals.Add(new(_tick, _step, "WildBattleReturned", _world.CurrentMap, _world.Position.X, _world.Position.Y, battle.Outcome.ToString()));
        WildBattle = null;
        WildMenu = null;
        _wildEncounters!.ResetOnEntry();
        _wildNeutral = true;
    }
    private void BeginWildWhiteout()
    {
        try
        {
            if (WildMenu is not null) LastWildResults=WildMenu.Results.ToArray();
            if(!BeginWhiteout(WildBattle!))WildFailure="Whiteout recovery unavailable.";
        }
        catch(NotSupportedException ex){WildFailure=ex.Message;}

    }
}
