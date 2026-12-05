using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public sealed record DeveloperPokemonSetup(SpeciesId Species, byte Level)
{
    public bool Shiny { get; init; }
    public BattleDisplayGender001? Gender { get; init; }
    public NatureId? Nature { get; init; } = NatureId.Hardy;
    public byte? AbilitySlot { get; init; }
    public IndividualValues IVs { get; init; } = IndividualValues.Max;
    public EffortValues EVs { get; init; }
    public byte? Friendship { get; init; }
    public IReadOnlyList<MoveId> Moves { get; init; } = [MoveId.Tackle];
    public ItemId? HeldItem { get; init; }
}

public sealed partial class TraversalSession
{
    public static IReadOnlyList<SpeciesData> DeveloperSpecies { get; } = Array.AsReadOnly(
        PokedexCatalog002.Original.National.Values.Where(entry => SpeciesCatalog.TryGetMetadata(entry.SpeciesId, out _))
            .Select(entry => (SpeciesId)entry.SpeciesId).Concat(Enum.GetValues<SpeciesId>()).Distinct()
            .Select(SpeciesCatalog.Get).OrderBy(species => species.Name, StringComparer.OrdinalIgnoreCase).ToArray());

    public static IReadOnlyList<MoveData> DeveloperMoves { get; } = Array.AsReadOnly(
        MoveCatalog.ValidatedMetadata.Keys.Select(id => (MoveId)id).Concat(Enum.GetValues<MoveId>()).Distinct()
            .Where(id => id != MoveId.Struggle && BattleState.HasPrimaryHandler(id) && MoveCatalog.TryGet(id, out _))
            .Select(MoveCatalog.Get).OrderBy(move => move.Name, StringComparer.OrdinalIgnoreCase).ToArray());

    public static IReadOnlyList<BattleDisplayGender001> DeveloperGenders(SpeciesData species) => species.GenderRatio switch
    {
        0 => [BattleDisplayGender001.Male],
        254 => [BattleDisplayGender001.Female],
        255 => [BattleDisplayGender001.Genderless],
        _ => [BattleDisplayGender001.Male, BattleDisplayGender001.Female]
    };

    public bool AddDeveloperPokemon(DeveloperPokemonSetup setup)
    {
        RequireDeveloperField();
        if (Party.Count == PartyState.MaxPartySize && !GameState.CampaignServices005!.Storage.TryFindFree(out _))
            throw new InvalidOperationException(DeveloperText.PcFull);
        return PlaceDeveloperPokemon(CreateConfiguredPokemon(setup));
    }

    public void EditDeveloperPokemon(int slot, DeveloperPokemonSetup setup)
    {
        RequireDeveloperField();
        if ((uint)slot >= PartyState.MaxPartySize || Party.Slots[slot] is not { } member ||
            member.Origin005?.IsEgg == true || member.Pokemon.Species != setup.Species || member.Pokemon.Level != setup.Level)
            throw new InvalidOperationException(DeveloperText.NeedPartyMember);

        var species = SpeciesCatalog.Get(setup.Species);
        ValidatePokemonSetup(setup.HeldItem == member.HeldItem ? setup with { HeldItem = null } : setup, species);
        var pokemon = member.Pokemon with
        {
            Nature = setup.Nature ?? member.Pokemon.Nature, IVs = setup.IVs, EVs = setup.EVs,
            AbilityId = setup.AbilitySlot is byte abilitySlot ? (ushort)species.Abilities[abilitySlot] : member.Pokemon.AbilityId
        };
        var moves = setup.Moves.Select(move =>
            member.Moves.FirstOrDefault(old => old.MoveId == (int)move) is { MoveId: > 0 } old
                ? old : ConfiguredMove(move)).ToArray();
        var origin = member.Origin005;
        if (origin is not null && setup.Friendship is byte friendship)
            origin = origin with { Friendship = friendship };
        var updated = (member with
        {
            Pokemon = pokemon,
            CurrentHp = Math.Min(member.CurrentHp, pokemon.CalculateStats().Hp),
            Moves = Array.AsReadOnly(moves), Origin005 = origin,
            AbilitySlot105 = setup.AbilitySlot ?? member.AbilitySlot105,
            AbilitySlotMask107 = setup.AbilitySlot is null ? member.AbilitySlotMask107 : null
        }).Validate();

        if (setup.HeldItem != member.HeldItem)
        {
            var result = new CampaignItemServices001(GameState).ChangeHeld005(slot, null, setup.HeldItem);
            if (!result.Accepted) throw new InvalidOperationException(result.Reason.Replace('\n', ' '));
            updated = updated with { HeldItem = setup.HeldItem, HeldMail002 = null };
        }
        Party.UpdateSlot(slot, _ => updated);
    }

