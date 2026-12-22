using Emerald.Application;
using Emerald.Content;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool PresentBicycle(TraversalSnapshot world, Facing facing, bool walking)
    {
        if (_session.MountedBike is not { } bike)
            return false;

        string avatar = _session.PlayerGender == 0 ? "BRENDAN" : "MAY";
        string variant = bike == NativeBikeKind.Mach ? "MACH" : "ACRO";
        string graphics = $"OBJ_EVENT_GFX_{avatar}_{variant}_BIKE";
        var actor = FindCampaignActor(graphics) ??
            throw new InvalidDataException($"Original bicycle actor '{graphics}' is missing from campaign-actors.");
        if (_campaignActorDefinitions[_avatar].GraphicsId != graphics)
            BindCampaignActor(_avatar, actor);

        // La bicicleta usa sus propias secuencias de velocidad, manteniendo
        // el punto de contacto y el reloj de campo del avatar ordinario.
        bool pedaling = walking && _session.IsBikingStep;
        string direction = facing switch
        {
            Facing.Down => "SOUTH",
            Facing.Up => "NORTH",
            Facing.Left => "WEST",
            Facing.Right => "EAST",
            _ => throw new ArgumentOutOfRangeException(nameof(facing))
        };
        string animation = pedaling ? _session.BikeSpeed switch
        {
            >= 3 => "ANIM_STD_GO_FASTEST_",
            2 => "ANIM_STD_GO_FASTER_",
            _ => "ANIM_STD_GO_FAST_"
        } : "ANIM_STD_FACE_";
        int elapsed = _campaignActorClocks[_avatar].Sample(world.Tick, facing, pedaling);
        if (bike == NativeBikeKind.Acro && _session.AcroWheelie)
        {
            animation = _session.AcroHopping ? "ANIM_BUNNY_HOP_BACK_WHEEL_" :
                pedaling ? "ANIM_MOVING_WHEELIE_" : "ANIM_STANDING_WHEELIE_BACK_WHEEL_";
            elapsed = (int)(world.Tick % 16);
            if (_session.AcroHopping)
                _avatar.Position += new Vector2(0, Math.Abs((elapsed % 16) - 8) - 8);
        }
        var frame = SourceActorCatalog.PoseAnimation(actor, animation + direction, elapsed);
        _avatar.RegionRect = new(frame.Frame * actor.Width, 0, actor.Width, actor.Height);
        _avatar.FlipH = frame.FlipH;
        return true;
    }
}
