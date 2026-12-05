using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private sealed record DeveloperLevelUp(EvolutionEntry105 Entry, PartyMoveLearningSession Learning);

    private DeveloperLevelUp? _developerLevelUp;

    public void RestoreDeveloperPartyHp() => UpdateDeveloperParty(member =>
        member.IsFainted || member.Origin005?.IsEgg == true ? member : member with { CurrentHp = member.MaxHp });

    public void UseDeveloperRareCandy(int slot)
    {
        RequireDeveloperField();
        if (DeveloperTrainingMember(slot) is not { IsFainted: false, Pokemon.Level: < 100 } member)
            throw new InvalidOperationException(DeveloperText.NoCandyTargets);
        if (GameState.Inventory.Count(ItemId.RareCandy) == 0)
            throw new InvalidOperationException(DeveloperText.NeedCandy);

        var pokemon = member.Pokemon;
        var growth = SpeciesCatalog.Get(pokemon.Species).GrowthRate;
        uint reward = checked(ExperienceTables.For(growth, (uint)pokemon.Level + 1) - pokemon.Experience);
        AwardDeveloperExperience(slot, member, reward, consumeRareCandy: true);
    }

    public void GiveDeveloperExperience(int slot, uint amount)
    {
        RequireDeveloperField();
        if (amount == 0) throw new ArgumentOutOfRangeException(nameof(amount), "Enter a positive EXP amount.");
        if (DeveloperTrainingMember(slot) is not { IsFainted: false, Pokemon.Level: < 100 } member)
            throw new InvalidOperationException("Choose a conscious party Pokémon below level 100.");

        var pokemon = member.Pokemon;
        uint maximum = ExperienceTables.For(SpeciesCatalog.Get(pokemon.Species).GrowthRate, 100);
        AwardDeveloperExperience(slot, member, Math.Min(amount, maximum - pokemon.Experience), consumeRareCandy: false);
    }

    /// <summary>Edits level and EXP directly while preserving moves and acquisition data.</summary>
    public void SetDeveloperLevel(int slot, byte level)
    {
        RequireDeveloperField();
        if (level is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(level), "Choose a level from 1 to 100.");
        var member = DeveloperTrainingMember(slot) ?? throw new InvalidOperationException("Choose a party Pokémon.");
        if (member.Origin005 is { } origin && level < origin.MetLevel)
            throw new InvalidOperationException($"Choose level {origin.MetLevel} or higher to preserve the Pokémon's met level.");

        var growth = SpeciesCatalog.Get(member.Pokemon.Species).GrowthRate;
        var pokemon = member.Pokemon with { Level = level, Experience = ExperienceTables.For(growth, level) };
        ushort maxHp = pokemon.CalculateStats().Hp;
        ushort hp = member.IsFainted ? (ushort)0 : (ushort)Math.Clamp(member.CurrentHp + maxHp - member.MaxHp, 1, maxHp);
        Party.SetSlot(slot, member with { Pokemon = pokemon, CurrentHp = hp });
    }

    private PartyPokemon? DeveloperTrainingMember(int slot) =>
        slot is >= 0 and < PartyState.MaxPartySize && Party.Slots[slot] is { } member && member.Origin005?.IsEgg != true
            ? member : null;

    private void AwardDeveloperExperience(int slot, PartyPokemon member, uint reward, bool consumeRareCandy)
    {
        var progression = ExperienceProgression.ApplyToPartyMember(member, reward);
        var updated = progression.Member.Validate();
        MoveLearningSession? learning = null;
        if (progression.LevelUpOccurred)
        {
            var known = member.Moves.Select(move => (MoveId)move.MoveId).ToArray();
            var eligible = SourceProgressionRules067.Learnset(member.Pokemon.Species)
                .Where(move => move.Level > progression.OldLevel && move.Level <= progression.NewLevel && !known.Contains(move.Move))
                .ToArray();
            foreach (var move in eligible) _ = MoveCatalog.Get(move.Move);
            learning = new(progression.OldLevel, progression.NewLevel, known, eligible);
        }

        if (consumeRareCandy && !GameState.Inventory.TryRemove(ItemId.RareCandy, 1))
            throw new InvalidOperationException(DeveloperText.NeedCandy);
        Party.SetSlot(slot, updated);
        if (!progression.LevelUpOccurred) return;

        var entry = new EvolutionEntry105(slot, member.Personality, member.Pokemon.Species, progression.OldLevel);
        if (learning?.PendingMove is not null)
            _developerLevelUp = new(entry, new(Party, slot, updated, learning));
        else
            QueueDeveloperEvolution(entry);
    }

    private void FinishDeveloperLevelUp()
    {
        if (_developerLevelUp is not { } training) return;
        _developerLevelUp = null;
        QueueDeveloperEvolution(training.Entry);
    }

    private void QueueDeveloperEvolution(EvolutionEntry105 entry) => QueueEvolution105(new(GameState, [entry]), () => { });
}
