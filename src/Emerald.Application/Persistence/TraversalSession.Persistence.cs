using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private EventContentCatalog? _persistentContent;
    private TrainerCampaignConfiguration? _persistentTrainers;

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
            if (EvolutionOwnsInput)
                return "An evolution is unsettled.";
            if (SurfOwnsInput)
                return "A source Surf field effect is unsettled.";
            if (Events?.Menus?.IsOpen == true)
                return "A campaign menu owns the controls.";
            if (RecoveryOwnsInput)
                return "Original whiteout recovery is unsettled.";
            if (FishingOwnsInput)
                return "Fishing owns the controls.";
            if (FloorDropAt(_world.Position) is not null)
                return "A fragile floor crossing is unsettled.";
            if (WildOwnsInput || _wildNeutral)
                return "A wild battle or its input return boundary is unsettled.";

            if (Events?.Fanfare?.Snapshot?.TaskActive == true)
                return "A source fanfare task is still active.";
            if (_lifecycle?.Snapshot.InputLocked == true || Truck?.Snapshot.InputLocked == true)
                return "A campaign entry callback or truck scene is unsettled.";
            if (_objects.RetainedConnectedActors.Count != 0)
                return "A connected source scene still owns actors from its original map.";
            if (Events?.WallyTutorial?.IsActive == true)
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
            if (Events?.TrainerBattles?.Phase is TrainerCampaignPhase.Intro
                or TrainerCampaignPhase.Active or TrainerCampaignPhase.DefeatText)
                return "A trainer result is not confirmed.";
            if (_world.IsPlayerHidden)
                return "The player is hidden by an unfinished scene.";

            return null;
        }
    }

    public bool IsCampaign => _world.IsFreshNewGame;

    public SavedDomain CaptureGameSave() => CaptureDomain(GameState.Inventory.CaptureCheckpoint());

    private SavedDomain CaptureDomain(InventoryCheckpoint bag)
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);

        var rng = GameState.RandomState;
        var state = new SavedDomain(
            Party.Slots.Select(ToSaved).ToArray(),
            Party.ActiveSlot,
            new(bag.DistinctItemCapacity, bag.SourcePocketProfile133,
                bag.Items.Select(pair => new SavedItem((ushort)pair.Key, pair.Value)).ToArray()),
            GameState.Wallet.Money,
            new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream),
            _world.CapturePersistentState(),
            _objects.CapturePersistentState());

        GameSaveValidation.Validate(state, Catalogue, bag.SourceStacks008);
        return state;
    }

    internal GameSaveState CaptureSaveState()
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);

        var owner = GameState;
        var services = owner.CampaignServices;
        CampaignSaveData? campaign = null;
        if (IsCampaign)
        {
            var clock = Events?.ClockState ?? throw new InvalidDataException("Missing campaign clock.");
            // El crecimiento puede consumir RNG. Una sola muestra fija parcelas, reloj y dominio.
            var sample = clock.Capture();
            ProcessBerryTime(sample);
            var timeline = CaptureCampaignTimeline(sample with { LastBerryUpdateMinute = clock.LastBerryUpdateMinute });
            SavedCampaignMail? mail = null;
            if (Party.Slots.Any(m => m?.HeldMail002 is not null) ||
                services?.Mailbox.Any(letter => letter is not null) == true)
            {
                if (services is null)
                    throw new InvalidDataException("Mail requires campaign services.");
                mail = new(Party.Slots.Select(m => SavedMailLetter.FromLetter(m?.HeldMail002)).ToArray(),
                    services.Mailbox.Select(SavedMailLetter.FromLetter).ToArray());
            }
            campaign = new(timeline,
                services is null ? null : CaptureCampaignServices() with { Walda = services.Walda },
                services?.Acquisition?.Capture(), owner.PokedexPreferences, services?.EasyChatProfile, mail,
                owner.RegisteredKeyItem, clock.LastBerryUpdateSeconds, services?.Questionnaire,
                owner.DailyState is { } daily ? SavedDailyState.Capture(daily) : null,
                owner.Television is { } tv ? new(TelevisionState.Contract, tv.Shows.ToArray()) : null)
            { DayCare = CaptureDayCare(), Breeding = owner.DayCare.CaptureBreeding() };
        }
        else if (services is not null || owner.DailyState is not null || owner.Television is not null ||
                 owner.RegisteredKeyItem is not null || owner.PokedexPreferences is not null ||
                 Party.Slots.Any(m => m?.HeldMail002 is not null) || owner.DayCare.Capture().Any() ||
                 owner.DayCare.CaptureBreeding() is not null)
            throw new InvalidDataException("Campaign data requires an active campaign.");

        // Solo una mochila con pilas físicas conocidas debe restaurarse como tal.
        var bag = owner.Inventory.CaptureCheckpoint();
        var domain = CaptureDomain(bag);
        var owned = owner.CaptureOwnedMembers();
        var slots = SavedAbilitySlots.Capture(owned);
        var masks = SavedAbilityMasks.Capture(owned);
        return new(domain, owner.PlayerIdentity,
            bag.SourceStacks008, campaign,
            slots.Length == 0 ? null : slots, masks.Length == 0 ? null : masks, FollowerPersonality)
        { MountedBike = MountedBike };
    }

    internal TraversalSession CreateGameSaveCandidate(GameSaveState saved, bool advanceBerryTime = true)
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException("Load unavailable: " + reason);

        var state = saved.Domain;
        GameSaveValidation.Validate(state, Catalogue, saved.BagStacks);
        if (saved.FollowerPersonality is { } id && !state.Party.Any(member => member?.Personality == id))
            throw new InvalidDataException("The saved follower is absent from the party.");

        var world = state.World;
        var candidate = new TraversalSession(
            Catalogue, world.Map, world.X, world.Y, world.Facing,
            eventContent: _persistentContent,
            warpResources: _warpResources,
            gameState: RestoreGameState(saved),
            trainers: saved.Campaign is null ? _persistentTrainers : TrainerCampaignConfiguration.SemanticV1(),
            mapScripts: _mapScripts,
            doors: _doors,
            options: _options,
            deferLifecycle: true,
            clockState: Events?.ClockState.Fork());

        candidate._world.RestorePersistentState(world);
        WorldScenePersistentState? scene = null;
        if (saved.Campaign is { } campaign)
        {
            scene = campaign.Opening?.Scene?.ToScene() ?? campaign.Timeline?.Scene
                ?? throw new InvalidDataException("Missing campaign scene.");
            candidate._world.RestoreSceneState(scene);
            candidate.RestoreProgress(campaign, state);
        }
        candidate.RestoreMapEntry(state, scene, advanceBerryTime && saved.Campaign?.Timeline is not null);
        candidate.RestoreMountedBike(saved.MountedBike);

        // Las habilidades se resuelven por personalidad una vez reconstruidos equipo y cajas.
        if (saved.AbilitySlots is { } slots)
            SavedAbilitySlots.Restore(candidate, slots);
        if (saved.AbilityKnowledge is { } knowledge)
            SavedAbilityMasks.Restore(candidate, knowledge);
        if (saved.FollowerPersonality is { } follower)
            candidate.SetFollower(follower);
        return candidate;
    }

    private static ApplicationGameState RestoreGameState(GameSaveState saved)
    {
        var state = saved.Domain;
        var party = PartyState.FromPersistentState(state.Party.Select(FromSaved).ToArray(), state.ActiveSlot);
        var bag = RestoreInventory(state.Inventory, saved.BagStacks, saved.Campaign?.Services);
        var rng = state.WorldRandom;
        var game = new ApplicationGameState(party, new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream), new(state.Money), bag);
        game.RestorePlayerIdentity(saved.PlayerIdentity);
        if (saved.Campaign is not { } campaign)
            return game;

        if (saved.PlayerIdentity is null || (campaign.Opening is null) == (campaign.Timeline is null))
            throw new InvalidDataException("Campaign data requires an identity and one scene.");
        if (campaign.Services is { } services)
            GameSaveValidation.ValidateWalda(services, saved.PlayerIdentity);
        if (campaign.Timeline is null && (campaign.LastBerryUpdateSeconds is not null ||
            campaign.DailyState is not null || campaign.RegisteredKeyItem is not null ||
            campaign.PokedexPreferences is not null || campaign.Questionnaire is not null ||
            campaign.WrittenMail is not null || campaign.EasyChatProfile is not null || campaign.Breeding is not null))
            throw new InvalidDataException("Campaign extensions require the absolute clock.");

        game.DailyState = campaign.DailyState?.Restore();
        if (campaign.Television is { } tv)
        {
            if (tv.Contract != TelevisionState.Contract || tv.Shows is null || game.DailyState is null ||
                state.World.Flags.Contains("FLAG_SYS_GAME_CLEAR") ||
                !state.World.Variables.TryGetValue(TelevisionSteps, out int steps) || steps is < 0 or > 0xFFFFFF)
                throw new InvalidDataException("TV records require explicit opening daily/step owners.");
            game.Television = TelevisionState.Restore(tv.Shows);
        }

        game.RestoreRegisteredKeyItem(campaign.RegisteredKeyItem);
        if (campaign.PokedexPreferences is { } preferences)
        {
            if (campaign.Acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require known discovery history.");
            game.RememberPokedexPreferences(preferences);
        }
        return game;
    }

    private void RestoreProgress(CampaignSaveData progress, SavedDomain domain)
    {
        if (progress.Opening is { } opening)
            RestoreCampaignState(opening, domain);
        else
            RestoreCampaignTimeline(progress.Timeline!, domain, progress.LastBerryUpdateSeconds);

        if (progress.Services is null)
        {
            if (progress.Acquisition is not null || progress.Questionnaire is not null ||
                progress.EasyChatProfile is not null || progress.WrittenMail is not null || progress.DayCare is not null ||
                progress.Breeding is not null)
                throw new InvalidDataException("Campaign services are missing.");
            return;
        }

        RestoreCampaignServices(progress.Services);
        if (progress.DayCare is { } deposits) RestoreDayCare(deposits);
        if (progress.Breeding is { } breeding)
            GameState.DayCare.RestoreBreeding(breeding);
        var services = GameState.CampaignServices!;
        if (progress.Questionnaire is { } questionnaire)
        {
            questionnaire.Validate();
            services.Questionnaire = questionnaire;
        }
        if (progress.WrittenMail is { } mail)
            RestoreWrittenMail(mail);
        if (progress.EasyChatProfile is { } profile)
        {
            profile.Validate();
            if (!domain.World.Flags.Contains(EasyChatProfile.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("Easy Chat profile requires its campaign flag.");
            services.EasyChatProfile = profile;
        }
        if (progress.Acquisition is { } history)
            services.Acquisition = CampaignAcquisitionState.FromCheckpoint(history,
                domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
    }

    private SavedDayCarePokemon[]? CaptureDayCare()
    {
        var deposits = GameState.DayCare.Capture().ToArray();
        if (deposits.Length == 0) return null;
        if (GameState.CampaignServices is null)
            throw new InvalidDataException("Day Care requires campaign services.");
        if (GameState.CaptureOwnedMembers().Any(member =>
                deposits.Any(deposit => deposit.Pokemon.Personality == member.Personality)))
            throw new InvalidDataException("A Day Care resident is simultaneously in the party or PC.");
        return deposits.Select(deposit => new SavedDayCarePokemon(deposit.Slot, ToSaved(deposit.Pokemon)!,
            deposit.Experience, deposit.Pokemon.OriginalTrainerId, deposit.Pokemon.Origin005,
            deposit.Pokemon.AbilitySlot105, deposit.Pokemon.AbilitySlotMask107)).ToArray();
    }

    private void RestoreDayCare(SavedDayCarePokemon[] deposits)
    {
        if (deposits.Length is < 1 or > DayCareTraining.Capacity)
            throw new InvalidDataException("Invalid Day Care occupancy.");
        foreach (var deposit in deposits)
        {
            if (deposit?.Pokemon is not { } saved)
                throw new InvalidDataException("Missing Day Care Pokémon.");
            GameSaveValidation.ValidatePokemon(saved);
            var member = FromSaved(saved)! with
            {
                OriginalTrainerId = deposit.OriginalTrainerId,
                Origin005 = deposit.Origin,
                AbilitySlot105 = deposit.AbilitySlot,
                AbilitySlotMask107 = deposit.AbilityMask
            };
            GameState.DayCare.Restore(deposit.Slot, member, deposit.TrainingExperience);
        }
    }

    private static InventoryState RestoreInventory(
        SavedInventory inventory, InventoryStack[]? stacks, CampaignServicesState? services)
    {
        // El archivo enumera los objetos por ID. La campaña conserva por separado su orden en la mochila.
        var items = inventory.Items.ToDictionary(item => (ItemId)item.Id, item => item.Count);
        if (services is not null)
        {
            if (services.BagOrder is not { } order || order.Length != items.Count ||
                !items.Keys.Select(id => (ushort)id).ToHashSet().SetEquals(order))
                throw new InvalidDataException("Campaign bag order must contain each saved item exactly once.");
            if (stacks is not null && !stacks.Select(stack => (ushort)stack.Item).Distinct().SequenceEqual(order))
                throw new InvalidDataException("Physical BAG order differs from campaign services.");
            items = order.ToDictionary(id => (ItemId)id, id => items[(ItemId)id]);
        }

        return InventoryState.FromCheckpoint(new(inventory.DistinctItemCapacity, items)
        {
            SourcePocketProfile133 = inventory.SourcePocketProfile,
            SourceStacks008 = stacks
        });
    }

    private void RestoreWrittenMail(SavedCampaignMail mail)
    {
        if (GameState.CampaignServices is not { } services ||
            mail.Party is not { Length: PartyState.MaxPartySize } ||
            mail.Mailbox is not { Length: CampaignServicesStateOwner.MailboxCapacity } ||
            mail.Party.Concat(mail.Mailbox).All(letter => letter is null))
            throw new InvalidDataException("Written mail requires campaign slots.");

        for (int slot = 0; slot < PartyState.MaxPartySize; slot++)
        {
            if (mail.Party[slot] is { } saved)
            {
                var letter = saved.ToLetter();
                if (Party.Slots[slot]?.HeldItem != letter.Item || Party.Slots[slot]?.Origin005?.IsEgg == true)
                    throw new InvalidDataException("Letter and party slot do not match.");
                Party.UpdateSlot(slot, member => member with { HeldMail002 = letter });
            }
        }

        for (int slot = 0; slot < services.Mailbox.Length; slot++)
            services.Mailbox[slot] = mail.Mailbox[slot]?.ToLetter();
    }

    private void RestoreMapEntry(
        SavedDomain state, WorldScenePersistentState? scene, bool advanceBerryTime)
    {
        // EnterMap vuelve a crear los actores y reinicia datos del mapa. Reaplicamos el estado
        // guardado antes de calcular cuánto tiempo pasó fuera del juego.
        EnterMap(restoreStable: true);
        _objects.RestorePersistentState(state.Actors);
        _world.RestorePersistentState(state.World);
        if (scene is not null)
            _world.RestoreSceneState(scene);
        if (advanceBerryTime)
            ProcessBerryTime();

        _to = _world.Position;
        _from = _to;
        if (scene is null)
            _lifecycle = null;
        else
            _lifecycle?.RestoreSettledEntry();
    }

    private static SavedPokemon? ToSaved(PartyPokemon? member)
    {
        if (member is null)
            return null;
        var p = member.Pokemon;
        var iv = p.IVs;
        var ev = p.EVs;
        return new(member.Personality, (ushort)p.Species, p.Level, p.Experience, p.Nature,
            [iv.Hp, iv.Attack, iv.Defense, iv.Speed, iv.SpecialAttack, iv.SpecialDefense],
            [ev.Hp, ev.Attack, ev.Defense, ev.Speed, ev.SpecialAttack, ev.SpecialDefense], p.AbilityId, member.CurrentHp,
            member.Moves.Select(m => new SavedMove(m.MoveId, m.CurrentPp, m.MaxPp)).ToArray(),
            member.Status.Condition, member.Status.ToxicCounter, member.Status.SleepTurns, member.Nickname,
            member.HeldItem is { } item ? (ushort)item : null, member.Pokerus);
    }

    internal static PartyPokemon? FromSaved(SavedPokemon? m)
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
