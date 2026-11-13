namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private bool ExecuteTelevision002(string special)
    {
        Emerald.World.SourceTelevisionLowering002.ValidateContext(world);
        if (special == "IncrementWatchedTv002")
        {
            int count = world.GetVar("GAME_STAT_GAME_STAT_WATCHED_TV");
            world.SetVar("GAME_STAT_GAME_STAT_WATCHED_TV", Math.Min(count + 1, 0xFFFFFF));
            return true;
        }
        int parent = world.GetVar("VAR_TEMP_3");
        if (parent == 0)
        {
            var random = state.Random;
            parent = random.Next16() % 2 != 0 ? 1 : 2;
            world.SetVar("VAR_TEMP_3", parent);
            state.Random = random;
        }
        string name = parent == 1 || parent > 2 && parent % 2 == 0 ? "MOM" : "DAD";
        world.SetTextVariable("STR_VAR_1", name);
        return true;
    }
}
