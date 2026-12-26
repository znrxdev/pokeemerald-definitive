using System.Text.Json.Serialization;
using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Content;

public sealed record PartyCountCondition([property: JsonRequired] NativeComparison Operator,
    [property: JsonRequired] int Value) : NativeCondition;
public sealed record HasSpeciesCondition(ushort Species) : NativeCondition;
public sealed record HasReceivedPokemonCondition(string Receipt) : NativeCondition;
public sealed record GivePokemonAction(ushort Species, byte Level, string Receipt,
    NativeAction[]? IfUnavailable = null) : NativeAction;
public sealed record NicknamePokemonAction(string Receipt, NativeAction[]? IfUnavailable = null) : NativeAction;
public sealed record TradePokemonAction(string Receipt, NativeTradeOffer Offer,
    NativeAction[]? IfUnavailable = null, NativeAction[]? IfCancelled = null) : NativeAction;

public sealed record NativeTradeOffer(ushort RequestedSpecies, ushort Species, string Nickname,
    string TrainerName, [property: JsonRequired] uint TrainerId, [property: JsonRequired] byte TrainerGender,
    [property: JsonRequired] uint Personality, [property: JsonRequired] byte AbilitySlot, int[] Ivs,
    byte MinimumLevel = 1, byte MaximumLevel = 100, bool RequireOriginalTrainer = false, ushort? HeldItem = null);

public static partial class NativeContentValidation
{
    private static void ValidateTrade(TradePokemonAction trade, string location, Action<string, string, string> error)
    {
        if (!IsId(trade.Receipt))
            error("pokemon-receipt", location + "/receipt", "Use a stable local receipt ID for this trade.");
        if (trade.Offer is not { } offer)
        {
            error("trade-offer", location, "Configure the NPC's offer.");
            return;
        }
        if (!SpeciesCatalog.TryGetMetadata(offer.RequestedSpecies, out _))
            error("trade-request", location, "Choose a known requested species.");
        if (offer.TrainerGender > 1 || string.IsNullOrWhiteSpace(offer.TrainerName) ||
            offer.TrainerName.Length > 7 || !offer.TrainerName.All(char.IsLetterOrDigit))
            error("trade-trainer", location, "Supply a valid NPC name and gender.");
        try
        {
            NicknameRules.Validate(offer.Nickname);
        }
        catch (ArgumentException issue)
        {
            error("trade-nickname", location, issue.Message);
        }
        if (offer.Ivs is not { Length: 6 } || offer.Ivs.Any(iv => iv is < 0 or > 31))
            error("trade-ivs", location, "Supply six IVs between 0 and 31.");
        if (offer.HeldItem is { } held && !SupportsHeldItem((ItemId)held))
            error("trade-held-item", location, "Choose a supported transferable held item.");
        if (offer.MinimumLevel < 1 || offer.MaximumLevel > 100 || offer.MinimumLevel > offer.MaximumLevel)
        {
            error("trade-level", location, "Choose an ordered range of levels from 1 to 100.");
            return;
        }
        if (!SpeciesCatalog.TryGetMetadata(offer.Species, out _))
        {
            error("trade-species", location, "Choose a known offered species.");
            return;
        }
        // El ejemplar recibido copia el nivel del entregado. Cada nivel autorizado debe poder generarse.
        ValidateAcquisition((SpeciesId)offer.Species, offer.MinimumLevel, offer.MaximumLevel, location, "trade-runtime-data", error);
        var abilities = SpeciesCatalog.Get((SpeciesId)offer.Species).Abilities;
        if (offer.AbilitySlot >= abilities.Count || abilities[offer.AbilitySlot] == 0)
            error("trade-ability", location, "Choose an existing ability slot of the offered species.");
    }

    private static bool CanCreatePokemon(ushort species, byte level)
    {
        if (level is < 1 or > 100 || !SpeciesCatalog.TryGetMetadata(species, out _))
            return false;
        if (SpeciesCatalog.Get((SpeciesId)species).PerfectIVCount != 0)
            return false;

        try
        {
            _ = SourceProgressionRules.InitialMoves((SpeciesId)species, level);
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }
}
