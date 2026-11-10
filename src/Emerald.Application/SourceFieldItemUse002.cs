using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Transient bag task over the existing inventory and World variables.</summary>
internal sealed class SourceFieldItemUse002(WorldState world,ApplicationGameState state,SourceSoundService sounds)
{
    private int _ticks;
    private bool _sounded;
    public bool Pending {get;private set;}

    public string? BeginRepel()
    {
        if(Pending)throw new InvalidOperationException("A field item already owns its task.");
        if(state.Inventory.Count(ItemId.Repel)==0)return "The item is no longer in the BAG.";
        if(world.GetVar("VAR_REPEL_STEP_COUNT")!=0)return "But the effects of a REPEL\nlingered from earlier.";
        _=sounds.Playback();
        _ticks=0;_sounded=false;Pending=true;
        return null;
    }

    public string? Tick()
    {
        if(!Pending)return null;
        if(!_sounded)
        {
            if(++_ticks<=7)return null;
            sounds.Play("field-repel002","SE_REPEL");
            _sounded=true;
            return null;
        }
        if(sounds.Playback().EffectsBusy)return null;
        Pending=false;
        if(world.GetVar("VAR_REPEL_STEP_COUNT")!=0 || !state.Inventory.TryRemove(ItemId.Repel,1))
            throw new InvalidOperationException("The field item changed before its source task completed.");
        world.SetVar("VAR_REPEL_STEP_COUNT",100);
        return world.PlayerName+" used the\nRepel.";
    }
}
