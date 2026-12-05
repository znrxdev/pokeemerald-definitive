using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;

public partial class TraversalHost
{
    private void ShowDeveloperPokemon() => _developerFieldMenu!.ShowEntries(DeveloperText.Pokemon,
    [
        new(DeveloperText.AddPokemon, DeveloperText.AddPokemonDetails, () => ChooseDeveloperSpecies(
            species => ShowDeveloperPokemonEditor(new(species, 15), ShowDeveloperPokemon), ShowDeveloperPokemon)),
        new(DeveloperText.EditPokemon, DeveloperText.EditPokemonDetails, ShowDeveloperEditTargets)
    ], ShowDeveloperTools);

    private void ShowDeveloperEditTargets() => ShowDeveloperPartyTargets(DeveloperText.EditPokemon,
        DeveloperText.EditPokemonDetails, _ => true, ShowDeveloperPartyEditor, ShowDeveloperPokemon);

    private void ShowDeveloperPartyEditor(int slot, PartyPokemon member) =>
        ShowDeveloperPokemonEditor(new(member.Pokemon.Species, member.Pokemon.Level)
        {
            Nature = member.Pokemon.Nature, AbilitySlot = member.AbilitySlot105,
            IVs = member.Pokemon.IVs, EVs = member.Pokemon.EVs, Friendship = member.Origin005?.Friendship,
            HeldItem = member.HeldItem, Moves = member.Moves.Select(move => (MoveId)move.MoveId).ToArray()
        }, ShowDeveloperEditTargets, partySlot: slot);

    private void ChooseDeveloperSpecies(Action<SpeciesId> select, Action back) =>
        _developerFieldMenu!.ShowEntries(DeveloperText.PickSpecies, TraversalSession.DeveloperSpecies
            .Select(species => new DeveloperMenuEntry(species.Name, DeveloperText.PickSpeciesDetails,
                () => select(species.Id), species.Identifier)).ToArray(), back, filterable: true);

