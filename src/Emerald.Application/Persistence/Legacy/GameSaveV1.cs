namespace Emerald.Application;

public sealed record GameSaveV1(string Format, int SchemaVersion, string Compatibility,
    SavedDomain State, string IntegritySha256);
