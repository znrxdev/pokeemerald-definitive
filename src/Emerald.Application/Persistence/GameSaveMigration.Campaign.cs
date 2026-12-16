using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal static partial class GameSaveMigration
{
    private static GameSaveState ReadOpening(JsonElement root, JsonElement state, int schema, bool wallpaper)
    {
        GameSaveJson.Shape(state, schema switch
        {
            2 => "domain playerIdentity campaign",
            3 => "domain playerIdentity campaign services",
            4 => "domain playerIdentity campaign services acquisition",
            5 => "domain playerIdentity campaign services acquisition bagStacks",
            _ => throw new InvalidDataException("Unknown opening campaign.")
        });
        ValidateDomainShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        ValidateOpeningShape(state.GetProperty("campaign"));
        var domain = Required<SavedDomain>(state.GetProperty("domain"));
        var playerIdentity = Required<PlayerTrainerIdentity>(state.GetProperty("playerIdentity"));
        var campaign = Required<OpeningCampaign>(state.GetProperty("campaign"));
        CampaignServicesState? services = null;
        CampaignAcquisitionCheckpoint? acquisition = null;
        InventoryStack[]? bagStacks = null;
        if (schema >= 3)
        {
            var node = state.GetProperty("services");
            ValidateServicesShape(node, schema == 3 ? wallpaper : node.TryGetProperty("walda", out _));
            services = Required<CampaignServicesState>(node);
        }
        if (schema >= 4)
        {
            var node = state.GetProperty("acquisition");
            if (schema == 4 || node.ValueKind != JsonValueKind.Null)
            {
                ValidateAcquisitionShape(node);
                acquisition = Required<CampaignAcquisitionCheckpoint>(node);
            }
        }
        if (schema == 5)
        {
            var node = state.GetProperty("bagStacks");
            ValidateStacks(node);
            bagStacks = Required<InventoryStack[]>(node);
        }

        // Los esquemas antiguos distinguían la propiedad omitida de un valor nulo explícito.
        switch (schema)
        {
            case 2:
                Verify(root, new
                {
                    domain,
                    playerIdentity,
                    campaign
                });
                break;
            case 3:
                Verify(root, new
                {
                    domain,
                    playerIdentity,
                    campaign,
                    services
                });
                break;
            case 4:
                Verify(root, new
                {
                    domain,
                    playerIdentity,
                    campaign,
                    services,
                    acquisition
                });
                break;
            case 5:
                Verify(root, new
                {
                    domain,
                    playerIdentity,
                    campaign,
                    services,
                    acquisition,
                    bagStacks
                });
                break;
        }
        ValidateOpening(campaign, domain);
        ValidateOwners(domain, playerIdentity, services, acquisition, bagStacks);
        var progress = new CampaignSaveData(null, services, acquisition, null, null, null, null, null, null, null, null)
        {
            Opening = campaign
        };
        return new(domain, playerIdentity, bagStacks, progress, null, null, null);
    }

    internal static void ValidateOpening(OpeningCampaign campaign, SavedDomain domain)
    {
        if (campaign.Clock is not { MinutesOfDay: >= 0 and < 1440 } || campaign.Scene is null)
            throw new InvalidDataException("Incompatible campaign scene or local clock.");
        GameSaveValidation.ValidateCampaignMembers(campaign.RngContract, campaign.PcItems, campaign.PartyOriginalTrainerIds, domain);
    }

    private static void ValidateOwners(SavedDomain domain, PlayerTrainerIdentity identity, CampaignServicesState? services,
        CampaignAcquisitionCheckpoint? acquisition, InventoryStack[]? stacks)
    {
        if (services is not null)
        {
            GameSaveValidation.ValidateWalda(services, identity);
            if (stacks is not null && (services.BagOrder is null ||
                !stacks.Select(stack => (ushort)stack.Item).Distinct().SequenceEqual(services.BagOrder)))
                throw new InvalidDataException("Physical BAG order differs from the campaign service order.");
        }
        if (acquisition is null)
            return;
        if (services is null)
            throw new InvalidDataException("Acquisition requires campaign services.");
        _ = CampaignAcquisitionState.FromCheckpoint(acquisition, domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
    }

    // Este bloque se firmaba directamente o como parte de las preferencias, el perfil o el correo.
    internal sealed record TimedCampaign(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity,
        CampaignTimeline Campaign, CampaignServicesState? Services, CampaignAcquisitionCheckpoint? Acquisition,
        InventoryStack[]? BagStacks);

    private static GameSaveState ReadCampaign(JsonElement root, JsonElement state, int schema)
    {
        if (schema > 6)
            GameSaveJson.Shape(state, schema switch
            {
                7 => "campaign pokedexPreferences",
                8 => "campaign pokedexPreferences profile",
                9 => "campaign pokedexPreferences profile mail",
                _ => throw new InvalidDataException("Unknown campaign data.")
            });
        var node = schema == 6 ? state : state.GetProperty("campaign");
        ValidateTimelineShape(node);
        var campaign = Required<TimedCampaign>(node);
        PokedexSettings? pokedexPreferences = null;
        EasyChatProfile? profile = null;
        SavedCampaignMail? mail = null;
        if (schema >= 7)
        {
            var preferences = state.GetProperty("pokedexPreferences");
            if (schema == 7 || preferences.ValueKind != JsonValueKind.Null)
            {
                GameSaveJson.Shape(preferences, "mode order");
                pokedexPreferences = Required<PokedexSettings>(preferences);
            }
        }
        if (schema >= 8)
        {
            var phrase = state.GetProperty("profile");
            if (schema == 8 || phrase.ValueKind != JsonValueKind.Null)
            {
                GameSaveJson.Shape(phrase, "first second third fourth");
                profile = Required<EasyChatProfile>(phrase);
            }
        }
        if (schema == 9)
        {
            var letters = state.GetProperty("mail");
            GameSaveJson.Shape(letters, "party mailbox");
            ValidateMailRows(letters.GetProperty("party"), PartyState.MaxPartySize);
            ValidateMailRows(letters.GetProperty("mailbox"), CampaignServicesStateOwner.MailboxCapacity);
            mail = Required<SavedCampaignMail>(letters);
        }

        switch (schema)
        {
            case 6:
                Verify(root, campaign);
                break;
            case 7:
                Verify(root, new
                {
                    campaign,
                    pokedexPreferences
                });
                break;
            case 8:
                Verify(root, new
                {
                    campaign,
                    pokedexPreferences,
                    profile
                });
                break;
            case 9:
                Verify(root, new
                {
                    campaign,
                    pokedexPreferences,
                    profile,
                    mail
                });
                break;
        }
        ValidateTimeline(campaign);
        if (pokedexPreferences is not null)
        {
            ApplicationGameState.ValidatePokedexPreferences(pokedexPreferences);
            if (campaign.Acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require known discovery history.");
        }
        if (profile is not null)
        {
            profile.Validate();
            if (campaign.Services is null || !campaign.Domain.World.Flags.Contains(EasyChatProfile.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("A confirmed profile requires campaign services and its source flag.");
        }
        if (mail is not null)
            ValidateMail(campaign, mail);

        var progress = new CampaignSaveData(campaign.Campaign, campaign.Services, campaign.Acquisition,
            pokedexPreferences, profile, mail, null, null, null, null, null);
        return new(campaign.Domain, campaign.PlayerIdentity, campaign.BagStacks, progress, null, null, null);
    }

    internal static void ValidateTimeline(TimedCampaign payload)
    {
        if (payload is not { Domain: { World.Flags: not null, Inventory: not null }, PlayerIdentity: not null, Campaign: not null })
            throw new InvalidDataException("Incomplete campaign timeline.");
        GameSaveValidation.ValidateCampaign(payload.Campaign, payload.Domain);
        ValidateOwners(payload.Domain, payload.PlayerIdentity, payload.Services, payload.Acquisition, payload.BagStacks);
        if ((payload.Domain.Inventory.SourcePocketProfile is not null) != (payload.BagStacks is not null))
            throw new InvalidDataException("Source BAG requires its exact physical piles.");
    }

    private static void ValidateMail(TimedCampaign campaign, SavedCampaignMail mail)
    {
        if (campaign.Services is null)
            throw new InvalidDataException("Written mail requires campaign services.");
        if (mail.Party is not { Length: PartyState.MaxPartySize } ||
            mail.Mailbox is not { Length: CampaignServicesStateOwner.MailboxCapacity } ||
            campaign.Domain.Party is not { Length: PartyState.MaxPartySize } ||
            campaign.Services.PartyOrigins is not { Length: PartyState.MaxPartySize } ||
            mail.Party.Concat(mail.Mailbox).All(letter => letter is null))
            throw new InvalidDataException("Written mail requires a letter and valid party and mailbox slots.");
        for (int i = 0; i < mail.Party.Length; i++)
        {
            if (mail.Party[i] is not { } saved)
                continue;
            var letter = saved.ToLetter();
            if (campaign.Domain.Party[i]?.HeldItem != (ushort)letter.Item ||
                campaign.Services.PartyOrigins[i]?.IsEgg == true)
                throw new InvalidDataException("A letter must match the equipped item of an occupied party slot.");
        }
        foreach (var saved in mail.Mailbox)
            _ = saved?.ToLetter();
    }
}
