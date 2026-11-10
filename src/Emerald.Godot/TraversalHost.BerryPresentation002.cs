using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private SourceActorCatalog? _campaignWateringActors002;
    private OriginalBerryAtlas002? _berryAtlas002;
    private readonly Dictionary<string,Sprite2D> _berrySparkles002=new(StringComparer.Ordinal);
    private readonly HashSet<Sprite2D> _boundBerryActors002=[];

    private void BindWateringAvatar002()
    {
        bool watering=_session.Events?.BerryWateringActive002==true;
        var current=_campaignActorDefinitions[_avatar];
        if(watering==current.GraphicsId.EndsWith("_WATERING",StringComparison.Ordinal)) return;
        string avatar=_session.PlayerGender==0?"BRENDAN":"MAY";
        string graphics=$"OBJ_EVENT_GFX_{avatar}_{(watering?"WATERING":"NORMAL")}";
        var catalogue=watering?_campaignWateringActors002:_campaignActors;
        BindCampaignActor(_avatar,catalogue?.Find(graphics)??throw new InvalidDataException("Original watering avatar missing."));
    }

    private void PresentBerryPlots002()
    {
        foreach(var sparkle in _berrySparkles002.Values) sparkle.Hide();
        var plots=_session.ActiveBerryPlots002();
        if(plots.Count==0) return;
        var art=_berryAtlas002??=new();
        foreach(var plot in plots)
        {
            string key=plot.Map+":"+plot.LocalId;
            var sprite=_npcs[key];
            if(_boundBerryActors002.Add(sprite))
            {
                foreach(var marker in sprite.GetChildren()) marker.QueueFree();
                sprite.Texture=art.Texture;
                sprite.RegionEnabled=true;
                sprite.Scale=Vector2.One;
            }
            var visual=plot.Visual;
            sprite.Visible=visual.Visible;
            if(visual.Visible)
            {
                var region=art.Tree(visual);
                sprite.RegionRect=region;
                sprite.Offset=new(0,-region.Size.Y/2);
                sprite.FlipH=false;
            }
            if(visual.EffectTick is not {} tick) continue;
            if(!_berrySparkles002.TryGetValue(key,out var effect))
            {
                effect=new Sprite2D{Texture=art.Texture,TextureFilter=TextureFilterEnum.Nearest,
                    RegionEnabled=true,Offset=new(0,-12)};
                _actorLayer.AddChild(effect);
                _berrySparkles002.Add(key,effect);
            }
            effect.Position=sprite.Position;
            effect.ZIndex=sprite.ZIndex;
            effect.RegionRect=art.Sparkle(tick);
            effect.Show();
        }
    }
}
