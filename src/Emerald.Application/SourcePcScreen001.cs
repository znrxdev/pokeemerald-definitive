using Emerald.World;

namespace Emerald.Application;

/// <summary>Source field_specials.c PC screen task: five flickers, timer==6
/// before increment. Nonblocking presentation; no inventory or random state.</summary>
internal sealed class SourcePcScreen001(WorldState world)
{
    private string? _map;
    private ushort _x,_y;
    private int _on,_off,_timer,_flickers;
    public bool Active {get;private set;}
    private bool _lit;
    private void Bind()
    {
        (_off,_on)=world.GetVar("VAR_0x8004") switch
        {0=>(4,5),1=>(0x25a,0x27f),2=>(0x259,0x27e),_=>throw new NotSupportedException("Unreviewed PC location.")};
        var p=world.Position;
        int dx=world.Facing==Facing.Left?-1:world.Facing==Facing.Right?1:0;
        if(world.Facing==Facing.Down)throw new NotSupportedException("PC screen effect requires a valid facing.");
        _x=checked((ushort)(p.X+dx));_y=checked((ushort)(p.Y-1));_map=p.Map;
        var map=world.Maps.Find(_map)!;
        if(map.Metatiles?.ContainsKey(_on)!=true||map.Metatiles.ContainsKey(_off)!=true)
            throw new NotSupportedException("Both original PC screen metatiles must be imported.");
        if(world.EffectiveCell(_map,_x,_y)?.MetatileId is not{} id||id!=_on&&id!=_off)
            throw new NotSupportedException("The source PC screen is not in front of the player.");
    }
    public void Start()
    {
        if(Active)return;
        Bind();_timer=_flickers=0;_lit=false;Active=true;
    }
    public void Tick()
    {
        if(!Active)return;
        if(_map!=world.CurrentMap){Active=false;return;}
        if(_timer==6)
        {
            _timer=0;_lit=!_lit;world.ApplySourceMetatile(_x,_y,_lit?_on:_off,true);
            if(++_flickers==5)Active=false;
        }
        _timer++;
    }
    public void TurnOff()
    {
        Bind();Active=false;_lit=false;world.ApplySourceMetatile(_x,_y,_off,true);
    }
}
