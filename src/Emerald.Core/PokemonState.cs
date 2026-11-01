namespace Emerald.Core;

public readonly record struct MoveState(int MoveId, byte CurrentPp, byte MaxPp);

public sealed record PokemonState
{
    public PokemonState(int speciesId, byte level, uint experience, ushort hp, ushort maxHp, IReadOnlyList<MoveState> moves)
    {
        if (speciesId < 0) throw new ArgumentOutOfRangeException(nameof(speciesId));
        if (level is 0 or > 100) throw new ArgumentOutOfRangeException(nameof(level));
        if (hp > maxHp) throw new ArgumentOutOfRangeException(nameof(hp));
        if (moves.Count > 4) throw new ArgumentOutOfRangeException(nameof(moves));
        SpeciesId = speciesId; Level = level; Experience = experience; Hp = hp; MaxHp = maxHp; Moves = moves;
    }

    public int SpeciesId { get; }
    public byte Level { get; }
    public uint Experience { get; }
    public ushort Hp { get; }
    public ushort MaxHp { get; }
    public IReadOnlyList<MoveState> Moves { get; }
}
