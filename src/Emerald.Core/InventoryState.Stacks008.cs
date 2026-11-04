namespace Emerald.Core;

public sealed record InventoryStack008(ItemId Item, ushort Quantity);

public sealed partial class InventoryState
{
    /// <summary>The ordinary bag's physical piles. Legacy bags keep their
    /// existing one-row representation. The list is a detached snapshot.</summary>
    public IReadOnlyList<InventoryStack008> StackSnapshot008() => UsesSourcePockets133
        ? _sourceStacks008.ToArray()
        : _slotOrder.Select(item => new InventoryStack008(item, _counts[item])).ToArray();

    public IReadOnlyList<InventoryStack008> PocketStacks008(string pocket) =>
        StackSnapshot008().Where(stack => SourceBagPocketRules133.Pocket(stack.Item) == pocket).ToArray();

    private void RefreshSourceTotals008()
    {
        _counts.Clear();
        _slotOrder.Clear();
        foreach (var stack in _sourceStacks008)
        {
            if (!_counts.ContainsKey(stack.Item)) _slotOrder.Add(stack.Item);
            _counts[stack.Item] = checked((ushort)(Count(stack.Item) + stack.Quantity));
        }
        if (_sourceStacks008.Count != _counts.Count) RequiresStackSave008 = true;
    }

    private bool AddSource008(ItemId item, ushort amount)
    {
        if (!CanAddSource133(item, amount)) return false;
        if (amount == 0) return true;
        // AddBagItem visits matching and empty slots in order. Occupied rows
        // are compacted, so matching piles are filled before the trailing empties.
        int remaining = amount;
        for (int i = 0; i < _sourceStacks008.Count && remaining > 0; i++)
        {
            var stack = _sourceStacks008[i];
            if (stack.Item != item) continue;
            int added = Math.Min(remaining, SourceBagPocketRules133.Maximum - stack.Quantity);
            _sourceStacks008[i] = stack with { Quantity = (ushort)(stack.Quantity + added) };
            remaining -= added;
        }
        while (remaining > 0)
        {
            ushort added = (ushort)Math.Min(remaining, SourceBagPocketRules133.Maximum);
            _sourceStacks008.Add(new(item, added));
            remaining -= added;
        }
        RefreshSourceTotals008();
        return true;
    }

    private bool RemoveSource008(ItemId item, ushort amount, int? preferredPocketSlot = null)
    {
        if ((ushort)item == 0 || Count(item) < amount) return false;
        string pocket = SourceBagPocketRules133.Pocket(item);
        if (amount == 0) return true;
        var matching = Enumerable.Range(0, _sourceStacks008.Count)
            .Where(index => _sourceStacks008[index].Item == item).ToList();
        if (preferredPocketSlot is {} selected)
        {
            var positions = Enumerable.Range(0, _sourceStacks008.Count)
                .Where(index => SourceBagPocketRules133.Pocket(_sourceStacks008[index].Item) == pocket).ToArray();
            if (selected < 0 || selected >= positions.Length || _sourceStacks008[positions[selected]].Item != item)
                return false;
            matching.Remove(positions[selected]);
            matching.Insert(0, positions[selected]);
        }
        int remaining = amount;
        foreach (int index in matching)
        {
            var stack = _sourceStacks008[index];
            int removed = Math.Min(remaining, stack.Quantity);
            _sourceStacks008[index] = stack with { Quantity = (ushort)(stack.Quantity - removed) };
            remaining -= removed;
            if (remaining == 0) break;
        }
        _sourceStacks008.RemoveAll(stack => stack.Quantity == 0);
        RefreshSourceTotals008();
        return true;
    }

    public bool TryRemovePocketStack008(string pocket, int slot, ushort amount)
    {
        var rows = PocketStacks008(pocket);
        if (slot < 0 || slot >= rows.Count || amount > rows[slot].Quantity) return false;
        return UsesSourcePockets133 ? RemoveSource008(rows[slot].Item, amount, slot) : TryRemove(rows[slot].Item, amount);
    }

    public void ReorderSourceStacks008(string pocket, IReadOnlyList<int> order)
    {
        if (!UsesSourcePockets133) throw new InvalidOperationException("Physical pocket order needs a source bag.");
        var positions = Enumerable.Range(0, _sourceStacks008.Count)
            .Where(index => SourceBagPocketRules133.Pocket(_sourceStacks008[index].Item) == pocket).ToArray();
        if (!order.Order().SequenceEqual(Enumerable.Range(0, positions.Length)))
            throw new InvalidOperationException("Pocket order must be a permutation of physical slots.");
        var prior = positions.Select(index => _sourceStacks008[index]).ToArray();
        for (int i = 0; i < positions.Length; i++) _sourceStacks008[positions[i]] = prior[order[i]];
        RefreshSourceTotals008();
    }

    public void RestoreStacks008(IReadOnlyList<InventoryStack008> stacks)
    {
        if (!UsesSourcePockets133 || stacks is null || stacks.Count > 500 ||
            stacks.Any(stack => stack is null || (ushort)stack.Item == 0 || stack.Quantity is 0 or > 999))
            throw new InvalidDataException("Invalid ordinary BAG physical stacks.");
        foreach (var group in stacks.GroupBy(stack => SourceBagPocketRules133.Pocket(stack.Item)))
        {
            if (group.Count() > SourceBagPocketRules133.Capacity(group.Key) ||
                SourceBagPocketRules133.SingleStack(group.Key) &&
                group.Select(stack => stack.Item).Distinct().Count() != group.Count())
                throw new InvalidDataException("Physical BAG exceeds source pocket capacity.");
        }
        _sourceStacks008.Clear();
        _sourceStacks008.AddRange(stacks);
        RequiresStackSave008 = true;
        RefreshSourceTotals008();
    }

    public void RestoreCheckpointInPlace008(InventoryCheckpoint104 checkpoint)
    {
        var restored = FromCheckpoint104(checkpoint);
        if (restored.UsesSourcePockets133 != UsesSourcePockets133 ||
            restored.DistinctItemCapacity != DistinctItemCapacity)
            throw new InvalidDataException("The BAG owner cannot change capacity or profile during recovery.");
        _sourceStacks008.Clear();
        _sourceStacks008.AddRange(restored._sourceStacks008);
        _counts.Clear();
        foreach (var pair in restored._counts) _counts.Add(pair.Key, pair.Value);
        _slotOrder.Clear();
        _slotOrder.AddRange(restored._slotOrder);
        RequiresStackSave008 = restored.RequiresStackSave008;
    }
}
