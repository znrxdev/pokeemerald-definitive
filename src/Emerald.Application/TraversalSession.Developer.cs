using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private const uint DeveloperWallet = 250_000;
    private bool _developerToolsEnabled;
    private static readonly (ItemId Item, ushort Count)[] DeveloperSupplies =
    [
        (ItemId.Potion, 30), (ItemId.SuperPotion, 30), (ItemId.Antidote, 20), (ItemId.ParalyzeHeal, 20),
        (ItemId.Awakening, 10), (ItemId.RareCandy, 12), (ItemId.PokeBall, 30), (ItemId.GreatBall, 20),
        (ItemId.MasterBall, 3), (ItemId.PremierBall, 10), (ItemId.Repel, 15), (ItemId.SitrusBerry, 12),
        (ItemId.WhiteHerb, 10), (ItemId.MysticWater, 1), (ItemId.CovertCloak, 1), (ItemId.QuickClaw, 2),
        (ItemId.WailmerPail, 1)
    ];

    public static IReadOnlyList<DeveloperOpponent> DeveloperOpponents { get; } = Array.AsReadOnly(new[]
    {
        new DeveloperOpponent(DeveloperText.AtLevel("Zigzagoon", 6), DeveloperText.ZigzagoonDetails,
            SpeciesId.Zigzagoon, 6, [MoveId.Tackle]),
        new DeveloperOpponent(DeveloperText.AtLevel("Shroomish", 23), DeveloperText.ShroomishDetails,
            SpeciesId.Shroomish, 23, [MoveId.StunSpore, MoveId.MegaDrain]),
        new DeveloperOpponent(DeveloperText.AtLevel("Nosepass", 22), DeveloperText.NosepassDetails,
            SpeciesId.Nosepass, 22, [MoveId.ThunderWave, MoveId.RockTomb]),
        new DeveloperOpponent(DeveloperText.AtLevel("Duskull", 22), DeveloperText.DuskullDetails,
            SpeciesId.Duskull, 22, [MoveId.WillOWisp, MoveId.ShadowBall, MoveId.NightShade]),
        new DeveloperOpponent(DeveloperText.AtLevel("Grovyle", 18), DeveloperText.GrovyleDetails,
            SpeciesId.Grovyle, 18, [MoveId.QuickAttack])
    });

    public void PrepareDeveloperScenario(DeveloperScenario scenario, Func<PartyPokemon, bool> hasFollowerArt)
    {
        if (Truck is null || !IsCampaign || Party.Count != 0 || GameState.CampaignServices005 is not { } services)
            throw new InvalidOperationException("A developer scenario requires a fresh campaign factory session.");

        // Set the opening milestones that otherwise affect movement or replay
        // one-time story events. The ordinary reset still owns all other flags.
        foreach (var (name, value) in new (string, int)[]
        {
            ("VAR_LITTLEROOT_INTRO_STATE", 7), ("VAR_LITTLEROOT_HOUSES_STATE_BRENDAN", 2),
            ("VAR_LITTLEROOT_RIVAL_STATE", 4), ("VAR_LITTLEROOT_TOWN_STATE", 4),
            ("VAR_BIRCH_LAB_STATE", 5), ("VAR_ROUTE101_STATE", 3), ("VAR_OLDALE_RIVAL_STATE", 2),
            ("VAR_OLDALE_TOWN_STATE", 1), ("VAR_PETALBURG_CITY_STATE", 3), ("VAR_PETALBURG_GYM_STATE", 2),
            ("VAR_SCOTT_PETALBURG_ENCOUNTER", 1), ("VAR_STARTER_MON", 0)
        }) _world.SetVar(name, value);
        foreach (string flag in new[]
        {
            "FLAG_RESCUED_BIRCH", "FLAG_ADVENTURE_STARTED", "FLAG_SYS_POKEDEX_GET", "FLAG_SYS_B_DASH",
            "FLAG_RECEIVED_POKEDEX_FROM_BIRCH", "FLAG_DEFEATED_RIVAL_ROUTE103", "FLAG_MET_RIVAL_MOM",
            "FLAG_HIDE_OLDALE_TOWN_RIVAL", "FLAG_HIDE_ROUTE_103_RIVAL", "FLAG_HIDE_PETALBURG_CITY_SCOTT",
            "FLAG_HIDE_PETALBURG_CITY_WALLY", "FLAG_HIDE_PETALBURG_GYM_WALLY", "FLAG_HIDE_PETALBURG_GYM_GREETER",
            "FLAG_VISITED_LITTLEROOT_TOWN", "FLAG_VISITED_OLDALE_TOWN", "FLAG_VISITED_PETALBURG_CITY", "FLAG_BADGE05_GET"
        }) _world.SetFlag(flag);
        _world.ClearFlag("FLAG_HIDE_LITTLEROOT_TOWN_BIRCHS_LAB_BIRCH");
        if (scenario.Id == DeveloperScenarioId.SurveyRematch)
        {
            foreach (string completed in new[] { "FLAG_PROJECT_TRAINER_QUARRY_IRIA", "FLAG_PROJECT_TRAINER_SURVEY_NOA" })
            {
                _world.SetFlag(completed);
                _world.TryCommitReward("trainer:" + completed);
            }
        }
        _world.SetRespawn("HEAL_LOCATION_PETALBURG_CITY");
        Events!.ClockState.Configure(12, 0);
        services.Acquisition006!.ReceiveSourcePokedex();
        Truck = null;
        EnableDeveloperTools();
        RelocateDeveloperPlayer(scenario.Spawn, scenario.Facing, settled: true);
        SupplyDeveloperParty();

        if (scenario.Id == DeveloperScenarioId.Followers)
        {
            foreach (var species in Enum.GetValues<SpeciesId>())
            {
                var member = MakeDeveloperPokemon(species, 12, [MoveId.Tackle]);
                if (hasFollowerArt(member)) PlaceDeveloperPokemon(member);
            }
            if (Party.Active is { } follower) SetFollower(follower.Personality);
        }

        if (scenario.Id == DeveloperScenarioId.Battle)
        {
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Ralts, 24,
                [MoveId.Hypnosis, MoveId.Psybeam, MoveId.CalmMind, MoveId.Haze], abilitySlot: 0));
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Torchic, 24,
                [MoveId.WillOWisp, MoveId.FireSpin, MoveId.FlameWheel, MoveId.BodySlam]));
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Electrike, 24,
                [MoveId.RainDance, MoveId.Thunder, MoveId.Spark, MoveId.Protect]));
        }

        if (scenario.Id == DeveloperScenarioId.SurveyRematch)
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Grovyle, 32,
                [MoveId.MegaDrain, MoveId.BodySlam, MoveId.Protect, MoveId.QuickAttack]));

        byte level = scenario.Id == DeveloperScenarioId.Evolution ? (byte)15 : (byte)18;
        var treecko = MakeDeveloperPokemon(SpeciesId.Treecko, level,
            scenario.Id == DeveloperScenarioId.Evolution
                ? [MoveId.QuickAttack, MoveId.MegaDrain] : [MoveId.MegaDrain, MoveId.QuickAttack]);
        if (scenario.Id == DeveloperScenarioId.Evolution)
        {
            uint threshold = ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Treecko).GrowthRate, 16);
            treecko = treecko with { Pokemon = treecko.Pokemon with { Experience = threshold - 1 } };
        }
        PlaceDeveloperPokemon(treecko);
        PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Mudkip, level,
            scenario.Id == DeveloperScenarioId.Battle
                ? [MoveId.Surf, MoveId.Bulldoze, MoveId.BodySlam] : [MoveId.Surf, MoveId.MudSlap, MoveId.BodySlam]));
        if (scenario.Id != DeveloperScenarioId.Battle)
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Torchic, level, [MoveId.Ember, MoveId.FireSpin]));
        if (scenario.Id != DeveloperScenarioId.Battle && !Party.Slots.Any(member => member?.Pokemon.Species == SpeciesId.Zigzagoon))
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Zigzagoon, 12, [MoveId.Tackle, MoveId.Pursuit]));
        if (scenario.Id == DeveloperScenarioId.Battle)
            PlaceDeveloperPokemon(MakeDeveloperPokemon(SpeciesId.Duskull, 22,
                [MoveId.NightShade, MoveId.WillOWisp, MoveId.ShadowBall]));
        foreach (var species in new[] { SpeciesId.Poochyena, SpeciesId.Ralts, SpeciesId.Shroomish, SpeciesId.Wingull })
            PlaceDeveloperPokemon(MakeDeveloperPokemon(species, 16, [MoveId.Tackle]), box: true);
    }

    public void HealDeveloperParty()
    {
        RequireDeveloperField();
        GameState.HealPlayerParty005();
    }

    public void ClearDeveloperPartyStatus() =>
        UpdateDeveloperParty(member => member with { Status = default });

    public void RestoreDeveloperPartyPp() =>
        UpdateDeveloperParty(member => BattleItemEffects.Apply(ItemId.MaxElixir, member).Pokemon);

    public void ReviveDeveloperParty() =>
        UpdateDeveloperParty(member => BattleItemEffects.Apply(ItemId.Revive, member).Pokemon);

    private void UpdateDeveloperParty(Func<PartyPokemon, PartyPokemon> update)
    {
        RequireDeveloperField();
        for (int slot = 0; slot < PartyState.MaxPartySize; slot++)
            if (Party.Slots[slot] is not null) Party.UpdateSlot(slot, update);
    }

    public void SelectDeveloperLead(int slot)
    {
        RequireDeveloperField();
        Party.SelectActive(slot);
    }

    public void SelectDeveloperFollower(uint? personality)
    {
        RequireDeveloperField();
        if (personality is { } id && !Party.Slots.Any(member => member?.Personality == id &&
                member is { IsFainted: false } && member.Origin005?.IsEgg != true &&
                _canPresentFollower?.Invoke(member) == true))
            throw new InvalidOperationException(DeveloperText.FollowersDetails);
        SetFollower(personality);
    }

    public void EnableDeveloperTools()
    {
        if (!IsCampaign) throw new InvalidOperationException("Developer tools require a campaign session.");
        _developerToolsEnabled = true;
    }

    public void SupplyDeveloperParty()
    {
        RequireDeveloperField();
        var bag = GameState.Inventory;
        var checkpoint = bag.CaptureCheckpoint104();
        try
        {
            foreach (var (item, count) in DeveloperSupplies)
            {
                int missing = count - bag.Count(item);
                if (missing > 0 && !bag.TryAdd(item, (ushort)missing))
                    throw new InvalidOperationException(DeveloperText.NeedBagSpace);
            }
        }
        catch
        {
            bag.RestoreCheckpointInPlace008(checkpoint);
            throw;
        }
        if (GameState.Wallet.Money < DeveloperWallet)
            GameState.Wallet.TryAdd(DeveloperWallet - GameState.Wallet.Money);
    }

    public bool AddDeveloperPokemon(SpeciesId species, byte level, bool shiny = false)
    {
        RequireDeveloperField();
        var member = MakeDeveloperPokemon(species, level, [MoveId.Tackle], shiny);
        return PlaceDeveloperPokemon(member);
    }

    public void UseDeveloperRareCandy(int slot)
    {
        RequireDeveloperField();
        if (slot is < 0 or >= PartyState.MaxPartySize || Party.Slots[slot] is not { IsFainted: false } member || member.Pokemon.Level >= 100)
            throw new InvalidOperationException(DeveloperText.NoCandyTargets);
        var pokemon = member.Pokemon;
        var growth = SpeciesCatalog.Get(pokemon.Species).GrowthRate;
        uint reward = ExperienceTables.For(growth, (byte)(pokemon.Level + 1)) - pokemon.Experience;
        var progression = ExperienceProgression.ApplyToPartyMember(member, reward, SourceProgressionRules067.Learnset(pokemon.Species));
        if (progression.MoveLearning?.PendingMove is not null)
            throw new InvalidOperationException(DeveloperText.CandyLearning);
        var entries = BattleEvolutionBatch105.Capture(Party);
        if (!GameState.Inventory.TryRemove(ItemId.RareCandy, 1))
            throw new InvalidOperationException(DeveloperText.NeedCandy);
        Party.UpdateSlot(slot, _ => progression.Member);
        QueueEvolution105(new(GameState, entries), () => { });
    }

    public void StartDeveloperEncounter(DeveloperOpponent opponent)
    {
        RequireDeveloperField();
        if (Party.UsableSlots().Count == 0) throw new InvalidOperationException(DeveloperText.NeedUsableParty);
        var before = GameState.CaptureBattleRollback();
        try
        {
            var enemy = MakeDeveloperPokemon(opponent.Species, opponent.Level, opponent.Moves, abilitySlot: 0);
            ushort origin = CampaignSummaryMetadata005.Instance.LocationId(Catalogue.Find(_world.CurrentMap)) ?? 0;
            BeginFieldEncounter(enemy, CampaignBattleTerrain002.Grass, origin);
        }
        catch
        {
            GameState.RestoreBattleRollback(before);
            WildBattle = null;
            WildMenu = null;
            throw;
        }
    }

    public void PrepareDeveloperBattleForm(BattleFormRule rule)
    {
        RequireDeveloperField();
        if (Party.Count == PartyState.MaxPartySize)
            throw new InvalidOperationException(DeveloperText.NeedPartySpace);
        var bag = GameState.Inventory;
        bool needsRing = bag.Count(ApplicationGameState.MegaRing) == 0;
        if (needsRing && !bag.CanAdd(ApplicationGameState.MegaRing, 1))
            throw new InvalidOperationException(DeveloperText.NeedMegaRingSpace);
        var member = MakeDeveloperPokemon(rule.BaseSpecies, 30,
            [MoveId.Thunderbolt, MoveId.ThunderWave, MoveId.Protect]) with { HeldItem = rule.RequiredItem };
        member.Validate();
        if (needsRing) bag.TryAdd(ApplicationGameState.MegaRing, 1);
        PlaceDeveloperPokemon(member);
        Party.SelectActive(Array.FindIndex(Party.Slots.ToArray(), slot => slot?.Personality == member.Personality));
    }

    public IReadOnlyList<DeveloperDestination> DeveloperDestinations() => Catalogue.Maps
        .Where(map => map.Id != "MAP_INSIDE_OF_TRUCK" && _warpResources?.Invoke(map).Ready == true)
        .Select(map => (Name: SaveLocationName013(map.Id), Position: FindDeveloperArrival(map)))
        .Where(destination => destination.Position.HasValue)
        .Select(destination => new DeveloperDestination(destination.Name, destination.Position!.Value))
        .OrderBy(destination => destination.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public void TravelForDevelopment(MapPosition destination)
    {
        RequireDeveloperField();
        if (IsSurfing002) throw new InvalidOperationException(DeveloperText.NeedDryLand);
        RelocateDeveloperPlayer(destination, Facing.Down, settled: false);
    }

    private bool IsDeveloperArrival(WorldMap map, ushort x, ushort y) =>
        map.Cell(x, y) is { Collision: 0 } cell && TerrainRules.SupportedWalkBehavior(cell.Behavior) &&
        !map.Warps.Any(warp => warp.X == x && warp.Y == y) &&
        !map.CoordEvents.Any(trigger => trigger.X == x && trigger.Y == y) &&
        !map.Objects.Any(actor => actor.X == x && actor.Y == y) &&
        !_objects.IsOccupied(map.Id, x, y);

    private MapPosition? FindDeveloperArrival(WorldMap map)
    {
        foreach (var cell in map.Cells.OrderBy(cell => Math.Abs(cell.X - map.Width / 2) + Math.Abs(cell.Y - map.Height / 2)))
        {
            ushort x = (ushort)cell.X, y = (ushort)cell.Y;
            if (IsDeveloperArrival(map, x, y)) return new(map.Id, x, y);
        }
        return null;
    }

    private void RelocateDeveloperPlayer(MapPosition destination, Facing facing, bool settled)
    {
        if (Catalogue.Find(destination.Map) is not { } map || !IsDeveloperArrival(map, destination.X, destination.Y))
            throw new InvalidOperationException(DeveloperText.InvalidArrival);
        if (!settled && _warpResources?.Invoke(map).Ready != true)
            throw new InvalidOperationException(DeveloperText.MissingMapResources);
        _lifecycle?.ValidateEntry(map.Id);
        ClearFollowerTrail();
        _world.SetPosition(map.Id, destination.X, destination.Y);
        _world.Face(facing);
        _world.SetPlayerHidden(false);
        _from = _to = _fromBeforeStep = _world.Position;
        EnterMap(restoreStable: settled);
        if (settled) _lifecycle?.RestoreSettledEntry();
    }

    private void RequireDeveloperField()
    {
        if (!_developerToolsEnabled || SaveBlockedReason is not null)
            throw new InvalidOperationException(DeveloperText.FieldBusy);
    }

    private PartyPokemon MakeDeveloperPokemon(SpeciesId species, byte level, IReadOnlyList<MoveId> moves,
        bool shiny = false, byte? abilitySlot = null)
    {
        var data = SpeciesCatalog.Get(species);
        var owner = GameState.PlayerIdentity!;
        uint personality;
        do { personality = GameState.Random.Next32(); }
        while (Party.Slots.Any(member => member?.Personality == personality) ||
            GameState.CampaignServices005!.Storage.Contains(personality));
        int ability = abilitySlot ?? (data.Abilities[1] != 0 ? (byte)(personality & 1) : (byte)0);
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(data.GrowthRate, level),
            (NatureId)(personality % 25), IndividualValues.Max, new(), (ushort)data.Abilities[ability]);
        var member = PartyPokemon.Create(personality, pokemon, moves.Select(move =>
        {
            if (!BattleState.HasPrimaryHandler(move)) throw new InvalidOperationException($"Movimiento de prueba indisponible: {move}.");
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, pp, pp);
        }));
        return member with
        {
            AbilitySlot105 = (byte)ability,
            OriginalTrainerId = owner.OriginalTrainerId,
            Pokerus = 0,
            Origin005 = new(PlayerName, (byte)PlayerGender, level, 0, 3, 1, data.Friendship, 0, 0, false,
                shiny != PokemonAppearanceRules002.IsShiny(personality, owner.OriginalTrainerId, false))
        };
    }

    private bool PlaceDeveloperPokemon(PartyPokemon member, bool box = false)
    {
        var services = GameState.CampaignServices005!;
        bool stored = box || Party.Count == PartyState.MaxPartySize;
        if (stored)
        {
            if (!services.Storage.TryFindFree(out var slot)) throw new InvalidOperationException("El PC está lleno.");
            services.Storage.Deposit(slot, member);
        }
        else
        {
            Party.Add(member);
            if (Party.ActiveSlot < 0) Party.SelectActive(Party.UsableSlots()[0]);
        }
        services.Acquisition006!.Pokedex!.RegisterCaught(member.Pokemon.Species);
        return stored;
    }
}