    private void ShowDeveloperPokemonEditor(DeveloperPokemonSetup setup, Action back, int? partySlot = null,
        CampaignBattleTerrain002? opponentTerrain = null)
    {
        var species = SpeciesCatalog.Get(setup.Species);
        bool editing = partySlot.HasValue;
        void Show(DeveloperPokemonSetup value) => ShowDeveloperPokemonEditor(value, back, partySlot, opponentTerrain);
        void Current() => Show(setup);
        void SelectTerrain() => _developerFieldMenu!.ShowEntries(DeveloperText.Terrain,
            Enum.GetValues<CampaignBattleTerrain002>().Select(terrain => new DeveloperMenuEntry(terrain.ToString(),
                DeveloperText.TerrainDetails, () => ShowDeveloperPokemonEditor(setup, back, partySlot, terrain))).ToArray(), Current);

        var entries = new List<DeveloperMenuEntry>();
        if (opponentTerrain is { } terrain)
            entries.Add(new(DeveloperText.BeginBattle, DeveloperText.BeginBattleDetails,
                () => TransferFromDeveloperMenu(() => _session.StartDeveloperEncounter(setup, terrain))));
        else if (partySlot is int slot)
            entries.Add(new(DeveloperText.ApplyPokemonChanges, DeveloperText.ApplyPokemonChangesDetails,
                () => ApplyDeveloperTool(() => _session.EditDeveloperPokemon(slot, setup), DeveloperText.PokemonUpdated)));
        else
            entries.Add(new(DeveloperText.AddToPartyOrPc, DeveloperText.AddPokemonDetails, () =>
            {
                bool boxed = _session.AddDeveloperPokemon(setup);
                _developerFieldMenu!.Status(DeveloperText.PokemonAdded(species.Name, boxed));
            }));

        if (!editing)
        {
            entries.Add(new(DeveloperText.Value(DeveloperText.Species, species.Name), DeveloperText.PickSpeciesDetails,
                () => ChooseDeveloperSpecies(id => Show(setup with
                {
                    Species = id, Gender = null, AbilitySlot = null, Friendship = null
                }), Current)));
            entries.Add(new(DeveloperText.Value(DeveloperText.LevelLabel, setup.Level), DeveloperText.DraftDetails,
                () => _developerFieldMenu!.ShowNumber(DeveloperText.LevelLabel, DeveloperText.NumberRange(1, 100), setup.Level,
                    1, 100, level => Show(setup with { Level = (byte)level }), Current)));
            entries.Add(new(DeveloperText.Value(DeveloperText.Appearance, setup.Shiny ? DeveloperText.Shiny : DeveloperText.Regular),
                DeveloperText.ShinyDetails, () => Show(setup with { Shiny = !setup.Shiny })));
            var genders = TraversalSession.DeveloperGenders(species);
            if (genders.Count > 1)
                entries.Add(new(DeveloperText.Value(DeveloperText.Gender, setup.Gender?.ToString() ?? DeveloperText.RandomGender),
                    DeveloperText.DraftDetails, () => _developerFieldMenu!.ShowEntries(DeveloperText.Gender,
                        new[] { new DeveloperMenuEntry(DeveloperText.RandomGender, DeveloperText.DraftDetails,
                            () => Show(setup with { Gender = null })) }.Concat(genders.Select(gender =>
                            new DeveloperMenuEntry(gender.ToString(), DeveloperText.DraftDetails,
                                () => Show(setup with { Gender = gender })))).ToArray(), Current)));
        }

        entries.Add(new(DeveloperText.Value(DeveloperText.Ability, setup.AbilitySlot is byte ability
                ? DeveloperAbilityName(species, ability) : DeveloperText.DefaultAbility), DeveloperText.DraftDetails,
            () => _developerFieldMenu!.ShowEntries(DeveloperText.Ability, species.Abilities
                .Select((id, index) => (id, index)).Where(ability => ability.id != 0)
                .Select(ability => new DeveloperMenuEntry(DeveloperAbilityName(species, ability.index), DeveloperText.DraftDetails,
                    () => Show(setup with { AbilitySlot = (byte)ability.index }))).ToArray(), Current)));
        entries.Add(new(DeveloperText.Value(DeveloperText.Moves, setup.Moves.Count), DeveloperText.ChangeMove,
            () => ShowDeveloperMoves(setup.Moves, moves => Show(setup with { Moves = moves }))));
        entries.Add(new(DeveloperText.Value(DeveloperText.HeldItem, setup.HeldItem is { } item
                ? CampaignItemServices001.Describe(item).Name : DeveloperText.None),
            editing ? DeveloperText.HeldPartyDetails : DeveloperText.HeldDraftDetails,
            () => ChooseDeveloperHeldItem(editing, item => Show(setup with { HeldItem = item }), Current)));
        if (opponentTerrain is { } currentTerrain)
            entries.Add(new(DeveloperText.Value(DeveloperText.Terrain, currentTerrain), DeveloperText.TerrainDetails, SelectTerrain));
        entries.Add(new(DeveloperText.Value(DeveloperText.Nature, setup.Nature ?? NatureId.Hardy), DeveloperText.DraftDetails,
            () => _developerFieldMenu!.ShowEntries(DeveloperText.Nature,
                Enum.GetValues<NatureId>().Select(nature => new DeveloperMenuEntry(nature.ToString(), DeveloperText.DraftDetails,
                    () => Show(setup with { Nature = nature }))).ToArray(), Current, filterable: true)));
        entries.Add(new(DeveloperText.IndividualValues, DeveloperText.IvDetails,
            () => ShowDeveloperStats(setup, effort: false, Show)));
        entries.Add(new(DeveloperText.EffortValues, DeveloperText.EvDetails,
            () => ShowDeveloperStats(setup, effort: true, Show)));
        if (!editing || setup.Friendship.HasValue)
            entries.Add(new(DeveloperText.Value(DeveloperText.Friendship, setup.Friendship ?? species.Friendship),
                DeveloperText.DraftDetails, () => _developerFieldMenu!.ShowNumber(DeveloperText.Friendship,
                    DeveloperText.NumberRange(0, byte.MaxValue), setup.Friendship ?? species.Friendship, 0, byte.MaxValue,
                    value => Show(setup with { Friendship = (byte)value }), Current)));
        _developerFieldMenu!.ShowEntries(DeveloperText.AtLevel(species.Name, setup.Level), entries, back);
    }

    private static string DeveloperAbilityName(SpeciesData species, int slot) =>
        CampaignSummaryMetadata005.Instance.Ability((ushort)species.Abilities[slot]).Name;

