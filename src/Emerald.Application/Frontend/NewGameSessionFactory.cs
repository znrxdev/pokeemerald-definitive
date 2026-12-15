using Emerald.Core;
using Emerald.World;
using System.Security.Cryptography;
namespace Emerald.Application;

public sealed record NewGameInitialization(PlayerProfile Profile,DataDrivenEventProgram ResetMapFlags);

public sealed record InteriorStartupState(int PlayerGender, string[] Flags, string Profile, string[] SourceRules);

/// <summary>Edition NewGame boundary; source world/party/economy and OTID, not hardware timer emulation.</summary>
public sealed record NewGameRngTrace(uint EntropySeed,Sfc32State AfterIdentity,uint OriginalTrainerId,string Contract);

public static class NewGameSessionFactory
{
    public const string RngContract="edition-new-game-stream1-v1";
    public static TraversalSession Create(WorldMapCatalogue maps,EventContentCatalog content,PlayerProfile profile,
        DataDrivenEventProgram reset,IReadOnlyList<SourceMapScriptDefinition> scripts,SourceDoorCatalog doors,
        Func<WorldMap,WarpResourceStatus> resources,GameOptions? options=null,uint? testEntropySeed=null,WorldClock? clockState=null)
    {
        if(profile.Name.Length is <1 or >7||profile.Name.Any(c=>!char.IsLetterOrDigit(c))||!Enum.IsDefined(profile.Avatar))throw new ArgumentException("Use a supported 1..7 letter/digit source player name.");
        var map=maps.Find("MAP_INSIDE_OF_TRUCK")??throw new InvalidDataException("Original truck map unavailable.");
        if(map.Width!=5||map.Height!=5||map.Cell(2,2) is not{Collision:0})throw new InvalidDataException("Source truck center differs.");
        if(!content.SceneServicesEnabled||!content.MovementEnabled)throw new InvalidOperationException("Campaign scene capabilities are required.");
        uint seed=testEntropySeed??BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
        var state=new ApplicationGameState(new(),new Sfc32Random(seed).Capture(),new(3000),InventoryState.CreateSourcePockets());
        state.CampaignServices = new(state.Party) { Acquisition = CampaignAcquisitionState.Fresh() };
        state.RememberPokedexPreferences(new()); // ResetPokedex: Hoenn / numerical.
        state.RestoreRegisteredKeyItem((ItemId)0); // new_game.c: registeredItem = ITEM_NONE.
        state.Television=TelevisionState.NewGame(); // ClearTVShowData, no RNG.
        state.PcItems.RestoreInPlace([new(ItemId.Potion,1)]);
        state.BeginNewGamePlayerIdentity(seed);state.CompleteNewGamePlayerIdentity();
        state.NewGameTrace=new(seed,state.RandomState,state.PlayerIdentity!.OriginalTrainerId,RngContract);
        var pending=state.Random;
        var daily=CampaignDailyState.Initialize(ref pending);
        state.Random=pending;state.DailyState=daily.State;
        var session=new TraversalSession(maps,map.Id,2,2,Facing.Down,eventContent:content,warpResources:resources,gameState:state,
            trainers:TrainerCampaignConfiguration.SemanticV1(),newGame:new(profile,reset),mapScripts:scripts,doors:doors,options:options,clockState:clockState);
        session.InitializeDailyWorld(daily.Lottery);
        session.InitializeTelevisionWorld();
        return session;
    }
}
