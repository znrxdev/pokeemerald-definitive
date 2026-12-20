using System.Text.Json.Serialization;

namespace Emerald.Content;

public enum NativeEncounterMethod { Land, Water, OldRod }

public enum NativeCampaignMapType { Town, City, Route }

public sealed record NativeWildEncounterTable(
    [property: JsonRequired] NativeEncounterMethod Method, int Rate, NativeWildEncounterSlot[] Slots);

public sealed record NativeWildEncounterSlot(ushort Species, byte MinLevel, byte MaxLevel, int Weight);
