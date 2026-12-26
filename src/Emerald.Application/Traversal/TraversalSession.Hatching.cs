using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private bool TryHatchEgg()
    {
        if (!IsCampaign || GameState.DayCare.Incubation is not { Ready: true } || FieldInputBlocked() ||
            Events is not { IsActive: false, RequiresNeutralInput: false } events || Party.Count >= PartyState.MaxPartySize)
            return false;

        ushort location = CampaignSummaryMetadata.Instance.LocationId(Catalogue.Find(_world.CurrentMap)) ?? ushort.MaxValue;
        var child = GameState.DayCare.PrepareHatch(PlayerName, (byte)PlayerGender, location);
        if (child is null || !events.ShowHatch(SpeciesCatalog.Get(child.Pokemon.Species).Name))
            return false;

        GameState.DayCare.Hatch(child);
        return true;
    }
}

public sealed partial class WorldEventSession
{
    internal bool ShowHatch(string species)
    {
        const string id = "Field_EggHatch";
        const string source = "campaign://hatching";
        string text = $"Oh! The Egg hatched!\n{species} joined your party!";
        _dialogue.FieldNotice = new(1, id, source, 0, new string('0', 64), text, text, []);
        EventOperation[] steps =
        [
            new(EventOpCode.LockAll), new(EventOpCode.Message, id), new(EventOpCode.CloseMessage),
            new(EventOpCode.ReleaseAll), new(EventOpCode.End)
        ];
        return Begin(id, null, "Egg", fieldProgram: new(id, "campaign", source, 0, new string('0', 64), steps, [])).Accepted;
    }
}
