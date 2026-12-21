namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static HashSet<string> ValidateCharacterSprites(NativeProject project, Func<string, byte[]> readAsset,
        Dictionary<string, (int Width, int Height)> imageSizes, HashSet<string> imagePaths,
        Action<string, string, string> error)
    {
        if (project.CharacterSprites is { Length: > MaxCharacterSprites })
        {
            error("character-sprite-count", "characterSprites", $"Provide up to {MaxCharacterSprites} character sprites.");
            return [];
        }
        var sprites = Index(project.CharacterSprites ?? [], sprite => sprite.Id, "characterSprites", error);
        foreach (var sprite in sprites.Values)
        {
            string at = $"characterSprites/{sprite.Id}";
            if (!IsText(sprite.Provenance, 300))
                error("asset-provenance", at, "Record the asset's origin and permission or license.");
            if (!NativeContentFiles.IsImagePath(sprite.Image))
            {
                error("asset-path", at, "Use a relative .png path with simple file and folder names.");
                continue;
            }
            if (!imageSizes.TryGetValue(sprite.Image, out var size))
            {
                if (!imagePaths.Add(sprite.Image))
                {
                    error("asset-path-case", at, "Use identical spelling for shared image paths.");
                    continue;
                }
                try
                {
                    var bytes = readAsset(sprite.Image);
                    if (bytes.Length > MaxAssetBytes) throw new InvalidDataException("Asset exceeds the 16 MiB limit.");
                    var image = ForgePng.Read(bytes);
                    size = (image.Width, image.Height);
                    imageSizes.Add(sprite.Image, size);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    error("asset-unreadable", at, $"{sprite.Image}: {exception.Message}");
                    continue;
                }
            }
            if (size.Width != NativeCharacterSprite.FrameWidth * NativeCharacterSprite.Columns ||
                size.Height != NativeCharacterSprite.FrameHeight * NativeCharacterSprite.Rows)
                error("character-sheet-size", at, "Use a 48 × 128 PNG with four rows of three 16 × 32 frames.");
        }
        if (project.PlayerSprites is { } player)
        {
            if (player.Male is null || player.Female is null || !sprites.ContainsKey(player.Male) || !sprites.ContainsKey(player.Female))
                error("player-sprite", "playerSprites", "Select two existing character sprite IDs.");
            if (project.Maps.Any(map => map?.CampaignBase is not null))
                error("player-sprite-campaign", "playerSprites", "Project player sprites require standalone native maps.");
        }
        return sprites.Keys.ToHashSet(StringComparer.Ordinal);
    }
}
