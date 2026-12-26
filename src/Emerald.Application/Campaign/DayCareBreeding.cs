using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

// Un huevo aún no tiene PS, posición de combate ni entrada en la Pokédex.
public sealed record DayCareEgg(uint Personality, SpeciesId Species, uint TrainerId, IndividualValues Values,
    byte AbilitySlot, byte Ball, IReadOnlyList<ushort> Moves);

public sealed record EggIncubation(DayCareEgg Egg, byte Cycles, byte Steps, bool Ready);

public sealed partial class DayCareTraining
{
    private byte _pairSteps;
    public DayCareEgg? PendingEgg { get; private set; }
    public EggIncubation? Incubation { get; private set; }
    public DayCareEgg? CarriedEgg => Incubation?.Egg;

    public DayCareResult CollectEgg()
    {
        if (PendingEgg is null)
            return DayCareResult.NoEgg;
        if (Incubation is not null)
            return DayCareResult.AlreadyCarrying;
        if (_game.Party.Count >= PartyState.MaxPartySize)
            return DayCareResult.PartyFull;
        byte cycles = BreedingRules.Find(PendingEgg.Species)!.HatchCycles;
        Incubation = new(PendingEgg, cycles, 0, false);
        PendingEgg = null;
        return DayCareResult.Success;
    }

    private void AdvanceBreeding()
    {
        if (Incubation is { Ready: false } progress)
        {
            if (progress.Steps + 1 < BreedingRules.CycleLength)
                Incubation = progress with { Steps = (byte)(progress.Steps + 1) };
            else
                Incubation = progress with
                {
                    Steps = 0,
                    Ready = progress.Cycles == 0,
                    Cycles = (byte)Math.Max(0, progress.Cycles - BreedingRules.CyclesPerInterval(_game.Party))
                };
        }

        if (_slots[0] is null || _slots[1] is null || PendingEgg is not null)
            return;

        _pairSteps = unchecked((byte)(_pairSteps + 1));
        if (_pairSteps != byte.MaxValue || Compatibility is not > BreedingCompatibility.Incompatible ||
            _game.PlayerIdentity is not { } trainer || !TryParents(out var mother, out var father, out var species))
            return;

        var random = _game.Random;
        if ((ulong)random.Next32() * 100 >> 32 < (uint)Compatibility.Value)
        {
            if (species == SpeciesId.Illumise && (random.Next32() & 1) != 0)
                species = SpeciesId.Volbeat;
            if (!TryMoves(species, mother, father, out var moves))
                return;

            PartyPokemon child;
            do
            {
                child = SourceProgressionRules.CreateOrdinaryWild(species, 1, ref random);
            }
            while (_game.OwnsPokemon(child.Personality));

            var values = BreedingRules.InheritValues(child.Pokemon.IVs, mother.Pokemon.IVs, father.Pokemon.IVs, ref random);
            byte ball = mother.Pokemon.Species == father.Pokemon.Species && (random.Next32() & 1) != 0
                ? InheritedBall(father) : InheritedBall(mother);
            byte slot = child.AbilitySlot105!.Value;
            if (mother.AbilitySlot105 is byte inherited && AvailableAbility(species, inherited) &&
                random.Next16() * 100 / 65536 < (inherited == 2 ? 60 : 80))
                slot = inherited;

            PendingEgg = new(child.Personality, species, trainer.OriginalTrainerId, values, slot, ball, moves);
        }
        _game.Random = random;
    }

    private static bool AvailableAbility(SpeciesId species, byte slot)
    {
        var abilities = SpeciesCatalog.Get(species).Abilities;
        return slot < abilities.Count && abilities[slot] != 0;
    }

    private static byte InheritedBall(PartyPokemon member) => member.Origin005?.BallId switch
    {
        (byte)ItemId.GreatBall or (byte)ItemId.UltraBall or (byte)ItemId.PremierBall => member.Origin005.BallId,
        _ => (byte)ItemId.PokeBall
    };

