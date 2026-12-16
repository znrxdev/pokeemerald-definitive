using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    public IReadOnlyList<BerryTreeState> BerryPlots => _world.BerryPlots;
    public CampaignTimeline CaptureCampaignTimeline() => CaptureCampaignTimeline(Events?.ClockState.Capture()
        ?? throw new InvalidOperationException("Campaign clock missing."));
    internal CampaignTimeline CaptureCampaignTimeline(CampaignClockSnapshot clock)
    {
        if (!IsCampaign)
            throw new InvalidOperationException("Not a campaign session.");
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);
        return new(NewGameSessionFactory.RngContract, _world.CaptureSceneState(), clock,
            GameState.PcItems.Snapshot().Select(i => new SavedItem((ushort)i.Item, i.Quantity)).ToArray(),
            Party.Slots.Select(p => p?.OriginalTrainerId).ToArray());
    }
    private void RestoreCampaignTimeline(CampaignTimeline saved, SavedDomain domain, long? lastBerryUpdateSeconds)
    {
        GameSaveValidation.ValidateCampaign(saved, domain);
        var clock = Events?.ClockState ?? throw new InvalidDataException("Campaign clock service missing.");
        clock.Restore(saved.Clock, lastBerryUpdateSeconds);
        RestoreCampaignItemsAndTrainers(saved.PcItems, saved.PartyOriginalTrainerIds);
    }

    private void RestoreCampaignItemsAndTrainers(SavedItem[] items, uint?[] trainerIds)
    {
        GameState.PcItems.RestoreInPlace(items.Select(item => new InventoryStack((ItemId)item.Id, item.Count)));
        for (int i = 0; i < PartyState.MaxPartySize; i++)
        {
            if (Party.Slots[i] is not null)
                Party.UpdateSlot(i, member => member with { OriginalTrainerId = trainerIds[i] });
        }
    }

    internal CampaignServicesState CaptureCampaignServices()
    {
        var services = GameState.CampaignServices ?? throw new InvalidDataException("Campaign services unavailable.");
        var box = services.Storage.Snapshot();
        return new CampaignServicesState(Party.Slots.Select(p => p?.Origin005).ToArray(),
            GameState.Inventory.Snapshot().Keys.Select(id => (ushort)id).ToArray(),
            box.CurrentBox, services.BoxNames.ToArray(), services.Wallpapers.ToArray(),
            box.Members.Select(p => new SavedBoxPokemon(p.Slot.Box, p.Slot.Position,
                ToSaved(p.Member)!, p.Member.OriginalTrainerId, p.Member.Origin005)).ToArray())
        {
            Walda = services.Walda == WaldaWallpaper.Initial ? null : services.Walda
        };
    }

    private void RestoreCampaignServices(CampaignServicesState saved)
    {
        if (saved.PartyOrigins is not { Length: PartyState.MaxPartySize } || saved.BoxPokemon is null ||
            saved.BoxPokemon.Length > PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize)
            throw new InvalidDataException("Invalid campaign services slot counts.");

        var identities = Party.Slots.OfType<PartyPokemon>().Select(p => p.Personality).ToHashSet();
        var stored = new List<StoredPokemon>(saved.BoxPokemon.Length);
        foreach (var box in saved.BoxPokemon)
        {
            if (box?.Pokemon is null || !identities.Add(box.Pokemon.Personality))
                throw new InvalidDataException("Missing or duplicate stored Pokémon identity.");
            GameSaveValidation.ValidatePokemon(box.Pokemon);
            var member = FromSaved(box.Pokemon)! with
            {
                OriginalTrainerId = box.OriginalTrainerId,
                Origin005 = box.Origin
            };
            stored.Add(new(new(box.Box, box.Position), member.Validate()));
        }

        var storage = PokemonStorageState.FromCheckpoint(new(saved.CurrentBox, stored));
        var services = new CampaignServicesStateOwner(Party, storage, saved.BoxNames, saved.Wallpapers)
        {
            Walda = saved.Walda ?? WaldaWallpaper.Initial
        };
        for (int i = 0; i < PartyState.MaxPartySize; i++)
        {
            if (saved.PartyOrigins[i] is not { } origin)
                continue;
            if (Party.Slots[i] is null)
                throw new InvalidDataException("Origin assigned to an empty party slot.");
            Party.UpdateSlot(i, member => member with { Origin005 = origin });
        }
        GameState.CampaignServices = services;
    }

    // Proyección de hora local para comparar escenas anteriores al reloj absoluto.
    public OpeningCampaign? CaptureCampaignState()
    {
        if (!IsCampaign)
            return null;
        if (SaveBlockedReason is { } reason)
            throw new InvalidOperationException(reason);
        var clock = Events?.ClockState ?? throw new InvalidOperationException("Campaign clock service missing.");
        var scene = _world.CaptureSceneState();
        var opening = new OpeningScene(scene.FreshCampaign, scene.DynamicWarp, scene.Respawn, scene.SourceGraphics,
            _world.InitialBerryTrees.ToArray(), scene.InitialBerryTimeOfDay, scene.SavedMusic, scene.SourceMetatiles);
        return new(NewGameSessionFactory.RngContract, opening, new(clock.Configured, clock.MinutesOfDay),
            GameState.PcItems.Snapshot().Select(item => new SavedItem((ushort)item.Item, item.Quantity)).ToArray(),
            Party.Slots.Select(member => member?.OriginalTrainerId).ToArray());
    }

    private void RestoreCampaignState(OpeningCampaign campaign, SavedDomain domain)
    {
        GameSaveMigration.ValidateOpening(campaign, domain);
        var clock = Events?.ClockState ?? throw new InvalidDataException("Campaign scene capabilities absent.");
        clock.Restore(campaign.Clock);
        RestoreCampaignItemsAndTrainers(campaign.PcItems, campaign.PartyOriginalTrainerIds);
    }
}