    private void ShowDeveloperMoves(IReadOnlyList<MoveId> moves, Action<IReadOnlyList<MoveId>> finish)
    {
        void Back() => finish(moves);
        var entries = moves.Select((move, index) => new DeveloperMenuEntry(
            MoveCatalog.TryGet(move, out var data) ? data.Name : move.ToString(), DeveloperText.ChangeMove,
            () => ChooseDeveloperMove(moves, index, finish))).ToList();
        if (moves.Count < 4)
            entries.Add(new(DeveloperText.AddMove, DeveloperText.MoveLimit, () => ChooseDeveloperMove(moves, moves.Count, finish)));
        _developerFieldMenu!.ShowEntries(DeveloperText.Moves, entries, Back, DeveloperText.InvalidPokemonMoves);
    }

    private void ChooseDeveloperMove(IReadOnlyList<MoveId> moves, int slot, Action<IReadOnlyList<MoveId>> finish)
    {
        var entries = TraversalSession.DeveloperMoves.Where(move => !moves.Contains(move.Id))
            .Select(move => new DeveloperMenuEntry(move.Name, DeveloperText.MoveDetails(move), () =>
            {
                var updated = moves.ToList();
                if (slot == updated.Count) updated.Add(move.Id);
                else updated[slot] = move.Id;
                ShowDeveloperMoves(updated, finish);
            })).ToList();
        if (slot < moves.Count && moves.Count > 1)
            entries.Insert(0, new(DeveloperText.RemoveMove, DeveloperText.MoveLimit,
                () => ShowDeveloperMoves(moves.Where((_, index) => index != slot).ToArray(), finish)));
        _developerFieldMenu!.ShowEntries(DeveloperText.ChangeMove, entries, () => ShowDeveloperMoves(moves, finish),
            filterable: true);
    }

    private void ChooseDeveloperHeldItem(bool fromBag, Action<ItemId?> select, Action back)
    {
        List<DeveloperMenuEntry> entries = [new(DeveloperText.None, DeveloperText.HeldDraftDetails, () => select(null))];
        entries.AddRange(_session.DeveloperBagItems().Where(item => TraversalSession.CanDeveloperHoldItem(item.Item) &&
                (!fromBag || _session.GameState.Inventory.Count(item.Item) > 0))
            .Select(item => new DeveloperMenuEntry(item.Name, item.Description.Replace('\n', ' '),
                () => select(item.Item), item.Pocket)));
        _developerFieldMenu!.ShowEntries(DeveloperText.HeldItem, entries, back, filterable: true);
    }

    private void ShowDeveloperStats(DeveloperPokemonSetup setup, bool effort, Action<DeveloperPokemonSetup> finish)
    {
        int[] values = effort
            ? [setup.EVs.Hp, setup.EVs.Attack, setup.EVs.Defense, setup.EVs.Speed, setup.EVs.SpecialAttack, setup.EVs.SpecialDefense]
            : [setup.IVs.Hp, setup.IVs.Attack, setup.IVs.Defense, setup.IVs.Speed, setup.IVs.SpecialAttack, setup.IVs.SpecialDefense];
        string title = effort ? DeveloperText.EffortValues : DeveloperText.IndividualValues;
        string details = effort ? DeveloperText.EvDetails : DeveloperText.IvDetails;
        void Edit(Stat stat)
        {
            int index = (int)stat;
            int max = effort ? Math.Min(255, 510 - values.Sum() + values[index]) : 31;
            _developerFieldMenu!.ShowNumber(DeveloperText.StatName(stat), details, values[index], 0, max, value =>
            {
                values[index] = value;
                var updated = effort
                    ? setup with { EVs = new((ushort)values[0], (ushort)values[1], (ushort)values[2], (ushort)values[3], (ushort)values[4], (ushort)values[5]) }
                    : setup with { IVs = new((byte)values[0], (byte)values[1], (byte)values[2], (byte)values[3], (byte)values[4], (byte)values[5]) };
                ShowDeveloperStats(updated, effort, finish);
            }, () => ShowDeveloperStats(setup, effort, finish));
        }
        _developerFieldMenu!.ShowEntries(title, Enum.GetValues<Stat>().Select(stat =>
            new DeveloperMenuEntry(DeveloperText.Value(DeveloperText.StatName(stat), values[(int)stat]),
                details, () => Edit(stat))).ToArray(), () => finish(setup));
    }
}
