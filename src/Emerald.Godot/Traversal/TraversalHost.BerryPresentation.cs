using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private SourceActorCatalog? _campaignWateringActors;
    private OriginalBerryAtlas? _berryAtlas;
    private readonly Dictionary<string,Sprite2D> _berrySparkles=new(StringComparer.Ordinal);
    private readonly HashSet<Sprite2D> _boundBerryActors=[];

    private void BindWateringAvatar()
    {
        bool watering=_session.Events?.BerryWateringActive==true;
        var current=_campaignActorDefinitions[_avatar];
        string avatar=_session.PlayerGender==0?"BRENDAN":"MAY";
        string graphics=$"OBJ_EVENT_GFX_{avatar}_{(watering?"WATERING":"NORMAL")}";
        if(current.GraphicsId==graphics)return;
        var definition = watering ? _campaignWateringActors?.Find(graphics) : FindCampaignActor(graphics);
        BindCampaignActor(_avatar, definition ?? throw new InvalidDataException($"Original avatar '{graphics}' is missing."));
    }

    private void PresentBerryPlots()
    {
        foreach(var sparkle in _berrySparkles.Values) sparkle.Hide();
        var plots=_session.ActiveBerryPlots();
        if(plots.Count==0) return;
        var art=_berryAtlas??=new();
        foreach(var plot in plots)
        {
            string key=plot.Map+":"+plot.LocalId;
            var sprite=_npcs[key];
            if(_boundBerryActors.Add(sprite))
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
            if(!_berrySparkles.TryGetValue(key,out var effect))
            {
                effect=new Sprite2D{Texture=art.Texture,TextureFilter=TextureFilterEnum.Nearest,
                    RegionEnabled=true,Offset=new(0,-12)};
                _actorLayer.AddChild(effect);
                _berrySparkles.Add(key,effect);
            }
            effect.Position=sprite.Position;
            effect.ZIndex=sprite.ZIndex;
            effect.RegionRect=art.Sparkle(tick);
            effect.Show();
        }
    }
}
