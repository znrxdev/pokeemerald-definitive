using System.Text.Json;

namespace Emerald.Application;

internal static partial class GameSaveMigration
{
    internal const string Domain = "canonical-domain-v1";
    internal const string Identity = "canonical-domain-v2-player-identity-v1";
    internal const string Opening = "canonical-domain-v2-campaign-start-v1";
    internal const string Services = "canonical-domain-v3-campaign-services-v1";
    internal const string Acquisition = "canonical-domain-v4-campaign-acquisition-v1";
    internal const string Stacks = "canonical-domain-v5-campaign-bag-stacks-v1";
    internal const string Berries = "canonical-domain-v6-campaign-berries-rtc-v1";
    internal const string Pokedex = "canonical-domain-v7-pokedex-preferences-v1";
    internal const string Phrases = "canonical-domain-v8-easy-chat-profile-v1";
    internal const string Mail = "canonical-domain-v9-written-mail-v1";
    internal const string Registration = "canonical-domain-v10-registered-key-item-v1";
    internal const string BerryCursor = "canonical-domain-v11-berry-clock-seconds-v1";
    internal const string Questionnaire = "canonical-domain-v12-questionnaire-v1";
    internal const string Daily = "canonical-domain-v13-daily-rng-known-fields-v1";
    internal const string Television = "canonical-domain-v14-opening-tv-records-v1";
    internal const string AbilitySlots = "canonical-domain-v15-explicit-ability-slots-v1";
    internal const string AbilityKnowledge = "canonical-domain-v16-ability-knowledge-v1";
    internal const string Follower = "canonical-domain-v17-follower-v1";
    internal const string Wallpaper = "canonical-domain-v3-campaign-services-v2-walda";

    // El par versión/compatibilidad identifica el contrato. V2 y V3 admiten dos variantes.
    internal static GameSaveState Read(JsonElement root)
    {
        if (root.GetProperty("format").GetString() != GameSaveJson.Format)
            throw new InvalidDataException("Incompatible GameSave format.");

        int schema = root.GetProperty("schemaVersion").GetInt32();
        string? compatibility = root.GetProperty("compatibility").GetString();
        var state = root.GetProperty("state");
        return (schema, compatibility) switch
        {
            (1, Domain) => ReadDomain(root, state),
            (2, Identity) => ReadIdentity(root, state),
            (2, Opening) or (3, Services or Wallpaper) or (4, Acquisition) or (5, Stacks)
                => ReadOpening(root, state, schema, compatibility == Wallpaper),
            (6, Berries) or (7, Pokedex) or (8, Phrases) or (9, Mail) => ReadCampaign(root, state, schema),
            (10, Registration) or (11, BerryCursor) or (12, Questionnaire) or (13, Daily) or
            (14, Television) or (15, AbilitySlots) or (16, AbilityKnowledge) or (17, Follower)
                => ReadExtension(root, state, schema),
            _ => throw new InvalidDataException("Unsupported GameSave schema version or compatibility contract.")
        };
    }

    private static T Required<T>(JsonElement element) where T : class =>
        element.Deserialize<T>(GameSaveJson.Options) ?? throw new InvalidDataException($"Missing {typeof(T).Name}.");

    private static void Verify<T>(JsonElement root, T payload)
    {
        // Se calcula antes de convertir. El orden y los nombres forman parte de la huella original.
        if (root.GetProperty("integritySha256").GetString() != GameSaveJson.Digest(payload))
            throw new InvalidDataException("GameSave integrity mismatch.");
    }

    private static GameSaveState ReadDomain(JsonElement root, JsonElement state)
    {
        ValidateDomainShape(state);
        var domain = Required<SavedDomain>(state);
        Verify(root, domain);
        return new(domain, null, null, null, null, null, null);
    }

    private static GameSaveState ReadIdentity(JsonElement root, JsonElement state)
    {
        GameSaveJson.Shape(state, "domain playerIdentity");
        ValidateDomainShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        var domain = Required<SavedDomain>(state.GetProperty("domain"));
        var playerIdentity = Required<PlayerTrainerIdentity>(state.GetProperty("playerIdentity"));
        Verify(root, new { domain, playerIdentity });
        return new(domain, playerIdentity, null, null, null, null, null);
    }
}
