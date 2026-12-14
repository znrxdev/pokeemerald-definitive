namespace Emerald.World;

public sealed record EventPokemonCandidate(string Id, ushort Species, byte Level);
public sealed record EventPokemonOption(EventPokemonCandidate Candidate, int Target);
public sealed record EventPokemonMenu(EventPokemonOption[] Options, int? CancelTarget, int InitialSelection = 0);
public readonly record struct EventPokemonSelectionResult(int? Index);

public interface IEventPokemonSelection
{
    EventPokemonSelectionResult? Continue(string execution, EventPokemonMenu menu);
    void Close(string execution);
}
