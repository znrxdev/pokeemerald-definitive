namespace Emerald.Core;

public sealed record InventoryStack(ItemId Item, ushort Quantity)
{
    // Each owner checks capacity and pocket restrictions before modifying any slot.
    internal static void Fill(List<InventoryStack> stacks, ItemId item, ushort quantity, ushort maximum)
    {
        int remaining = quantity;
        for (int i = 0; i < stacks.Count && remaining > 0; i++)
        {
            if (stacks[i].Item != item)
                continue;
            int added = Math.Min(maximum - stacks[i].Quantity, remaining);
            stacks[i] = stacks[i] with
            {
                Quantity = (ushort)(stacks[i].Quantity + added)
            };
            remaining -= added;
        }
        while (remaining > 0)
        {
            int added = Math.Min(maximum, remaining);
            stacks.Add(new(item, (ushort)added));
            remaining -= added;
        }
    }
}

public sealed record InventoryCheckpoint(int DistinctItemCapacity, Dictionary<ItemId, ushort> Items)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SourcePocketProfile133
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public InventoryStack[]? SourceStacks008
    {
        get; init;
    }
}

public sealed class InventoryState
{
    private readonly Dictionary<ItemId, ushort> _counts = [];
    private readonly List<InventoryStack> _stacks = [];
    private readonly List<ItemId> _slotOrder = [];

    public const int DefaultDistinctItemCapacity = 30;
    public int DistinctItemCapacity
    {
        get;
    }

    public InventoryState(int distinctItemCapacity = DefaultDistinctItemCapacity)
    {
        if (distinctItemCapacity < 1)
            throw new ArgumentOutOfRangeException(nameof(distinctItemCapacity));
        DistinctItemCapacity = distinctItemCapacity;
    }

    public ushort Count(ItemId item) => _counts.TryGetValue(item, out var count) ? count : (ushort)0;

    public bool CanAdd(ItemId item, ushort amount)
    {
        if (UsesSourcePockets)
            return CanAddToPockets(item, amount);
        if (amount == 0)
            return true;
        if (ushort.MaxValue - Count(item) < amount)
            return false;
        return _counts.ContainsKey(item) || _counts.Count < DistinctItemCapacity;
    }

    public bool TryAdd(ItemId item, ushort amount)
    {
        if (UsesSourcePockets)
            return AddToPockets(item, amount);
        if (!CanAdd(item, amount))
            return false;
        if (amount == 0)
            return true;
        var current = Count(item);
        if (current == 0)
            _slotOrder.Add(item);
        _counts[item] = (ushort)(current + amount);
        return true;
    }

    public bool TryRemove(ItemId item, ushort amount)
    {
        if (UsesSourcePockets)
            return RemoveFromPockets(item, amount);
        if (amount == 0)
            return true;
        var current = Count(item);
        if (current < amount)
            return false;
        var remaining = (ushort)(current - amount);
        if (remaining == 0)
        {
            _counts.Remove(item);
            _slotOrder.Remove(item);
        }
        else
            _counts[item] = remaining;
        return true;
    }

    public IReadOnlyDictionary<ItemId, ushort> Snapshot()
        => _slotOrder.ToDictionary(item => item, item => _counts[item]);

    public InventoryCheckpoint CaptureCheckpoint() => new(DistinctItemCapacity, new(Snapshot()))
    {
        SourcePocketProfile133 = UsesSourcePockets ? BagPocketRules.Fingerprint(_counts.Keys) : null,
        SourceStacks008 = RequiresStackSave ? StackSnapshot().ToArray() : null
    };
    public static InventoryState FromCheckpoint(InventoryCheckpoint checkpoint)
    {
        if (checkpoint.SourcePocketProfile133 is not null)
            return RestorePockets(checkpoint);
        if (checkpoint.DistinctItemCapacity < 1 || checkpoint.Items is null)
            throw new InvalidDataException("Invalid checkpoint inventory capacity/stacks.");
        var inventory = new InventoryState(checkpoint.DistinctItemCapacity);
        foreach (var (item, count) in checkpoint.Items)
            if (!ItemCatalog.IsDefined(item) || count == 0 || !inventory.TryAdd(item, count))
                throw new InvalidDataException("Invalid checkpoint inventory stack/capacity.");
        return inventory;
    }

