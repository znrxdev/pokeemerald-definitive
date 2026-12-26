using Emerald.Core;

namespace Emerald.Application;

public sealed record SavedBreeding(byte PairSteps, DayCareEgg? Pending, EggIncubation? Carried);

public sealed partial class DayCareTraining
{
    internal SavedBreeding? CaptureBreeding()
    {
        if (_pairSteps == 0 && PendingEgg is null && Incubation is null)
            return null;
        var saved = new SavedBreeding(_pairSteps, PendingEgg, Incubation);
        ValidateBreeding(saved);
        return saved;
    }

    internal void RestoreBreeding(SavedBreeding saved)
    {
        ValidateBreeding(saved);
        _pairSteps = saved.PairSteps;
        PendingEgg = saved.Pending;
        Incubation = saved.Carried;
    }

    private void ValidateBreeding(SavedBreeding saved)
    {
        if (_game.CampaignServices is null || _game.PlayerIdentity is not { } trainer ||
            saved.PairSteps != 0 && _slots.Any(entry => entry is null))
            throw new InvalidDataException("Breeding requires campaign ownership and a valid pair clock.");

        if (saved.Carried is { } progress &&
            (progress.Egg is null || progress.Steps >= BreedingRules.CycleLength ||
             progress.Cycles > BreedingRules.Find(progress.Egg.Species)?.HatchCycles ||
             progress.Ready && (progress.Cycles != 0 || progress.Steps != 0)))
            throw new InvalidDataException("Invalid egg progress.");

        var occupied = new HashSet<uint>();
        foreach (var egg in new[] { saved.Pending, saved.Carried?.Egg }.OfType<DayCareEgg>())
        {
            if (egg.TrainerId != trainer.OriginalTrainerId || !occupied.Add(egg.Personality) ||
                _slots.Any(entry => entry?.Pokemon.Personality == egg.Personality) ||
                _game.Party.Slots.Any(member => member?.Personality == egg.Personality) ||
                _game.CampaignServices.Storage.Contains(egg.Personality) ||
                BreedingRules.Find(egg.Species)?.Offspring != egg.Species || !AvailableAbility(egg.Species, egg.AbilitySlot) ||
                egg.Ball is not ((byte)ItemId.PokeBall or (byte)ItemId.GreatBall or (byte)ItemId.UltraBall or (byte)ItemId.PremierBall) ||
                egg.Moves is not { Count: >= 1 and <= 4 } || egg.Moves.Distinct().Count() != egg.Moves.Count)
                throw new InvalidDataException("Invalid or duplicate Day Care egg.");

            try
            {
                egg.Values.Validate();
                var repertoire = Emerald.Battle.SourceProgressionRules.Learnset(egg.Species);
                if (egg.Moves.Any(id => !BreedingRules.Find(egg.Species)!.EggMoves.Contains(id) &&
                    !repertoire.Any(move => (ushort)move.Move == id)) || !Playable(egg.Species, egg.Moves))
                    throw new InvalidDataException("Unsupported egg moves.");
            }
            catch (Exception error) when (error is ArgumentException or KeyNotFoundException or NotSupportedException)
            {
                throw new InvalidDataException("Invalid Day Care offspring.", error);
            }
        }
    }
}
