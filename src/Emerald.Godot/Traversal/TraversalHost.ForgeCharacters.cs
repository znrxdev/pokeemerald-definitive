using Emerald.Application;
using Emerald.Content;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private readonly HashSet<Sprite2D> _forgeCharacterActors = [];
    private readonly Dictionary<(NativePackage Package, string Id), Texture2D> _forgeCharacterTextures = [];

    private bool BindForgePlayer()
    {
        if (_forgeLaunch?.Package is not { } package || package.Project.PlayerSprites is not { } sprites)
            return false;
        BindForgeCharacter(_avatar, package, _session.PlayerGender == 0 ? sprites.Male : sprites.Female);
        return true;
    }

    private void BindForgeCharacter(Sprite2D sprite, NativePackage package, string identity)
    {
        var key = (package, identity);
        if (!_forgeCharacterTextures.TryGetValue(key, out var texture))
        {
            var asset = package.Project.CharacterSprites!.Single(candidate => candidate.Id == identity);
            using var image = new Image();
            if (image.LoadPngFromBuffer(package.ReadAsset(asset.Image)) != Error.Ok)
                throw new InvalidDataException($"Godot could not decode character sprite '{asset.Image}'.");
            _forgeCharacterTextures.Add(key, texture = ImageTexture.CreateFromImage(image));
        }
        sprite.Texture = texture;
        sprite.Scale = Vector2.One;
        sprite.Offset = new(0, -NativeCharacterSprite.FrameHeight / 2f);
        sprite.RegionEnabled = true;
        sprite.FlipH = false;
        _forgeCharacterActors.Add(sprite);
        _campaignActorClocks[sprite] = new();
        PoseForgeCharacter(sprite, Facing.Down, false, 0);
    }

    private static void PoseForgeCharacter(Sprite2D sprite, Facing facing, bool walking, int elapsed)
    {
        int row = facing switch
        {
            Facing.Down => 0,
            Facing.Up => 1,
            Facing.Left => 2,
            Facing.Right => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(facing))
        };
        const int width = NativeCharacterSprite.FrameWidth;
        const int height = NativeCharacterSprite.FrameHeight;
        // Reposo, paso A, reposo, paso B. El reloj de campo conserva la fase entre casillas.
        int column = walking ? (elapsed / 4 % 4) switch { 0 => 1, 2 => 2, _ => 0 } : 0;
        sprite.RegionRect = new(column * width, row * height, width, height);
        sprite.FlipH = false;
    }
}