    public bool RequiresStackSave { get; private set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UsesSourcePockets { get; private init; }
    /// <summary>New explicit empty ordinary bag; never infer native slot state
    /// from a legacy bag. Metadata-only stored IDs do not acquire item effects.</summary>
    public static InventoryState CreateSourcePockets() => new() { UsesSourcePockets = true };
    private bool CanAddToPockets(ItemId item, ushort amount)
    {
        if ((ushort)item == 0)
            return false;
        if (amount == 0)
        {
            _ = BagPocketRules.Pocket(item);
            return true;
        }
        return FreeSpaceForItem(item) >= amount;
    }

    public int FreeSpaceForItem(ItemId item)
    {
        int current = Count(item);
        if (!UsesSourcePockets)
            return current > 0 || _counts.Count < DistinctItemCapacity ? ushort.MaxValue - current : 0;

        string pocket = BagPocketRules.Pocket(item);
        int used = _stacks.Count(stack => BagPocketRules.Pocket(stack.Item) == pocket);
        int empty = Math.Max(0, BagPocketRules.Capacity(pocket) - used);
        int maximum = BagPocketRules.Maximum;
        if (BagPocketRules.SingleStack(pocket))
            return current > 0 || empty > 0 ? maximum - current : 0;
        return empty * maximum + _stacks.Where(stack => stack.Item == item).Sum(stack => maximum - stack.Quantity);
    }
    private static InventoryState RestorePockets(InventoryCheckpoint checkpoint)
    {
        if (!BagPocketRules.Accepts(checkpoint) || checkpoint.DistinctItemCapacity != DefaultDistinctItemCapacity || checkpoint.Items is null)
            throw new InvalidDataException("Source bag checkpoint profile is missing or differs.");
        var inventory = CreateSourcePockets();
        if (checkpoint.SourceStacks008 is { } physical)
        {
            inventory.RestoreStacks(physical);
            if (!inventory.Snapshot().OrderBy(pair => pair.Key).SequenceEqual(checkpoint.Items.OrderBy(pair => pair.Key)))
                throw new InvalidDataException("Physical BAG stacks differ from their aggregate quantities.");
            inventory.RequiresStackSave = true;
            return inventory;
        }
        foreach (var (item, count) in checkpoint.Items)
        {
            if (count == 0 || count > BagPocketRules.Maximum)
                throw new InvalidDataException("Source single-stack checkpoint quantity is invalid.");
            if (!inventory.TryAdd(item, count))
                throw new InvalidDataException("Source pocket checkpoint capacity is invalid.");
        }
        return inventory;
    }

    /// <summary>The ordinary bag's physical piles. Legacy bags keep their
    /// existing one-row representation. The list is a detached snapshot.</summary>
    public IReadOnlyList<InventoryStack> StackSnapshot() => UsesSourcePockets
        ? _stacks.ToArray()
        : _slotOrder.Select(item => new InventoryStack(item, _counts[item])).ToArray();

    public IReadOnlyList<InventoryStack> PocketStacks(string pocket) =>
        StackSnapshot().Where(stack => BagPocketRules.Pocket(stack.Item) == pocket).ToArray();

    private void RefreshPocketTotals()
    {
        _counts.Clear();
        _slotOrder.Clear();
        foreach (var stack in _stacks)
        {
            if (!_counts.ContainsKey(stack.Item))
                _slotOrder.Add(stack.Item);
            _counts[stack.Item] = checked((ushort)(Count(stack.Item) + stack.Quantity));
        }
        if (_stacks.Count != _counts.Count)
            RequiresStackSave = true;
    }

    private bool AddToPockets(ItemId item, ushort amount)
    {
        if (!CanAddToPockets(item, amount))
            return false;
        if (amount == 0)
            return true;
        InventoryStack.Fill(_stacks, item, amount, BagPocketRules.Maximum);
        RefreshPocketTotals();
        return true;
    }

    private bool RemoveFromPockets(ItemId item, ushort amount, int? preferredPocketSlot = null)
    {
        if ((ushort)item == 0 || Count(item) < amount)
            return false;
        string pocket = BagPocketRules.Pocket(item);
        if (amount == 0)
            return true;
        var matching = Enumerable.Range(0, _stacks.Count)
            .Where(index => _stacks[index].Item == item).ToList();
        if (preferredPocketSlot is { } selected)
        {
            var positions = Enumerable.Range(0, _stacks.Count)
                .Where(index => BagPocketRules.Pocket(_stacks[index].Item) == pocket).ToArray();
            if (selected < 0 || selected >= positions.Length || _stacks[positions[selected]].Item != item)
                return false;
            matching.Remove(positions[selected]);
            matching.Insert(0, positions[selected]);
        }
        int remaining = amount;
        foreach (int index in matching)
        {
            var stack = _stacks[index];
            int removed = Math.Min(remaining, stack.Quantity);
            _stacks[index] = stack with
            {
                Quantity = (ushort)(stack.Quantity - removed)
            };
            remaining -= removed;
            if (remaining == 0)
                break;
        }
        _stacks.RemoveAll(stack => stack.Quantity == 0);
        RefreshPocketTotals();
        return true;
    }

    public bool TryRemovePocketStack(string pocket, int slot, ushort amount)
    {
        var rows = PocketStacks(pocket);
        if (slot < 0 || slot >= rows.Count || amount > rows[slot].Quantity)
            return false;
        return UsesSourcePockets ? RemoveFromPockets(rows[slot].Item, amount, slot) : TryRemove(rows[slot].Item, amount);
    }

    public void ReorderSourceStacks(string pocket, IReadOnlyList<int> order)
    {
        if (!UsesSourcePockets)
            throw new InvalidOperationException("Physical pocket order needs a source bag.");
        var positions = Enumerable.Range(0, _stacks.Count)
            .Where(index => BagPocketRules.Pocket(_stacks[index].Item) == pocket).ToArray();
        if (!order.Order().SequenceEqual(Enumerable.Range(0, positions.Length)))
            throw new InvalidOperationException("Pocket order must be a permutation of physical slots.");
        var prior = positions.Select(index => _stacks[index]).ToArray();
        for (int i = 0; i < positions.Length; i++)
            _stacks[positions[i]] = prior[order[i]];
        RefreshPocketTotals();
    }

    public void RestoreStacks(IReadOnlyList<InventoryStack> stacks)
    {
        if (!UsesSourcePockets || stacks is null || stacks.Count > 500 ||
            stacks.Any(stack => stack is null || (ushort)stack.Item == 0 || stack.Quantity is 0 or > 999))
            throw new InvalidDataException("Invalid ordinary BAG physical stacks.");
        foreach (var group in stacks.GroupBy(stack => BagPocketRules.Pocket(stack.Item)))
        {
            if (group.Count() > BagPocketRules.Capacity(group.Key) ||
                BagPocketRules.SingleStack(group.Key) &&
                group.Select(stack => stack.Item).Distinct().Count() != group.Count())
                throw new InvalidDataException("Physical BAG exceeds source pocket capacity.");
        }
        _stacks.Clear();
        _stacks.AddRange(stacks);
        RequiresStackSave = true;
        RefreshPocketTotals();
    }

    public void RestoreCheckpointInPlace(InventoryCheckpoint checkpoint)
    {
        var restored = FromCheckpoint(checkpoint);
        if (restored.UsesSourcePockets != UsesSourcePockets ||
            restored.DistinctItemCapacity != DistinctItemCapacity)
            throw new InvalidDataException("The BAG owner cannot change capacity or profile during recovery.");
        _stacks.Clear();
        _stacks.AddRange(restored._stacks);
        _counts.Clear();
        foreach (var pair in restored._counts)
            _counts.Add(pair.Key, pair.Value);
        _slotOrder.Clear();
        _slotOrder.AddRange(restored._slotOrder);
        RequiresStackSave = restored.RequiresStackSave;
    }
}
