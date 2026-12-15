using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record EvolutionSpeciesArt105(ushort Species, string FrontAnimId, SourceFrontFrameStep002[] FrontAnimFrames,
    string FrontResource, string FrontSecondResource, string ShinyFrontResource, string ShinyFrontSecondResource,
    string? CryResource)
{
    public string? FemaleFrontResource { get; init; }
    public string? FemaleFrontSecondResource { get; init; }
    public string? ShinyFemaleFrontResource { get; init; }
    public string? ShinyFemaleFrontSecondResource { get; init; }
}

/// <summary>Projected original assets shared by evolution and existing Pokémon consumers.</summary>
public static class SourceEvolutionResources105
{
    private static readonly JsonDocument Scene = Read("evolution-scene.json");
    private static readonly JsonDocument[] Consumers = [Read("evolution-consumers-cocoons.json"), Read("evolution-consumers-adults.json")];
    private static readonly IReadOnlyDictionary<ushort, EvolutionSpeciesArt105> Species =
        Scene.RootElement.GetProperty("Species").Deserialize<EvolutionSpeciesArt105[]>()!
            .ToDictionary(row => row.Species);

    public static EvolutionSpeciesArt105? Art(SpeciesId species) => Species.GetValueOrDefault((ushort)species);

    internal static T[] ConsumerRows<T>(string profile) => Consumers.SelectMany(document => document.RootElement.GetProperty(profile)
        .GetProperty("Species").Deserialize<T[]>() ?? throw new InvalidDataException("Missing evolution consumer rows.")).ToArray();

    public static string IconResource(SpeciesId species) => Consumer((ushort)species) is { } row
        ? row.GetProperty("IconResource").GetString()!
        : $"res://NicknameOriginal005/icon-{(ushort)species}.png";

    public static string PortraitResource(string portrait)
    {
        foreach (var row in Consumers.SelectMany(document => document.RootElement.GetProperty("Species").EnumerateArray()))
            if (row.GetProperty("PortraitResources").TryGetProperty(portrait, out var resource))
                return resource.GetString()!;
        return $"res://SummaryArt005/{portrait}.png";
    }

    public static string? CryResource(SpeciesId species, string mode) => Consumer((ushort)species) is { } row
        ? row.GetProperty("CryResources").GetProperty(mode).GetString() : null;

    private static JsonElement? Consumer(ushort species)
    {
        foreach (var row in Consumers.SelectMany(document => document.RootElement.GetProperty("Species").EnumerateArray()))
            if (row.GetProperty("Species").GetUInt16() == species) return row;
        return null;
    }

    private static JsonDocument Read(string name)
    {
        var data = ApplicationData.Read<JsonDocument>(name);
        if (data.RootElement.GetProperty("Schema").GetInt32() != 1)
            throw new InvalidDataException("Unreviewed evolution resource schema.");
        return data;
    }
}
