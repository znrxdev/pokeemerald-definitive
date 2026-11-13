using Emerald.Core;

namespace Emerald.Application.Tests;

/// <summary>Explicit historical component template. Never called by product,
/// never a migration of an owner save. Preserves the pre-R68 codec oracles.</summary>
internal static class LegacyDailyFixture002
{
    internal static TraversalSession PreDailyNewGame(TraversalSession session)
    {
        if(session.Party.Count!=0||session.GameState.NewGameTrace is not {} trace)
            throw new InvalidOperationException("Expected the explicit empty NewGame component fixture.");
        var domain=session.CaptureGameSave();var variables=new Dictionary<string,int>(domain.World.Variables);
        foreach(string name in SourceDailyCalendarRules002.NumberOneThresholds.Keys.Concat(new[]{"VAR_DAYS","VAR_MIRAGE_RND_H",
            "VAR_MIRAGE_RND_L","VAR_POKELOT_RND1","VAR_POKELOT_RND2","VAR_POKELOT_PRIZE_ITEM",
            "VAR_FRONTIER_MANIAC_FACILITY","VAR_FRONTIER_GAMBLER_CHALLENGE",TraversalSession.TelevisionSteps002}))variables.Remove(name);
        var rng=trace.AfterIdentity;
        domain=domain with{World=domain.World with{Variables=variables},WorldRandom=new(rng.A,rng.B,rng.C,rng.Counter,rng.Stream)};
        return session.CreateGameSaveCandidate(domain,session.GameState.PlayerIdentity,services:session.CaptureCampaignServices005(),
            acquisition:session.GameState.CampaignServices005!.Acquisition006!.Capture(),stacks008:session.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:session.CaptureCampaignStateV2(),advanceBerryTime002:false,
            pokedexPreferences002:session.GameState.PokedexPreferences002,registeredKeyItem002:session.GameState.RegisteredKeyItem002);
    }
}
