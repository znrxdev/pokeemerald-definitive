using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed class AuthoredPartyEvents(ApplicationGameState state) : IAuthoredPartyEvents
{
    public bool TryGiveItem(ushort item, ushort quantity) => state.Inventory.TryAdd((ItemId)item, quantity);
    public void HealParty() => state.HealPlayerParty005();
}
