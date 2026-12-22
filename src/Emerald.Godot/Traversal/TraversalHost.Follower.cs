using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private TraversalSession? _followerMenuSession;
    private Sprite2D? _followerSprite;
    private GodotFollowerArtCatalog? _followerArtCatalog;
    private FollowerArt? _boundFollowerArt;

    private FollowerArt? FindFollowerArt(PartyPokemon member) => (_followerArtCatalog ??= new()).Find(member);

    private void UpdateFollowerPresentation(TraversalSnapshot world, float progress)
    {
        if (!_normalCampaign) return;
        if (!ReferenceEquals(_followerMenuSession, _session))
        {
            var catalog = _followerArtCatalog ??= new();
            _session.ConfigureFollowerMenu(member => catalog.Find(member) is not null);
            _followerMenuSession = _session;
        }
#if DEBUG
        StartFollowerPlaytest();
#endif
        if (_battleVisual.Busy || _session.Follower is not { } follower ||
            FindFollowerArt(follower.Member) is not { } art)
        {
            _followerSprite?.Hide();
            return;
        }

        if (_followerSprite is null)
        {
            _followerSprite = new() { Name = "PartyFollower", TextureFilter = TextureFilterEnum.Nearest, RegionEnabled = true };
            _actorLayer.AddChild(_followerSprite);
        }
        if (!ReferenceEquals(_boundFollowerArt, art))
        {
            _followerSprite.Texture = _followerArtCatalog!.Texture(art);
            _boundFollowerArt = art;
        }

        var pose = follower.Pose;
        bool moving = pose.From != pose.To;
        var feet = SeparateViewCrossing(pose.From, pose.To) ? Pixel(pose.To) : Pixel(pose.From).Lerp(Pixel(pose.To), progress);
        if (pose.Facing is Facing.Up or Facing.Down && pose.From == world.To && pose.To == world.From)
        {
            // A head-on vertical swap would tuck the smaller sprite completely
            // under the player's. Let it pass slightly to the side at mid-step.
            const float passingOffset = 7;
            feet.X += MathF.Sin(progress * MathF.PI) * passingOffset;
        }
        _followerSprite.Position = feet.Round();
        var frame = art.Pose(pose.Facing, moving && !pose.Jumping,
            (int)(progress * TraversalSession.WalkTicks) + (world.CompletedSteps % 2) * TraversalSession.WalkTicks,
            moving && !pose.Jumping && _session.IsRunningStep);
        var actor = art.Actor;
        _followerSprite.RegionRect = new(frame.Frame * actor.Width, 0, actor.Width, actor.Height);
        _followerSprite.FlipH = frame.FlipH;

        int hop = 0;
        if (pose.Jumping)
            hop = SourceMovementRules.FarJumpOffsetY(Math.Max(1, (int)(progress * TraversalSession.LedgeJumpTicks)));
        else if (_session.FollowerReactionElapsed is > 0 and var elapsed)
            hop = SourceMovementRules.InPlaceJumpOffsetY(elapsed);
        // Offset the art while leaving the ground contact point in the shared Y-sort layer.
        _followerSprite.Offset = new(actor.Width / 2f - art.AnchorXForFrame(frame), actor.Height / 2f - art.AnchorY + hop);
        _followerSprite.Show();
    }
}
