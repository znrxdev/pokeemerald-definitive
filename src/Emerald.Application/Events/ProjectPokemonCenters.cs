using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Emerald.Content;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Connects an imported standard Center to the campaign services and its known recovery point.</summary>
public static class ProjectPokemonCenters
{
    private sealed record Manifest(int Schema, string[] HealLocations);

    // Forge abre los interiores antes de que la campaña vincule los puntos de reaparición.
    public static bool IsRegisteredNurse(string bindings, WorldMap map, WorldObject actor)
    {
        if (actor.GraphicsId != "OBJ_EVENT_GFX_NURSE" || !SourceWhiteoutRules.IsStandardCenter(map))
            return false;
        var manifest = JsonSerializer.Deserialize<Manifest>(bindings);
        return manifest is { Schema: 1, HealLocations.Length: > 0 } &&
            manifest.HealLocations.Select(SourceWhiteoutRules.Destination)
                .Any(site => site.Arrival.Map == map.Id && site.Healer == actor.LocalId);
    }

    public static (SourceEventBundle Bundle, SourceMapScriptDefinition[] MapScripts) Bind(
        WorldMapCatalogue maps, string manifestJson, IEnumerable<SourceEventBundle> campaignBundles,
        IEnumerable<NativeMap>? nativeMaps = null)
    {
        var manifest = JsonSerializer.Deserialize<Manifest>(manifestJson);
        if (manifest is not { Schema: 1, HealLocations.Length: > 0 } ||
            manifest.HealLocations.Distinct(StringComparer.Ordinal).Count() != manifest.HealLocations.Length)
            throw new InvalidDataException("Invalid project Center bindings.");

        var events = campaignBundles.SelectMany(bundle => bundle.Events).ToArray();
        var template = events.LastOrDefault(entry => entry.Id == NativeWorldAdapter.NurseTemplate)?.Program
            ?? throw new InvalidDataException("Shared Center nurse program is missing.");
        if (!template.IsSupported || template.Operations[0] is not
            { Code: EventOpCode.SetVar, Argument: "VAR_0x800B", Target: "LOCALID_PETALBURG_NURSE" })
            throw new InvalidDataException("Shared Center nurse binding has changed.");

        var bindings = new List<SourceEventEntry>();
        var scripts = new List<SourceMapScriptDefinition>();
        var authoredExteriors = (nativeMaps ?? []).Where(map => map.CampaignBase is null)
            .ToLookup(map => map.Id, StringComparer.Ordinal);
        foreach (string location in manifest.HealLocations)
        {
            var destination = SourceWhiteoutRules.Destination(location);
            var arrival = destination.Arrival;
            var exterior = maps.Find(destination.SavedLocation.Map);
            var map = maps.Find(arrival.Map);
            bool hasEntrance = exterior?.Warps.Any(warp => warp.DestinationMap == arrival.Map)
                ?? authoredExteriors[destination.SavedLocation.Map]
                    .Any(field => field.Warps.Any(warp => warp.Map == arrival.Map));
            if (!destination.IsPokemonCenter || map is null || !SourceWhiteoutRules.IsStandardCenter(map) ||
                map.Cell(arrival.X, arrival.Y) is not { Collision: 0 } ||
                map.Objects.Any(actor => actor.X == arrival.X && actor.Y == arrival.Y) ||
                !hasEntrance)
                throw new InvalidDataException("Center recovery location lacks a valid map or entrance: " + location);

            var nurse = map.Objects.SingleOrDefault(actor => actor.LocalId == destination.Healer);
            if (nurse is not { GraphicsId: "OBJ_EVENT_GFX_NURSE", Flag: "0" })
                throw new InvalidDataException("Center recovery nurse is missing or conditional: " + location);
            string script = TraversalSession.ScriptFor(nurse);
            if (string.IsNullOrWhiteSpace(script) || script == "0x0" ||
                events.Any(entry => entry.Id == script && entry is { BlockReason: null, Program.IsSupported: true }))
                throw new InvalidDataException("Center binding requires an unbound nurse script: " + location);

            string transition = map.Name + "_OnTransition";
            string provenance = $"project/center-bindings/{map.Name}";
            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                manifestJson + "\n" + map.OriginalHeaderJson + "\n" + template.SourceSha256)));
            var operations = template.Operations.ToArray();
            operations[0] = operations[0] with { Target = nurse.LocalId };
            bindings.Add(new(script, template with
            {
                Label = script, SourcePath = provenance, SourceLine = 1, SourceSha256 = hash,
                Operations = operations
            }, null));
            bindings.Add(new(transition, new(1, transition, "linear-event", provenance, 1, hash, [],
                [new(EventOpCode.SetRespawn, location), new(EventOpCode.End)]), null));
            scripts.Add(new(map.Id, provenance, hash,
                [new("MAP_SCRIPT_ON_TRANSITION", transition), new("MAP_SCRIPT_ON_RESUME", "CableClub_OnResume")], []));
        }
        return (new(1, bindings.ToArray(), [], template.SourceSha256), scripts.ToArray());
    }
}
