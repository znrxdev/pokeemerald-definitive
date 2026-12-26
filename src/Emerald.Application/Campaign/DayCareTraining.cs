using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public enum DayCareResult
{
    Success, NoPokemon, DayCareFull, LastUsablePokemon, PartyFull, NotEnoughMoney, UnsupportedPokemon,
    NoEgg, AlreadyCarrying
}

public sealed record DayCareResident(PartyPokemon Pokemon, byte LevelsGained, uint Cost, MoveId? BlockedMove);

/// <summary>Two training slots, with one point of experience per completed field step.</summary>
public sealed partial class DayCareTraining
{
    internal const int Capacity = 2;
    private readonly DepositEntry?[] _slots = new DepositEntry?[Capacity];
    private readonly ApplicationGameState _game;

    private sealed class DepositEntry(PartyPokemon pokemon, uint limit, MoveId? blockedMove)
    {
        public PartyPokemon Pokemon { get; } = pokemon;
        public uint Experience { get; set; }
        public uint Limit { get; } = limit;
        public MoveId? BlockedMove { get; } = blockedMove;
        public byte LevelsGained => checked((byte)(DayCareTraining.LevelFor(Pokemon, Experience) - Pokemon.Pokemon.Level));
        public DayCareResident Describe() => new(Pokemon, LevelsGained, checked(100u + 100u * LevelsGained),
            Experience == Limit ? BlockedMove : null);
    }

    internal DayCareTraining(ApplicationGameState game) => _game = game;

    public IReadOnlyList<DayCareResident?> Slots => _slots.Select(entry => entry?.Describe()).ToArray();
    public BreedingCompatibility? Compatibility => _slots[0] is { } first && _slots[1] is { } second
        ? BreedingRules.Compatibility(first.Pokemon, second.Pokemon) : null;

    internal bool Contains(uint personality) => _slots.Any(entry => entry?.Pokemon.Personality == personality) ||
        PendingEgg?.Personality == personality || CarriedEgg?.Personality == personality;

    public DayCareResult Deposit(int partySlot)
    {
        if (partySlot < 0 || partySlot >= PartyState.MaxPartySize || _game.Party.Slots[partySlot] is not { } member)
            return DayCareResult.NoPokemon;
        if (member.HeldMail002 is not null || member.Origin005?.IsEgg == true)
            return DayCareResult.UnsupportedPokemon;
        int slot = Array.FindIndex(_slots, entry => entry is null);
        if (slot < 0) return DayCareResult.DayCareFull;
        if (!_game.Party.UsableSlots().Any(other => other != partySlot &&
                _game.Party.Slots[other]!.Origin005?.IsEgg != true))
            return DayCareResult.LastUsablePokemon;
        DepositEntry entry;
        try { entry = Prepare(member); }
        catch (Exception error) when (error is KeyNotFoundException or NotSupportedException)
        {
            return DayCareResult.UnsupportedPokemon;
        }
        _game.Party.RemoveAndCompact(partySlot);
        _slots[slot] = entry;
        _pairSteps = 0;
        return DayCareResult.Success;
    }

    public DayCareResult Withdraw(int dayCareSlot)
    {
        if (dayCareSlot < 0 || dayCareSlot >= Capacity || _slots[dayCareSlot] is not { } entry)
            return DayCareResult.NoPokemon;
        if (_game.Party.Count >= PartyState.MaxPartySize) return DayCareResult.PartyFull;
        uint cost = entry.Describe().Cost;
        if (_game.Wallet.Money < cost) return DayCareResult.NotEnoughMoney;

        var member = entry.Pokemon;
        var level = LevelFor(member, entry.Experience);
        var pokemon = member.Pokemon with { Level = level, Experience = member.Pokemon.Experience + entry.Experience };
        var moves = member.Moves.ToList();
        foreach (var learn in SourceProgressionRules.Learnset(pokemon.Species)
                     .Where(move => move.Level > member.Pokemon.Level && move.Level <= level))
        {
            if (moves.Any(known => known.MoveId == (int)learn.Move)) continue;
            byte pp = MoveCatalog.Get(learn.Move).Pp;
            if (moves.Count == 4) moves.RemoveAt(0);
            moves.Add(new((int)learn.Move, pp, pp));
        }

        int partySlot = _game.Party.Add(member with
        {
            Pokemon = pokemon,
            CurrentHp = member.IsFainted ? (ushort)0 : checked((ushort)(member.CurrentHp + pokemon.CalculateStats().Hp - member.MaxHp)),
            Moves = moves.AsReadOnly()
        });
        _game.Wallet.RemoveCapped(cost);
        _slots[dayCareSlot] = null;
        _pairSteps = 0;
        if (_game.Party.Active is null && _game.Party.UsableSlots().Contains(partySlot))
            _game.Party.SelectActive(partySlot);
        return DayCareResult.Success;
    }

    internal void CountStep()
    {
        foreach (var entry in _slots)
            if (entry is not null && entry.Experience < entry.Limit) entry.Experience++;
        AdvanceBreeding();
    }

    internal IEnumerable<(int Slot, PartyPokemon Pokemon, uint Experience)> Capture()
    {
        for (int i = 0; i < Capacity; i++)
            if (_slots[i] is { } entry)
                yield return (i, entry.Pokemon, entry.Experience);
    }

    internal void Restore(int slot, PartyPokemon member, uint experience)
    {
        if (slot < 0 || slot >= Capacity || _slots[slot] is not null || member.Origin005?.IsEgg == true ||
            _game.CaptureOwnedMembers().Any(existing => existing.Personality == member.Personality) ||
            Contains(member.Personality))
            throw new InvalidDataException("Invalid or duplicate Day Care deposit.");
        var restored = Prepare(member.Validate());
        if (experience > restored.Limit)
            throw new InvalidDataException("Day Care experience exceeds the supported learnset interval.");
        restored.Experience = experience;
        _slots[slot] = restored;
    }

    private static DepositEntry Prepare(PartyPokemon member)
    {
        var pokemon = member.Pokemon;
        var growth = SpeciesCatalog.Get(pokemon.Species).GrowthRate;
        uint maximum = ExperienceTables.For(growth, 100);
        var moves = member.Moves.Select(move => (MoveId)move.MoveId).ToList();
        foreach (var learn in SourceProgressionRules.Learnset(pokemon.Species).Where(move => move.Level > pokemon.Level))
        {
            if (moves.Contains(learn.Move)) continue;
            if (!MoveCatalog.TryGet(learn.Move, out _) || !BattleState.HasPrimaryHandler(learn.Move))
            {
                // Stop before a level that would introduce a non-playable move.
                // The player can always reclaim the Pokémon with the EXP it earned.
                uint before = ExperienceTables.For(growth, learn.Level) - 1;
                return new(member, before - pokemon.Experience, learn.Move);
            }
            if (moves.Count == 4) moves.RemoveAt(0);
            moves.Add(learn.Move);
        }
        return new(member, maximum - pokemon.Experience, null);
    }

    private static byte LevelFor(PartyPokemon member, uint experience) =>
        ExperienceTables.GetLevel(member.Pokemon.Experience + experience, SpeciesCatalog.Get(member.Pokemon.Species).GrowthRate);
}
