using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private EventContentCatalog? _persistentContent;
    private TrainerCampaignConfiguration098? _persistentTrainers;

    public string? SaveBlockedReason => _developerLevelUp is not null ? "A level-up move decision is unsettled."
        : EvolutionOwnsInput105 ? "An evolution is unsettled." : SurfOwnsInput002 ? "A source Surf field effect is unsettled." : Events?.Menus001?.IsOpen == true ? "A campaign menu owns the controls." : RecoveryOwnsInput ? "Original whiteout recovery is unsettled." : WildOwnsInput || _wildNeutral ? "A wild battle or its input return boundary is unsettled." : Events?.Fanfare?.Snapshot?.TaskActive == true ? "A source fanfare task is still active." : _lifecycle?.Snapshot.InputLocked == true || Truck?.Snapshot.InputLocked == true
        ? "A campaign entry callback or truck scene is unsettled."
        : _objects.RetainedConnectedActors002.Count != 0 ? "A connected source scene still owns actors from its original map."
        : Events?.WallyTutorial002?.IsActive == true ? "Wally's temporary tutorial resources have not returned."
        : _objects.ActiveObjects.Any(a => a.IsInvisible) ? "A source actor is hidden by an unfinished scene."
        : !IsCampaign && Party.Slots.Any(p => p?.OriginalTrainerId is not null) ? "Per-mon ownership requires the explicit campaign save contract."
        : GameState.IsPlayerIdentityInitializationPending
        ? "Player identity initialization is incomplete; finish the new-game boundary before saving."
        : Events?.IsActive == true || Events?.Snapshot.InputLocked == true
        ? "An event or battle is active; finish the interaction before saving."
        : _remaining != 0 || _warpTicks != 0 || _warpNeutral
            ? "Movement or a map transition is not settled."
            : Events?.TrainerBattles?.Phase is TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText
                ? "A trainer result is not confirmed."
                : _world.IsPlayerHidden ? "The player is hidden by an unfinished scene." : null;

    public GameSaveStateV1 CaptureGameSave()
    {
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);
        var bag = GameState.Inventory.CaptureCheckpoint104();
        var rng = GameState.RandomState;
        var state = new GameSaveStateV1(Party.Slots.Select(ToSaved).ToArray(), Party.ActiveSlot,
            new(bag.DistinctItemCapacity, bag.SourcePocketProfile133,
                bag.Items.OrderBy(p => p.Key).Select(p => new SavedItemV1((ushort)p.Key, p.Value)).ToArray()),
            GameState.Wallet.Money, new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream),
            _world.CapturePersistentState(), _objects.CapturePersistentState());
        GameSaveValidation.Validate(state, Catalogue, bag.SourceStacks008);
        return state;
    }

    public TraversalSession CreateGameSaveCandidate(GameSaveStateV1 state)
        => CreateGameSaveCandidate(state, null);

    internal TraversalSession CreateGameSaveCandidate(DecodedGameSave001 saved, bool advanceBerryTime002 = true)
    {
        var candidate = CreateGameSaveCandidate(saved.Domain, saved.PlayerIdentity, saved.Campaign, saved.Services, saved.Acquisition,
            saved.BagStacks008, saved.CampaignBerries002, advanceBerryTime002, saved.PokedexPreferences002, saved.EasyChatProfile002, saved.WrittenMail002, saved.RegisteredKeyItem002, saved.LastBerryUpdateSeconds002, saved.Questionnaire002, saved.DailyState002, saved.Television002);
        if (saved.AbilitySlots105 is { } slots)
            CampaignEvolutionCodec105.Restore(candidate, slots);
        if (saved.AbilityKnowledge107 is { } knowledge)
            CampaignAbilityKnowledgeCodec107.Restore(candidate, knowledge);
        if (saved.FollowerPersonality is { } follower)
            candidate.SetFollower(follower);
        return candidate;
    }

    internal TraversalSession CreateGameSaveCandidate(GameSaveStateV1 state, PlayerTrainerIdentity001? identity, CampaignStateV1? campaign = null, CampaignServicesState005? services = null, CampaignAcquisitionCheckpoint006? acquisition = null, InventoryStack008[]? stacks008 = null, CampaignStateV2? campaignBerries002 = null, bool advanceBerryTime002 = true, PokedexSettings002? pokedexPreferences002 = null, EasyChatProfile002? easyChatProfile002 = null, SavedCampaignMail002? writtenMail002 = null, ItemId? registeredKeyItem002 = null, long? lastBerryUpdateSeconds002 = null, QuestionnaireAnswer002? questionnaire002 = null, CampaignDailyState002? dailyState002 = null, TelevisionState002? television002 = null)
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
        var items = state.Inventory.Items.ToDictionary(i => (ItemId)i.Id, i => i.Count);
        if (services is not null)
        {
            if (!isCampaign || services.BagOrder is not { } order || order.Length != items.Count ||
                !items.Keys.Select(id => (ushort)id).ToHashSet().SetEquals(order))
                throw new InvalidDataException("Campaign bag order must contain each saved item exactly once.");
            items = order.ToDictionary(id => (ItemId)id, id => items[(ItemId)id]);
        }
        var bag = InventoryState.FromCheckpoint104(new(state.Inventory.DistinctItemCapacity, items)
        {
            SourcePocketProfile133 = state.Inventory.SourcePocketProfile,
            SourceStacks008 = stacks008
        });
        var r = state.WorldRandom;
        var owned = new ApplicationGameState(party, new(r.A, r.B, r.C, r.Counter, r.Stream), new(state.Money), bag);
        owned.RestorePlayerIdentity(identity);
        if (dailyState002 is not null && campaignBerries002 is null)
            throw new InvalidDataException("Daily state requires the explicit campaign clock.");
        owned.DailyState002 = dailyState002;
        if (television002 is not null && (dailyState002 is null || state.World.Flags.Contains("FLAG_SYS_GAME_CLEAR") ||
            !state.World.Variables.TryGetValue(TelevisionSteps002, out int steps) || steps is < 0 or > 0xFFFFFF))
            throw new InvalidDataException("TV records require explicit opening daily/step owners.");
        owned.Television002 = television002;
        if (registeredKeyItem002 is not null && campaignBerries002 is null)
            throw new InvalidDataException("Registered Key Items require the V10 campaign contract.");
        owned.RestoreRegisteredKeyItem002(registeredKeyItem002);
        if (pokedexPreferences002 is not null)
        {
            if (campaignBerries002 is null || acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require the explicit V7 campaign owner.");
            owned.RememberPokedexPreferences002(pokedexPreferences002);
        }
        var world = state.World;
        var candidate = new TraversalSession(Catalogue, world.Map, world.X, world.Y, world.Facing,
            eventContent: _persistentContent, warpResources: _warpResources, gameState: owned, trainers: isCampaign ? TrainerCampaignConfiguration098.SemanticV1() : _persistentTrainers, mapScripts: _mapScripts, doors: _doors, options: _options, deferLifecycle: true, clockState: Events?.ClockState.Fork002());
        // Todos los pasos afectan solo al candidato; el host cambia el owner al final.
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
            if (campaignBerries002 is null || owned.CampaignServices005 is not { } questionnaireOwner)
                throw new InvalidDataException("A questionnaire requires the explicit campaign owner.");
            questionnaireOwner.Questionnaire002 = questionnaire002;
        }
        if (writtenMail002 is not null)
        {
            if (campaignBerries002 is null || owned.CampaignServices005 is not { } mailOwner ||
                writtenMail002.Party.Length != PartyState.MaxPartySize ||
                writtenMail002.Mailbox.Length != CampaignServicesStateOwner005.MailboxCapacity002)
                throw new InvalidDataException("Written mail requires its V9 campaign slots.");
            for (int slot = 0; slot < PartyState.MaxPartySize; slot++)
                if (writtenMail002.Party[slot] is { } saved)
                    candidate.Party.UpdateSlot(slot, member => member with { HeldMail002 = saved.ToLetter() });
            for (int slot = 0; slot < mailOwner.Mailbox002.Length; slot++)
                mailOwner.Mailbox002[slot] = writtenMail002.Mailbox[slot]?.ToLetter();
        }
        if (easyChatProfile002 is not null)
        {
            easyChatProfile002.Validate();
            if (campaignBerries002 is null || owned.CampaignServices005 is not { } profileOwner ||
                !world.Flags.Contains(CampaignEasyChatSaveCodec002.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("Easy Chat profile requires its V8 campaign owner and flag.");
            profileOwner.EasyChatProfile002 = easyChatProfile002;
        }
        if (acquisition is not null)
        {
            if (owned.CampaignServices005 is not { } owner)
                throw new InvalidDataException("Acquisition requires campaign services.");
            owner.Acquisition006 = CampaignAcquisitionState006.FromCheckpoint(acquisition,
                world.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
        }
        candidate.EnterMap(restoreStable: true);
        candidate._objects.RestorePersistentState(state.Actors);
        candidate._world.RestorePersistentState(world);
        if (campaign is not null)
            candidate._world.RestoreSceneState(campaign.Scene);
        if (campaignBerries002 is not null)
        {
            candidate._world.RestoreSceneStateV2(campaignBerries002.Scene);
            // EnterMap restores actors and source scene metadata. Offline time
            // runs only after that final restore, never before it can be erased.
            if (advanceBerryTime002)
                candidate.ProcessBerryTime002();
        }
        candidate._from = candidate._to = candidate._world.Position;
        if (!isCampaign)
            candidate._lifecycle = null;
        else
            candidate._lifecycle?.RestoreSettledEntry();
        return candidate;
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
