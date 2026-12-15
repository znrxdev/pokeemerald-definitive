using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private EventContentCatalog? _persistentContent;
    private TrainerCampaignConfiguration098? _persistentTrainers;

    /// <summary>
    /// Guardar y cargar muestran el primer bloqueo. El orden importa cuando se solapan
    /// dos estados, por ejemplo durante la evolución al terminar un combate.
    /// </summary>
    public string? SaveBlockedReason
    {
        get
        {
            if (_developerLevelUp is not null)
                return "A level-up move decision is unsettled.";
            if (EvolutionOwnsInput105)
                return "An evolution is unsettled.";
            if (SurfOwnsInput002)
                return "A source Surf field effect is unsettled.";
            if (Events?.Menus001?.IsOpen == true)
                return "A campaign menu owns the controls.";
            if (RecoveryOwnsInput)
                return "Original whiteout recovery is unsettled.";
            if (WildOwnsInput || _wildNeutral)
                return "A wild battle or its input return boundary is unsettled.";

            if (Events?.Fanfare?.Snapshot?.TaskActive == true)
                return "A source fanfare task is still active.";
            if (_lifecycle?.Snapshot.InputLocked == true || Truck?.Snapshot.InputLocked == true)
                return "A campaign entry callback or truck scene is unsettled.";
            if (_objects.RetainedConnectedActors002.Count != 0)
                return "A connected source scene still owns actors from its original map.";
            if (Events?.WallyTutorial002?.IsActive == true)
                return "Wally's temporary tutorial resources have not returned.";
            if (_objects.ActiveObjects.Any(actor => actor.IsInvisible))
                return "A source actor is hidden by an unfinished scene.";

            if (!IsCampaign && Party.Slots.Any(member => member?.OriginalTrainerId is not null))
                return "Per-mon ownership requires the explicit campaign save contract.";
            if (GameState.IsPlayerIdentityInitializationPending)
                return "Player identity initialization is incomplete; finish the new-game boundary before saving.";

            if (Events?.IsActive == true || Events?.Snapshot.InputLocked == true)
                return "An event or battle is active; finish the interaction before saving.";
            if (_remaining != 0 || _warpTicks != 0 || _warpNeutral)
                return "Movement or a map transition is not settled.";
            if (Events?.TrainerBattles?.Phase is TrainerCampaignPhase098.Intro
                or TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText)
                return "A trainer result is not confirmed.";
            if (_world.IsPlayerHidden)
                return "The player is hidden by an unfinished scene.";

            return null;
        }
    }

    public GameSaveStateV1 CaptureGameSave()
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);

        var bag = GameState.Inventory.CaptureCheckpoint();
        var rng = GameState.RandomState;
        var state = new GameSaveStateV1(
            Party.Slots.Select(ToSaved).ToArray(),
            Party.ActiveSlot,
            new(bag.DistinctItemCapacity, bag.SourcePocketProfile133,
                bag.Items.OrderBy(pair => pair.Key).Select(pair => new SavedItemV1((ushort)pair.Key, pair.Value)).ToArray()),
            GameState.Wallet.Money,
            new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream),
            _world.CapturePersistentState(),
            _objects.CapturePersistentState());

        GameSaveValidation.Validate(state, Catalogue, bag.SourceStacks008);
        return state;
    }

    public TraversalSession CreateGameSaveCandidate(GameSaveStateV1 state)
        => CreateGameSaveCandidate(state, identity: null);

    // Al guardar, GameSaveStore descarta el candidato tras comprobar el archivo temporal.
    // Al cargar, el host sustituye la sesión activa solo si se restauraron todos los datos.
    internal TraversalSession CreateGameSaveCandidate(DecodedGameSave001 saved, bool advanceBerryTime002 = true)
    {
        var candidate = CreateGameSaveCandidate(
            state: saved.Domain,
            identity: saved.PlayerIdentity,
            campaign: saved.Campaign,
            services: saved.Services,
            acquisition: saved.Acquisition,
            stacks008: saved.BagStacks008,
            campaignBerries002: saved.CampaignBerries002,
            advanceBerryTime002: advanceBerryTime002,
            pokedexPreferences002: saved.PokedexPreferences002,
            easyChatProfile002: saved.EasyChatProfile002,
            writtenMail002: saved.WrittenMail,
            registeredKeyItem002: saved.RegisteredKeyItem002,
            lastBerryUpdateSeconds002: saved.LastBerryUpdateSeconds002,
            questionnaire002: saved.Questionnaire002,
            dailyState002: saved.DailyState002,
            television002: saved.Television002);

        if (saved.AbilitySlots105 is { } slots)
            CampaignEvolutionCodec105.Restore(candidate, slots);
        if (saved.AbilityKnowledge107 is { } knowledge)
            CampaignAbilityKnowledgeCodec107.Restore(candidate, knowledge);
        if (saved.FollowerPersonality is { } follower)
            candidate.SetFollower(follower);
        return candidate;
    }

    internal TraversalSession CreateGameSaveCandidate(
        GameSaveStateV1 state,
        PlayerTrainerIdentity001? identity,
        CampaignStateV1? campaign = null,
        CampaignServicesState005? services = null,
        CampaignAcquisitionCheckpoint006? acquisition = null,
        InventoryStack[]? stacks008 = null,
        CampaignStateV2? campaignBerries002 = null,
        bool advanceBerryTime002 = true,
        PokedexSettings002? pokedexPreferences002 = null,
        EasyChatProfile002? easyChatProfile002 = null,
        SavedCampaignMail002? writtenMail002 = null,
        ItemId? registeredKeyItem002 = null,
        long? lastBerryUpdateSeconds002 = null,
        QuestionnaireAnswer002? questionnaire002 = null,
        CampaignDailyState002? dailyState002 = null,
        TelevisionState? television002 = null)
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException("Load unavailable: " + reason);

        GameSaveValidation.Validate(state, Catalogue, stacks008);
        bool isCampaign = campaign is not null || campaignBerries002 is not null;
        if (campaign is not null && campaignBerries002 is not null)
            throw new InvalidDataException("Ambiguous campaign save versions.");
        if (lastBerryUpdateSeconds002 is not null && campaignBerries002 is null)
            throw new InvalidDataException("Exact berry time requires a campaign clock.");
        if (isCampaign && identity is null)
            throw new InvalidDataException("Campaign identity absent.");

        var party = PartyState.FromPersistentState(state.Party.Select(FromSaved).ToArray(), state.ActiveSlot);
        var bag = RestoreInventory(state.Inventory, stacks008, services, isCampaign);
        var rng = state.WorldRandom;
        var gameState = new ApplicationGameState(
            party, new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream), new(state.Money), bag);
        gameState.RestorePlayerIdentity(identity);

        if (dailyState002 is not null && campaignBerries002 is null)
            throw new InvalidDataException("Daily state requires the explicit campaign clock.");
        gameState.DailyState002 = dailyState002;

        var world = state.World;
        if (television002 is not null && (dailyState002 is null ||
            world.Flags.Contains("FLAG_SYS_GAME_CLEAR") ||
            !world.Variables.TryGetValue(TelevisionSteps002, out int steps) ||
            steps is < 0 or > 0xFFFFFF))
            throw new InvalidDataException("TV records require explicit opening daily/step owners.");
        gameState.Television002 = television002;

        if (registeredKeyItem002 is not null && campaignBerries002 is null)
            throw new InvalidDataException("Registered Key Items require the V10 campaign contract.");
        gameState.RestoreRegisteredKeyItem002(registeredKeyItem002);

        if (pokedexPreferences002 is not null)
        {
            if (campaignBerries002 is null || acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require the explicit V7 campaign owner.");
            gameState.RememberPokedexPreferences002(pokedexPreferences002);
        }

        var candidate = new TraversalSession(
            Catalogue, world.Map, world.X, world.Y, world.Facing,
            eventContent: _persistentContent,
            warpResources: _warpResources,
            gameState: gameState,
            trainers: isCampaign ? TrainerCampaignConfiguration098.SemanticV1() : _persistentTrainers,
            mapScripts: _mapScripts,
            doors: _doors,
            options: _options,
            deferLifecycle: true,
            clockState: Events?.ClockState.Fork002());

        candidate._world.RestorePersistentState(world);
        if (campaign is not null)
            candidate.RestoreCampaignState(campaign, state);
        if (campaignBerries002 is not null)
            candidate.RestoreCampaignStateV2(campaignBerries002, state, lastBerryUpdateSeconds002);
        if (services is not null)
            candidate.RestoreCampaignServices005(services);

        if (questionnaire002 is not null)
        {
            questionnaire002.Validate();
            if (campaignBerries002 is null || gameState.CampaignServices005 is not { } questionnaireOwner)
                throw new InvalidDataException("A questionnaire requires the explicit campaign owner.");
            questionnaireOwner.Questionnaire002 = questionnaire002;
        }

        if (writtenMail002 is not null)
            candidate.RestoreWrittenMail(writtenMail002, hasCampaignClock: campaignBerries002 is not null);

        if (easyChatProfile002 is not null)
        {
            easyChatProfile002.Validate();
            if (campaignBerries002 is null || gameState.CampaignServices005 is not { } profileOwner ||
                !world.Flags.Contains(CampaignEasyChatSaveCodec002.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("Easy Chat profile requires its V8 campaign owner and flag.");
            profileOwner.EasyChatProfile002 = easyChatProfile002;
        }

        if (acquisition is not null)
        {
            if (gameState.CampaignServices005 is not { } owner)
                throw new InvalidDataException("Acquisition requires campaign services.");
            owner.Acquisition006 = CampaignAcquisitionState006.FromCheckpoint(acquisition,
                world.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
        }

        candidate.RestoreMapEntry(state, campaign, campaignBerries002, advanceBerryTime002);
        return candidate;
    }

    private static InventoryState RestoreInventory(
        SavedInventoryV1 inventory, InventoryStack[]? stacks, CampaignServicesState005? services, bool isCampaign)
    {
        // El archivo enumera los objetos por ID. La campaña conserva por separado su orden en la mochila.
        var items = inventory.Items.ToDictionary(item => (ItemId)item.Id, item => item.Count);
        if (services is not null)
        {
            if (!isCampaign || services.BagOrder is not { } order || order.Length != items.Count ||
                !items.Keys.Select(id => (ushort)id).ToHashSet().SetEquals(order))
                throw new InvalidDataException("Campaign bag order must contain each saved item exactly once.");
            items = order.ToDictionary(id => (ItemId)id, id => items[(ItemId)id]);
        }

        return InventoryState.FromCheckpoint(new(inventory.DistinctItemCapacity, items)
        {
            SourcePocketProfile133 = inventory.SourcePocketProfile,
            SourceStacks008 = stacks
        });
    }

    private void RestoreWrittenMail(SavedCampaignMail002 mail, bool hasCampaignClock)
    {
        if (!hasCampaignClock || GameState.CampaignServices005 is not { } services ||
            mail.Party.Length != PartyState.MaxPartySize ||
            mail.Mailbox.Length != CampaignServicesStateOwner005.MailboxCapacity002)
            throw new InvalidDataException("Written mail requires its V9 campaign slots.");

        for (int slot = 0; slot < PartyState.MaxPartySize; slot++)
        {
            if (mail.Party[slot] is { } saved)
                Party.UpdateSlot(slot, member => member with { HeldMail002 = saved.ToLetter() });
        }

        for (int slot = 0; slot < services.Mailbox002.Length; slot++)
            services.Mailbox002[slot] = mail.Mailbox[slot]?.ToLetter();
    }

    private void RestoreMapEntry(
        GameSaveStateV1 state, CampaignStateV1? campaign, CampaignStateV2? campaignWithClock, bool advanceBerryTime)
    {
        // EnterMap vuelve a crear los actores y reinicia datos del mapa. Reaplicamos el estado
        // guardado antes de calcular cuánto tiempo pasó fuera del juego.
        EnterMap(restoreStable: true);
        _objects.RestorePersistentState(state.Actors);
        _world.RestorePersistentState(state.World);
        if (campaign is not null)
            _world.RestoreSceneState(campaign.Scene);
        if (campaignWithClock is not null)
        {
            _world.RestoreSceneStateV2(campaignWithClock.Scene);
            if (advanceBerryTime)
                ProcessBerryTime002();
        }

        _to = _world.Position;
        _from = _to;
        if (campaign is null && campaignWithClock is null)
            _lifecycle = null;
        else
            _lifecycle?.RestoreSettledEntry();
    }

    private static SavedPokemonV1? ToSaved(PartyPokemon? member)
    {
        if (member is null)
            return null;
        var p = member.Pokemon;
        var iv = p.IVs;
        var ev = p.EVs;
        return new(member.Personality, (ushort)p.Species, p.Level, p.Experience, p.Nature,
            [iv.Hp, iv.Attack, iv.Defense, iv.Speed, iv.SpecialAttack, iv.SpecialDefense],
            [ev.Hp, ev.Attack, ev.Defense, ev.Speed, ev.SpecialAttack, ev.SpecialDefense], p.AbilityId, member.CurrentHp,
            member.Moves.Select(m => new SavedMoveV1(m.MoveId, m.CurrentPp, m.MaxPp)).ToArray(),
            member.Status.Condition, member.Status.ToxicCounter, member.Status.SleepTurns, member.Nickname,
            member.HeldItem is { } item ? (ushort)item : null, member.Pokerus);
    }

    internal static PartyPokemon? FromSaved(SavedPokemonV1? m)
    {
        if (m is null)
            return null;
        var iv = m.IVs;
        var ev = m.EVs;
        var mon = new PersistentPokemon((SpeciesId)m.Species, m.Level, m.Experience, m.Nature,
            new(iv[0], iv[1], iv[2], iv[3], iv[4], iv[5]), new(ev[0], ev[1], ev[2], ev[3], ev[4], ev[5]), m.AbilityId);
        return new PartyPokemon(m.Personality, mon, m.Hp, m.Moves.Select(move => new MoveState(move.Id, move.Pp, move.MaxPp)).ToArray(),
            new(m.Status, m.ToxicCounter, m.SleepTurns))
        {
            Nickname = m.Nickname,
            HeldItem = m.HeldItem is { } held ? (ItemId)held : null,
            Pokerus = m.Pokerus
        };
    }
}
