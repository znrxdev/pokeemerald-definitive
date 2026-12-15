using System.Text.Json;

namespace Emerald.Application;

internal sealed record GameSaveStateV4Acquisition(GameSaveStateV1 Domain, PlayerTrainerIdentity PlayerIdentity,
    CampaignStateV1 Campaign, CampaignServicesState Services, CampaignAcquisitionCheckpoint Acquisition);
internal sealed record GameSaveV4Acquisition(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV4Acquisition State, string IntegritySha256);

internal static class CampaignAcquisitionSaveCodec
{
    internal const string Compatibility = "canonical-domain-v4-campaign-acquisition-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        var payload = new GameSaveStateV4Acquisition(session.CaptureGameSave(),
            session.GameState.PlayerIdentity ?? throw new InvalidDataException("Campaign requires OTID."),
            session.CaptureCampaignState() ?? throw new InvalidDataException("Campaign unavailable."),
            session.CaptureCampaignServices(),
            session.GameState.CampaignServices!.Acquisition!.Capture());
        ValidateAcquisition(payload.Acquisition, payload.Domain);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV4Acquisition(GameSaveJson.Format, 4,
            Compatibility, payload, GameSaveJson.Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity campaign services acquisition");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        CampaignSaveCodec.ValidateCampaignShape(state.GetProperty("campaign"));
        var services = state.GetProperty("services");
        CampaignServicesSaveCodec.ValidateServicesShape(services, services.TryGetProperty("walda", out _));
        var acquisition = state.GetProperty("acquisition");
        GameSaveJson.Shape(acquisition, "pokedex gcnLinkFlags");
        var dex = acquisition.GetProperty("pokedex");
        if (dex.ValueKind != JsonValueKind.Null) GameSaveJson.Shape(dex, "obtained seen caught");

        var value = JsonSerializer.Deserialize<GameSaveV4Acquisition>(bytes, GameSaveJson.Options);
        if (value?.State is not { Domain: not null, PlayerIdentity: not null, Campaign: not null,
            Services: not null, Acquisition: not null } payload || value.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V4 acquisition payload.");
        CampaignServicesSaveCodec.ValidateWalda(payload.Services, payload.PlayerIdentity);
        CampaignSaveCodec.Validate(payload.Campaign, payload.Domain);
        ValidateAcquisition(payload.Acquisition, payload.Domain);
        return new(payload.Domain, payload.PlayerIdentity, 4, payload.Campaign, payload.Services, payload.Acquisition);
    }

    private static void ValidateAcquisition(CampaignAcquisitionCheckpoint acquisition, GameSaveStateV1 domain)
        => _ = CampaignAcquisitionState.FromCheckpoint(acquisition, domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
}
