using System.Text.Json.Serialization;

namespace Emerald.Content;

public enum NativeEncounterMethod { Land }

public sealed record NativeWildEncounterTable(
    [property: JsonRequired] NativeEncounterMethod Method, int Rate, NativeWildEncounterSlot[] Slots);

public sealed record NativeWildEncounterSlot(ushort Species, byte MinLevel, byte MaxLevel, int Weight);
