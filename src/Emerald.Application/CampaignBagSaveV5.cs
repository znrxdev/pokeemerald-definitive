using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV5Bag(GameSaveStateV1 Domain, PlayerTrainerIdentity001 PlayerIdentity,
    CampaignStateV1 Campaign, CampaignServicesState005 Services, CampaignAcquisitionCheckpoint006? Acquisition,
    InventoryStack008[] BagStacks);
internal sealed record GameSaveV5Bag(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV5Bag State, string IntegritySha256);

/// <summary>V5 records the actual physical bag layout once multiple piles occur.
/// Older domain versions keep their exact contracts and never invent a layout
/// for aggregate quantities which their representation could not have saved.</summary>
internal static class CampaignBagSaveCodec008
{
    internal const string Compatibility = "canonical-domain-v5-campaign-bag-stacks-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        if (!session.GameState.Inventory.UsesSourcePockets133 || session.GameState.CampaignServices005 is not {} owner)
            throw new InvalidDataException("Physical BAG persistence requires campaign services and source pockets.");
        var payload = new GameSaveStateV5Bag(session.CaptureGameSave(),
            session.GameState.PlayerIdentity ?? throw new InvalidDataException("Campaign OTID unavailable."),
            session.CaptureCampaignState() ?? throw new InvalidDataException("Campaign state unavailable."),
            session.CaptureCampaignServices005(), owner.Acquisition006?.Capture(),
            session.GameState.Inventory.StackSnapshot008().ToArray());
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV5Bag(GameSaveJson.Format, 5, Compatibility,
            payload, Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity campaign services acquisition bagStacks");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        CampaignSaveCodec.ValidateCampaignShape(state.GetProperty("campaign"));
        var services = state.GetProperty("services");
        CampaignServicesSaveCodec.ValidateServicesShape(services, services.TryGetProperty("walda", out _));
        var acquisition = state.GetProperty("acquisition");
        if (acquisition.ValueKind != JsonValueKind.Null)
        {
            GameSaveJson.Shape(acquisition, "pokedex gcnLinkFlags");
            var dex = acquisition.GetProperty("pokedex");
            if (dex.ValueKind != JsonValueKind.Null) GameSaveJson.Shape(dex, "obtained seen caught");
        }
        foreach (var stack in state.GetProperty("bagStacks").EnumerateArray())
            GameSaveJson.Shape(stack, "item quantity");
        var value = JsonSerializer.Deserialize<GameSaveV5Bag>(bytes, GameSaveJson.Options);
        if (value?.State is not { Domain: not null, PlayerIdentity: not null, Campaign: not null,
            Services: not null, BagStacks: not null } payload || value.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid physical BAG payload.");
        CampaignServicesSaveCodec.ValidateWalda(payload.Services, payload.PlayerIdentity);
        if (!payload.BagStacks.Select(stack => (ushort)stack.Item).Distinct().SequenceEqual(payload.Services.BagOrder))
            throw new InvalidDataException("Physical BAG order differs from the campaign service order.");
        CampaignSaveCodec.Validate(payload.Campaign, payload.Domain);
        if (payload.Acquisition is {} history)
            _ = CampaignAcquisitionState006.FromCheckpoint(history,
                payload.Domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
        // Shape and integrity are followed by domain validation in the isolated
        // load candidate. Invalid totals or capacity cannot replace the session.
        return new(payload.Domain, payload.PlayerIdentity, 5, payload.Campaign, payload.Services, payload.Acquisition)
        { BagStacks008 = payload.BagStacks };
    }

    private static string Digest(GameSaveStateV5Bag payload) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
}
