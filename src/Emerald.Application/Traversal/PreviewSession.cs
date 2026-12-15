using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public enum PreviewCommand { NextLevel, ToggleNature, Reset, SelectTreecko, SelectTorchic, SelectMudkip }

/// <summary>Contrato v1: parámetros y resultados de una vista de estadísticas, sin batalla ni partida.</summary>
public sealed record PreviewSnapshot(int ContractVersion, string SessionId, int Revision,
    int SpeciesId, string Name, string PrimaryType, byte Level, string Nature,
    uint Experience, string GrowthRate, string Ivs, string Evs, DerivedStats Stats);

public sealed record PreviewTransition(string Command, bool Success, string? Error,
    PreviewSnapshot Before, PreviewSnapshot After);

/// <summary>Único propietario del Pokémon de vista. Godot recibe copias inmutables y envía comandos.</summary>
public sealed class PreviewSession
{
    private PersistentPokemon _pokemon;
    private int _revision;
    private readonly string _sessionId;
    public const int ContractVersion = 1;
    public static JsonSerializerOptions JsonOptions { get; } = new() { WriteIndented = true };

    public PreviewSession(string sessionId = "poc043-starter-preview")
    {
        if (string.IsNullOrWhiteSpace(sessionId)) throw new ArgumentException("Session ID required.", nameof(sessionId));
        _sessionId = sessionId;
        _pokemon = Create(SpeciesId.Mudkip, 5, NatureId.Hardy);
    }

    public PreviewSnapshot Snapshot()
    {
        var species = SpeciesCatalog.Get(_pokemon.Species);
        return new(ContractVersion, _sessionId, _revision, (int)species.Id, species.Name,
            species.PrimaryType.ToString(), _pokemon.Level, _pokemon.Nature.ToString(),
            _pokemon.Experience, species.GrowthRate.ToString(), "31 / 31 / 31 / 31 / 31 / 31",
            "0 / 0 / 0 / 0 / 0 / 0", _pokemon.CalculateStats());
    }

    public PreviewTransition Execute(PreviewCommand command)
    {
        var before = Snapshot();
        if (!Enum.IsDefined(command)) return new(command.ToString(), false, "Unknown command.", before, before);
        if (command == PreviewCommand.NextLevel && _pokemon.Level == 100)
            return new(command.ToString(), false, "La vista ya está en el nivel máximo (100).", before, before);

        // La vista cambia parámetros; no simula experiencia ganada ni progreso de campaña.
        _pokemon = command switch
        {
            PreviewCommand.NextLevel => Create(_pokemon.Species, (byte)(_pokemon.Level + 1), _pokemon.Nature),
            PreviewCommand.ToggleNature => Create(_pokemon.Species, _pokemon.Level,
                _pokemon.Nature == NatureId.Hardy ? NatureId.Modest : NatureId.Hardy),
            PreviewCommand.SelectTreecko => Create(SpeciesId.Treecko, 5, NatureId.Hardy),
            PreviewCommand.SelectTorchic => Create(SpeciesId.Torchic, 5, NatureId.Hardy),
            PreviewCommand.SelectMudkip or PreviewCommand.Reset => Create(SpeciesId.Mudkip, 5, NatureId.Hardy),
            _ => throw new InvalidOperationException("Validated command missing implementation.")
        };
        _revision++;
        return new(command.ToString(), true, null, before, Snapshot());
    }

    private static PersistentPokemon Create(SpeciesId id, byte level, NatureId nature)
    {
        var data = SpeciesCatalog.Get(id);
        return new(id, level, ExperienceTables.For(data.GrowthRate, level), nature,
            IndividualValues.Max, new(), checked((byte)data.Abilities[0]));
    }

    public string SnapshotJson() => JsonSerializer.Serialize(Snapshot(), JsonOptions);
}
