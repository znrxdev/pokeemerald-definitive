using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private TraversalSession? _followerMenuSession;
    private Sprite2D? _followerSprite;

    private SourceActorDefinition? FindFollowerArt(PartyPokemon member)
    {
        if (member.Pokemon.Species != SpeciesId.Zigzagoon || PokemonAppearanceRules002.IsShiny(member) != false)
            return null;

        var definition = _campaignActors?.Find("OBJ_EVENT_GFX_ZIGZAGOON_1");
        return definition is not null && ResourceLoader.Exists(definition.Texture) ? definition : null;
    }

    private void UpdateFollowerPresentation(TraversalSnapshot world, float fraction)
    {
        if (!_normalCampaign) return;
        if (!ReferenceEquals(_followerMenuSession, _session))
        {
            _session.ConfigureFollowerMenu(member => FindFollowerArt(member) is not null);
            _followerMenuSession = _session;
        }
#if DEBUG
        StartFollowerPlaytest();
#endif
        if (_battleVisual003.Busy || _session.Follower is not { } follower ||
            FindFollowerArt(follower.Member) is not { } definition)
        {
            _followerSprite?.Hide();
            return;
        }

        if (_followerSprite is null)
        {
            _followerSprite = new() { Name = "PartyFollower", TextureFilter = TextureFilterEnum.Nearest };
            _actorLayer.AddChild(_followerSprite);
            BindCampaignActor(_followerSprite, definition);
        }

        var pose = follower.Pose;
        bool walking = pose.From != pose.To;
        float progress = walking
            ? Math.Clamp((world.DurationTicks - world.RemainingTicks + fraction) / world.DurationTicks, 0, 1)
            : 1;
        _followerSprite.Position = Pixel(pose.From).Lerp(Pixel(pose.To), progress).Round();
        PoseCampaignActor(_followerSprite, definition, pose.Facing, walking,
            (int)(progress * TraversalSession.WalkTicks) + (world.CompletedSteps % 2) * TraversalSession.WalkTicks);
        _followerSprite.Show();
    }
}
