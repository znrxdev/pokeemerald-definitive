using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    public WallyTutorialSession002 WallyTutorial002 {get;}=new(state,sounds);
    private bool ExecuteWally002(string execution,string special)
    {
        if(!world.IsFreshNewGame || state.PlayerIdentity is null)
            throw new NotSupportedException("Wally's source scene requires the initialized campaign owner.");
        switch(special)
        {
            case "SavePlayerParty":
                if(world.Position!=new MapPosition("MAP_PETALBURG_CITY",15,9) ||
                    world.GetVar("VAR_PETALBURG_CITY_STATE")!=2 || world.GetVar("VAR_PETALBURG_GYM_STATE")!=1 ||
                    world.HasFlag("FLAG_HIDE_PETALBURG_CITY_WALLY"))
                    throw new NotSupportedException("Wally's loan requires the original Norman exit and actor state.");
                WallyTutorial002.SavePlayerParty(execution);return true;
            case "LoadWallyZigzagoon":
                WallyTutorial002.LoadWallyZigzagoon(execution);return true;
            case "StartWallyTutorialBattle":
                if(world.Position!=new MapPosition("MAP_ROUTE102",5,5) || world.GetVar("VAR_PETALBURG_CITY_STATE")!=2 ||
                    world.GetVar("VAR_PETALBURG_GYM_STATE")!=1)
                    throw new NotSupportedException("Wally's tutorial requires its original connected route destination.");
                return WallyTutorial002.StartBattle(execution);
            case "LoadPlayerParty":
                WallyTutorial002.LoadPlayerParty(execution);return true;
            default:throw new NotSupportedException("Unreviewed tutorial special.");
        }
    }
}
