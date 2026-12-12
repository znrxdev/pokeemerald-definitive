using Emerald.Application;
using Emerald.World;
using Godot;

public partial class OpeningSequence
{
    private sealed record JourneyActor(SourceActorDefinition Art, Texture2D Sheet);
    private sealed record JourneyShot(SubViewport City, JourneyActor Trainer, JourneyActor Zigzagoon);
    private JourneyShot? _journey;
    internal bool JourneyActive => _journey?.City.RenderTargetUpdateMode == SubViewport.UpdateMode.Always;

    private void PrepareJourney()
    {
        // La escena importada solo trae las capas del mapa y su animación ambiental.
        // El agua se mueve con el reloj de campo sin cargar eventos, partida ni RNG.
        var actors = new SourceActorCatalog(Godot.FileAccess.GetFileAsString("res://Actors066/catalog.json"));
        JourneyActor LoadActor(string id)
        {
            var art = actors.Find(id) ?? throw new InvalidDataException($"Missing opening actor: {id}");
            return new(art, GD.Load<Texture2D>(art.Texture));
        }

        var trainer = LoadActor(_riderMay ? "OBJ_EVENT_GFX_MAY_NORMAL" : "OBJ_EVENT_GFX_BRENDAN_NORMAL");
        var zigzagoon = LoadActor("OBJ_EVENT_GFX_ZIGZAGOON_1");
        var map = GD.Load<PackedScene>("res://Imported/PetalburgCity/PetalburgCity.tscn").Instantiate<Node2D>();
        var city = new SubViewport
        {
            Size = new(map.GetMeta("width").AsInt32() * 16, map.GetMeta("height").AsInt32() * 16),
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
            ProcessMode = ProcessModeEnum.Disabled,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        city.AddChild(map);
        AddChild(city);
        _journey = new(city, trainer, zigzagoon);
    }

    private void StartJourney()
    {
        var shot = _journey ?? throw new InvalidOperationException("Journey scene not prepared.");
        shot.City.ProcessMode = ProcessModeEnum.Inherit;
        shot.City.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    private void ReleaseJourney()
    {
        // Si se salta antes de llegar a la ciudad, también se libera el mapa precargado.
        _journey?.City.QueueFree();
        _journey = null;
    }

    private void DrawJourney(int tick)
    {
        var shot = _journey ?? throw new InvalidOperationException("Journey scene not prepared.");
        Vector2 camera = JourneyCamera(tick);
        DrawTextureRectRegion(shot.City.GetTexture(), new(Vector2.Zero, Screen), new(camera, Screen));
        DrawTraveler(shot.Trainer, camera, tick, follower: false);
        DrawTraveler(shot.Zigzagoon, camera, tick, follower: true);

        // La onda del bosque reaparece en el reflejo del estanque al llegar a la orilla.
        if (tick >= 422)
            DrawRipples(tick - 422, 72 - (int)camera.X, 257 - (int)camera.Y);
    }

    private static Vector2 JourneyCamera(int tick)
    {
        // El encuadre empieza en movimiento. Suavizar cada eje por separado permite
        // anticipar las esquinas sin obligar a los personajes a andar en diagonal.
        float Pan(int start, int end)
        {
            float u = Mathf.Clamp((tick - start) / (float)(end - start), 0, 1);
            return u * u * (3 - 2 * u);
        }

        float x = 240 - 129 * Pan(-32, 155) - 111 * Pan(180, 338);
        float y = 186 - 103 * Pan(101, 234) + 91 * Pan(245, 452);
        return new Vector2(x, y).Round();
    }

    private void DrawTraveler(JourneyActor actor, Vector2 camera, int tick, bool follower)
    {
        // Un píxel por tick. Los pies parten de (23,17), pasan por (15,17) y
        // (15,12) y giran hacia el agua en columnas contiguas del camino.
        int distance = tick - (follower ? 22 : 0);
        int shoreTurn = follower ? 368 : 384;
        int west = Math.Min(distance, 128) + Math.Clamp(distance - 208, 0, shoreTurn - 208);
        int north = Math.Clamp(distance - 128, 0, 80) - Math.Clamp(distance - shoreTurn, 0, 16);
        var feet = new Vector2(23 * 16 + 8 - west, 18 * 16 - north);
        Facing facing = distance switch
        {
            < 128 => Facing.Left,
            < 208 => Facing.Up,
            _ when distance < shoreTurn => Facing.Left,
            _ => Facing.Down
        };

        bool walking = distance < shoreTurn + 16;
        // Un ciclo de cuatro poses dura 32 ticks. Sumamos uno para que Zigzagoon,
        // que entra 22 píxeles por detrás, ya camine al empezar el plano.
        var pose = SourceActorCatalog.Pose(actor.Art, facing, walking, distance + 32);
        int width = actor.Art.Width;
        int height = actor.Art.Height;
        if (follower && tick is >= 406 and <= 422)
            feet.Y -= Mathf.RoundToInt(5 * Mathf.Sin((tick - 406) * Mathf.Pi / 16));

        Vector2 origin = feet - camera - new Vector2(width / 2, height);
        var region = new Rect2(pose.Frame * width, 0, width, height);
        DrawTextureRectRegion(actor.Sheet, new(origin, region.Size), region);
        if (facing == Facing.Down)
            DrawWaterReflection(actor.Sheet, region, origin.X, 232 - camera.Y + (224 - feet.Y), tick);
    }

    private void DrawWaterReflection(Texture2D sheet, Rect2 region, float x, float y, int tick)
    {
        // Las primeras ocho filas bajo el camino son el borde de la orilla.
        // El espejo empieza en el agua libre y ondula en pasos de un píxel.
        for (int row = 0; row < 22; row++)
        {
            int wave = Mathf.RoundToInt(Mathf.Sin((tick + row * 4) * .14f));
            var source = new Rect2(region.Position.X, region.Size.Y - 1 - row, region.Size.X, 1);
            var target = new Rect2(x + wave, y + row, region.Size.X, 1);
            DrawTextureRectRegion(sheet, target, source, new Color(.6f, .8f, 1, .36f - .014f * row));
        }
    }
}
