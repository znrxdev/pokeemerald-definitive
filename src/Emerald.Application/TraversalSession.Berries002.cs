using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private int _berryFieldFrames002;
    private bool _berryTimeDeferred002;
    private bool BerryFieldOwnsTime002=>Events?.IsActive!=true && !WildOwnsInput && !RecoveryOwnsInput && Truck?.Snapshot.InputLocked!=true;
    private void TickBerryTime002()
    {
        // Battle borrows Application's stream. Do not interleave field yield
        // draws with committed combat actions or scripted temporary owners.
        if(!IsCampaign || !BerryFieldOwnsTime002) return;
        if(_berryTimeDeferred002 || ++_berryFieldFrames002>=8192)
        { _berryFieldFrames002=0; _berryTimeDeferred002=false; ProcessBerryTime002(); }
    }
    // field_specials.c InPokemonCenter uses this exact list, not an indoor
    // suffix heuristic (the League and communication rooms are included).
    private static readonly HashSet<string> BerryTimeDeferredMaps002=new(StringComparer.Ordinal)
    {
        "MAP_OLDALE_TOWN_POKEMON_CENTER_1F","MAP_DEWFORD_TOWN_POKEMON_CENTER_1F",
        "MAP_LAVARIDGE_TOWN_POKEMON_CENTER_1F","MAP_FALLARBOR_TOWN_POKEMON_CENTER_1F",
        "MAP_VERDANTURF_TOWN_POKEMON_CENTER_1F","MAP_PACIFIDLOG_TOWN_POKEMON_CENTER_1F",
        "MAP_PETALBURG_CITY_POKEMON_CENTER_1F","MAP_SLATEPORT_CITY_POKEMON_CENTER_1F",
        "MAP_MAUVILLE_CITY_POKEMON_CENTER_1F","MAP_RUSTBORO_CITY_POKEMON_CENTER_1F",
        "MAP_FORTREE_CITY_POKEMON_CENTER_1F","MAP_LILYCOVE_CITY_POKEMON_CENTER_1F",
        "MAP_MOSSDEEP_CITY_POKEMON_CENTER_1F","MAP_SOOTOPOLIS_CITY_POKEMON_CENTER_1F",
        "MAP_EVER_GRANDE_CITY_POKEMON_CENTER_1F","MAP_EVER_GRANDE_CITY_POKEMON_LEAGUE_1F",
        "MAP_BATTLE_FRONTIER_POKEMON_CENTER_1F","MAP_BATTLE_COLOSSEUM_2P","MAP_TRADE_CENTER",
        "MAP_RECORD_CORNER","MAP_BATTLE_COLOSSEUM_4P","MAP_UNDEFINED"
    };
    internal bool ProcessBerryTime002(CampaignClockStateV2? sampled=null)
    {
        if(!BerryFieldOwnsTime002) { _berryTimeDeferred002=true; return false; }
        if(!IsCampaign || Events?.ClockState is not {} clock || !clock.Configured ||
            !_world.HasFlag("FLAG_SYS_CLOCK_SET") || BerryTimeDeferredMaps002.Contains(_world.CurrentMap)) return false;
        sampled??=clock.Capture002();
        long minute=WorldClock.Minute002(sampled.AbsoluteSeconds);
        if(clock.LastBerryUpdateMinute002 is not {} previous || minute<=previous) return false;
        long elapsed=checked(minute-previous);
        var random=GameState.Random;
        var next=BerryGrowthRules002.AdvanceAll(_world.BerryPlots002,elapsed,ref random);
        // All potentially failing calculation/validation precedes the commit.
        _world.RestoreBerryPlots002(next); GameState.Random=random; clock.CommitBerryMinute002(minute);
        return true;
    }
}