    public void StartDeveloperEncounter(DeveloperPokemonSetup setup, CampaignBattleTerrain002 terrain = CampaignBattleTerrain002.Grass)
    {
        RequireDeveloperField();
        if (Party.UsableSlots().Count == 0) throw new InvalidOperationException(DeveloperText.NeedUsableParty);
        if (!Enum.IsDefined(terrain)) throw new ArgumentOutOfRangeException(nameof(terrain));
        var before = GameState.CaptureBattleRollback();
        try
        {
            var enemy = CreateConfiguredPokemon(setup);
            ushort origin = CampaignSummaryMetadata005.Instance.LocationId(Catalogue.Find(_world.CurrentMap)) ?? 0;
            BeginFieldEncounter(enemy, terrain, origin);
        }
        catch
        {
            GameState.RestoreBattleRollback(before);
            WildBattle = null;
            WildMenu = null;
            throw;
        }
    }

    private PartyPokemon CreateConfiguredPokemon(DeveloperPokemonSetup setup)
    {
        var species = SpeciesCatalog.Get(setup.Species);
        ValidatePokemonSetup(setup, species);
        var owner = GameState.PlayerIdentity ?? throw new InvalidOperationException(DeveloperText.NeedPlayerIdentity);
        byte ability = setup.AbilitySlot ?? (byte)Enumerable.Range(0, species.Abilities.Count).First(index => species.Abilities[index] != 0);
        var moves = setup.Moves.Select(ConfiguredMove).ToArray();
        uint personality;
        do { personality = GameState.Random.Next32(); }
        while (setup.Gender is { } gender && BattleCardData001.Gender(personality, species.GenderRatio) != gender ||
            Party.Slots.Any(member => member?.Personality == personality) ||
            GameState.CampaignServices005!.Storage.Contains(personality));
        var pokemon = new PersistentPokemon(setup.Species, setup.Level, ExperienceTables.For(species.GrowthRate, setup.Level),
            setup.Nature ?? (NatureId)(personality % 25), setup.IVs, setup.EVs, (ushort)species.Abilities[ability]);
        return (PartyPokemon.Create(personality, pokemon, moves, heldItem: setup.HeldItem) with
        {
            OriginalTrainerId = owner.OriginalTrainerId,
            AbilitySlot105 = ability,
            Pokerus = 0,
            Origin005 = new(PlayerName, (byte)PlayerGender, setup.Level, 0, 3, 1, setup.Friendship ?? species.Friendship,
                0, 0, false, setup.Shiny != PokemonAppearanceRules002.IsShiny(personality, owner.OriginalTrainerId, false))
        }).Validate();
    }

    private static void ValidatePokemonSetup(DeveloperPokemonSetup setup, SpeciesData species)
    {
        if (setup.Level is < 1 or > 100 || setup.Nature is { } nature && !Enum.IsDefined(nature) ||
            setup.AbilitySlot is byte slot && (slot >= species.Abilities.Count || species.Abilities[slot] == 0) ||
            setup.Gender is { } gender && !DeveloperGenders(species).Contains(gender))
            throw new InvalidOperationException(DeveloperText.InvalidPokemonSetup);
        setup.IVs.Validate();
        setup.EVs.Validate();
        if (setup.Moves.Count is < 1 or > 4 || setup.Moves.Distinct().Count() != setup.Moves.Count ||
            setup.Moves.Any(move => move == MoveId.Struggle || !BattleState.HasPrimaryHandler(move)))
            throw new InvalidOperationException(DeveloperText.InvalidPokemonMoves);
        if (setup.HeldItem is { } item && !CanDeveloperHoldItem(item))
            throw new InvalidOperationException(DeveloperText.InvalidHeldItem);
    }

    private static MoveState ConfiguredMove(MoveId move)
    {
        byte pp = MoveCatalog.Get(move).Pp;
        return new((int)move, pp, pp);
    }
}
