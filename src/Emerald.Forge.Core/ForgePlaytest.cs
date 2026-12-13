using System.Diagnostics;
using Emerald.Content;

namespace Emerald.Forge.Core;

/// <summary>Paquete y punto de entrada de una prueba. El juego resuelve el guardado aislado a partir del ID del proyecto.</summary>
public sealed record ForgePlaytest(string Game, string Manifest, string Map, NativePoint Spawn)
{
    public string[] GameArguments =>
        ["--developer-mode", $"--forge-package={Manifest}", $"--forge-spawn={Map},{Spawn.X},{Spawn.Y}"];

    public int Launch()
    {
        var start = new ProcessStartInfo(Game)
        {
            WorkingDirectory = Path.GetDirectoryName(Game)!,
            UseShellExecute = false
        };
        start.ArgumentList.Add("--");
        foreach (string argument in GameArguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Could not launch the game.");
        return process.Id;
    }
}

public static partial class ForgeWorkspace
{
    public static ForgePlaytest PreparePlaytest(ForgeProjectFile source, string mapId, string game, string output,
        NativePoint? spawnOverride = null)
    {
        game = Path.GetFullPath(game);
        if (!File.Exists(game))
            throw new FileNotFoundException($"Game executable is missing: {game}");

        // El paquete y el punto de aparición deben proceder de la misma revisión ya guardada.
        var saved = Open(source.Path);
        if (saved.Fingerprint != source.Fingerprint)
            throw new ForgeConflictException();
        var compiled = Compile(saved.Project);
        var map = Map(compiled, mapId);
        var spawn = spawnOverride ?? map.Spawn;
        if (!NativeContentValidation.IsWalkable(map, spawn) || map.ElevationAt(map.Index(spawn)) == 15 ||
            map.Actors.Any(actor => actor.At == spawn))
            throw new ArgumentException($"Choose an unoccupied walkable spawn on '{map.Id}' outside portals.");

        string manifest = NativePackage.Build(compiled, DirectoryOf(saved), output);
        return new(game, manifest, map.Id, spawn);
    }
}
