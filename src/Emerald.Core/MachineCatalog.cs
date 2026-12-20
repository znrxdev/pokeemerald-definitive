using System.Collections.Frozen;
using System.Text.Json;

namespace Emerald.Core;

/// <summary>Species compatibility is independent of current moves, level and bag ownership.</summary>
public sealed class MoveMachine
{
    private readonly FrozenSet<SpeciesId> _species;
    public ItemId Item { get; }
    public int MoveId { get; }
    public bool Consumable { get; }
    public bool IsHidden => MachineCatalog.IsHiddenMove(MoveId);

    internal MoveMachine(ItemId item, int moveId, bool consumable, SpeciesId[] species)
    {
        Item = item;
        MoveId = moveId;
        Consumable = consumable;
        _species = species.ToFrozenSet();
    }

    public bool CanTeach(SpeciesId species) => _species.Contains(species);
}

public static class MachineCatalog
{
    // Campaign items outside the battle engine's fixed ItemId roster.
    public const ItemId BulkUpTm = (ItemId)589;
    public const ItemId SludgeBombTm = (ItemId)617;
    public const ItemId CutHm = (ItemId)682;
    public const ItemId FlashHm = (ItemId)686;

    private sealed record Row(ItemId Item, int MoveId, bool Consumable, SpeciesId[] Species);
    private sealed record Profile(int[] HiddenMoves, Row[] Machines);
    private static readonly FrozenSet<int> HiddenMoves;
    private static readonly FrozenDictionary<ItemId, MoveMachine> Machines;

    static MachineCatalog()
    {
        using var stream = typeof(MachineCatalog).Assembly.GetManifestResourceStream("Emerald.Core.Data.move-machines.json")
            ?? throw new InvalidDataException("Missing machine rules.");
        var profile = JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty machine rules.");
        HiddenMoves = profile.HiddenMoves.ToFrozenSet();
        foreach (var row in profile.Machines)
        {
            if (BagPocketRules.Pocket(row.Item) != "POCKET_TM_HM" || row.MoveId <= 0 ||
                (row.Consumable && HiddenMoves.Contains(row.MoveId)) || row.Species.Length == 0)
                throw new InvalidDataException($"Invalid machine definition for {row.Item}.");
        }
        Machines = profile.Machines.ToFrozenDictionary(row => row.Item,
            row => new MoveMachine(row.Item, row.MoveId, row.Consumable, row.Species));
    }

    public static MoveMachine? Find(ItemId item) => Machines.GetValueOrDefault(item);

    // Protect all HMs even when their teaching item is not available in the current campaign.
    public static bool IsHiddenMove(int moveId) => HiddenMoves.Contains(moveId);
}
