using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed class EventPokemonNicknameSession(PartyState party)
{
    private sealed record Target(uint Personality, NicknameRequest Request);
    private Target? _target;
    private bool _submitted;

    public NicknameRequest? Request
    {
        get
        {
            if (_target is not { } target || FindSlot(target.Personality) is not int slot)
                return null;
            return target.Request.Slot == slot ? target.Request : target.Request with { Slot = slot };
        }
    }

    public EventPokemonNamingStatus Continue(string execution, uint? personality)
    {
        if (_target is { } target)
        {
            if (target.Request.ExecutionId != execution)
                throw new InvalidOperationException("Nickname continuation owner changed.");

            if (_submitted)
            {
                Cancel(execution);
                return EventPokemonNamingStatus.Complete;
            }

            if (FindSlot(target.Personality).HasValue)
                return EventPokemonNamingStatus.Waiting;

            Cancel(execution);
            return EventPokemonNamingStatus.Unavailable;
        }

        if (personality is not uint identity || FindSlot(identity) is not int slot)
            return EventPokemonNamingStatus.Unavailable;

        _target = new(identity, new(execution, slot, party.Slots[slot]!.Nickname ?? ""));
        return EventPokemonNamingStatus.Waiting;
    }

    public bool Submit(string execution, string? name)
    {
        if (_target is not { } target || target.Request.ExecutionId != execution ||
            _submitted || FindSlot(target.Personality) is not int slot)
            return false;

        if (name is not null)
        {
            try { NicknameRules.Validate(name); }
            catch (ArgumentException) { return false; }
            party.UpdateSlot(slot, member => member with { Nickname = name });
        }

        _submitted = true;
        return true;
    }

    public void Cancel(string execution)
    {
        if (_target?.Request.ExecutionId != execution)
            return;
        _target = null;
        _submitted = false;
    }

    private int? FindSlot(uint personality)
    {
        var slots = party.Slots;
        for (int slot = 0; slot < slots.Count; slot++)
            if (slots[slot] is { } member && member.Personality == personality && member.Origin005?.IsEgg != true)
                return slot;
        return null;
    }
}
