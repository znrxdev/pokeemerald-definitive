namespace Emerald.Core;

/// <summary>
/// Application-owned PC item slots. The source uses the ordinary pocket
/// insertion algorithm with POCKET_DUMMY: fifty physical stacks of at most 999,
/// including several stacks of one item. This owner does not contain Pokémon.
/// </summary>
public sealed class PcItemStorage
{
    public const int Capacity = 50;
    public const ushort StackMaximum = 999;
    private readonly List<InventoryStack> _slots = [];

    public int SlotCount => _slots.Count;
    public InventoryStack Get(int index) => _slots[index];
    public uint Count(ItemId item) => (uint)_slots.Where(s => s.Item == item).Sum(s => s.Quantity);
    public IReadOnlyList<InventoryStack> Snapshot() => Array.AsReadOnly(_slots.ToArray());

    private static bool KnownItem(ItemId item)
    {
        if ((ushort)item == 0)
            return false;
        try
        {
            _ = BagPocketRules.Pocket(item);
            return true;
        }
        catch (NotSupportedException) { return false; }
    }

    public bool CanAdd(ItemId item, ushort quantity)
    {
        if (!KnownItem(item) || quantity == 0)
            return false;
        int free = (Capacity - _slots.Count) * StackMaximum;
        free += _slots.Where(s => s.Item == item).Sum(s => StackMaximum - s.Quantity);
        return free >= quantity;
    }

    public bool TryAdd(ItemId item, ushort quantity)
    {
        if (!CanAdd(item, quantity))
            return false;
        InventoryStack.Fill(_slots, item, quantity, StackMaximum);
        return true;
    }

    public bool CanRemoveAt(int index, ushort quantity) => index >= 0 && index < _slots.Count
        && quantity > 0 && quantity <= _slots[index].Quantity;

    public bool TryRemoveAt(int index, ushort quantity)
    {
        if (!CanRemoveAt(index, quantity))
            return false;
        ushort remaining = (ushort)(_slots[index].Quantity - quantity);
        if (remaining == 0)
            _slots.RemoveAt(index);
        else
            _slots[index] = _slots[index] with
            {
                Quantity = remaining
            };
        return true;
    }

    public int MoveBefore(int source, int destination)
    {
        if (source < 0 || source >= _slots.Count)
            throw new ArgumentOutOfRangeException(nameof(source));
        if (destination < 0 || destination > _slots.Count)
            throw new ArgumentOutOfRangeException(nameof(destination));
        int inserted = destination > source ? destination - 1 : destination;
        if (inserted == source)
            return source;
        var stack = _slots[source];
        _slots.RemoveAt(source);
        _slots.Insert(inserted, stack);
        return inserted;
    }

    /// <summary>Validate all entries before publishing into the same owner.
    /// Duplicate item IDs are legal physical stacks; duplicate owners are not.</summary>
    public void RestoreInPlace(IEnumerable<InventoryStack> stacks)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        var restored = stacks.ToArray();
        if (restored.Length > Capacity || restored.Any(s => s is null || !KnownItem(s.Item)
            || s.Quantity == 0 || s.Quantity > StackMaximum))
            throw new InvalidDataException("Invalid source PC item slots.");
        _slots.Clear();
        _slots.AddRange(restored);
    }
}
