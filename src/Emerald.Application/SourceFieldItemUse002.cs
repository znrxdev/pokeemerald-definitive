using Emerald.Core;
using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

/// <summary>Transient bag task over the existing inventory and World variables.</summary>
internal sealed class SourceFieldItemUse002(WorldState world,ApplicationGameState state,SourceSoundService sounds)
{
    private int _ticks;
    private bool _sounded;
    public bool Pending {get;private set;}

    public string RejectUnavailableFieldUse(ItemId item)
    {
        if(Pending || state.Inventory.Count(item)==0)
            throw new InvalidOperationException("The field item no longer owns a valid bag selection.");
        if(item==ItemId.EscapeRope)
        {
            using var header=JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
            if(header.RootElement.TryGetProperty("allow_escaping", out var escape) && escape.GetBoolean())
                throw new NotSupportedException("Escape-enabled maps require the source Dig/Escape destination and animation contract; no item or World state changed.");
        }
        else if(!SourceFieldItemText002.IsBattleOnly(item))
            throw new ArgumentOutOfRangeException(nameof(item));
        return SourceFieldItemText002.DadsAdvice(world.PlayerName);
    }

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