    private bool TryParents(out PartyPokemon mother, out PartyPokemon father, out SpeciesId species)
    {
        var first = _slots[0]!.Pokemon;
        var second = _slots[1]!.Pokemon;
        mother = BreedingRules.SpeciesParent(first, second)!;
        father = ReferenceEquals(mother, first) ? second : first;
        species = BreedingRules.Find(mother.Pokemon.Species)!.Offspring.GetValueOrDefault();
        return species != 0;
    }

    public bool CanProduceEgg
    {
        get
        {
            return Compatibility is > BreedingCompatibility.Incompatible &&
                TryParents(out var mother, out var father, out var species) &&
                TryMoves(species, mother, father, out _) &&
                (species != SpeciesId.Illumise || TryMoves(SpeciesId.Volbeat, mother, father, out _));
        }
    }

    private static bool TryMoves(SpeciesId species, PartyPokemon mother, PartyPokemon father,
        out IReadOnlyList<ushort> moves)
    {
        moves = [];
        try
        {
            var initial = SourceProgressionRules.InitialMoves(species, 1).Select(move => (ushort)move);
            var learnset = SourceProgressionRules.Learnset(species);
            var shared = father.Moves.Where(move => mother.Moves.Any(other => other.MoveId == move.MoveId) &&
                learnset.Any(learn => (int)learn.Move == move.MoveId));
            var inherited = BreedingRules.Find(species)!.EggMoves;
            var family = father.Moves.Concat(mother.Moves).Where(move => inherited.Contains((ushort)move.MoveId));
            var known = initial.Concat(shared.Concat(family).Select(move => (ushort)move.MoveId)).Distinct().TakeLast(4).ToArray();
            if (!Playable(species, known))
                return false;
            moves = Array.AsReadOnly(known);
            return true;
        }
        catch (Exception error) when (error is KeyNotFoundException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    private static bool Playable(SpeciesId species, IReadOnlyList<ushort> moves)
    {
        _ = SourceProgressionRules.Yield(species);
        if (SpeciesCatalog.Get(species).PerfectIVCount != 0)
            return false;
        foreach (ushort id in moves)
        {
            var move = (MoveId)id;
            if (!MoveCatalog.TryGet(move, out _) || !BattleState.HasPrimaryHandler(move))
                return false;
            _ = BattleSourceRules.Priority(move);
            _ = SourceCriticalRules.Move(move);
        }
        return true;
    }

    internal PartyPokemon? PrepareHatch(string name, byte gender, ushort location)
    {
        if (Incubation is not { Ready: true, Egg: var egg } || _game.Party.Count >= PartyState.MaxPartySize)
            return null;

        var species = SpeciesCatalog.Get(egg.Species);
        var pokemon = new PersistentPokemon(egg.Species, 1, ExperienceTables.For(species.GrowthRate, 1),
            (NatureId)(egg.Personality % 25), egg.Values, default, checked((ushort)species.Abilities[egg.AbilitySlot]));
        var moves = egg.Moves.Select(id =>
        {
            byte pp = MoveCatalog.Get((MoveId)id).Pp;
            return new MoveState(id, pp, pp);
        });
        var child = PartyPokemon.Create(egg.Personality, pokemon, moves) with
        {
            AbilitySlot105 = egg.AbilitySlot,
            OriginalTrainerId = egg.TrainerId,
            Origin005 = new PokemonOrigin(name, gender, 1, location, 3, egg.Ball, 120, 0, 0, false, false) { Hatched = true },
            Pokerus = 0
        };
        return child.Validate();
    }

    internal void Hatch(PartyPokemon child)
    {
        if (Incubation is not { Ready: true } ready || ready.Egg.Personality != child.Personality)
            throw new InvalidOperationException("The egg is no longer ready to hatch.");
        PartyAcquisition.Add(_game, child);
        Incubation = null;
    }
}
