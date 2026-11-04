using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private FieldRegionMapOverlay008? _regionMapOverlay008;

    private bool HandleFieldRegionMap008(Key key,bool pressed)
    {
        var events=_session.Events;
        if(events?.FieldRegionMap008 is null)return false;
        Facing? direction=key switch{Key.Up=>Facing.Up,Key.Down=>Facing.Down,Key.Left=>Facing.Left,Key.Right=>Facing.Right,_=>null};
        if(direction is {} facing)events.SetRegionMapHeld008(facing,pressed);
        else if(pressed&&key is Key.Z or Key.X)events.CloseFieldRegionMap008();
        _held.Clear();
        return true;
    }

    private void UpdateFieldRegionMap008()
    {
        var view=_session.Events?.FieldRegionMap008;
        if(view is not null)
        {
            _held.Clear();
            if(_regionMapOverlay008 is null)
            {
                var layer=new CanvasLayer{Layer=97};_viewport.AddChild(layer);
                _regionMapOverlay008=new();layer.AddChild(_regionMapOverlay008);
            }
        }
        _regionMapOverlay008?.Present(view,_productOptions?.WindowFrame??0);
    }
}
