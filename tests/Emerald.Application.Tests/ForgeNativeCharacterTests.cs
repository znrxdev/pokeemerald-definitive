using Emerald.Content;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeCharacterTests
{
    private static NativeProject Project()
    {
        var map = new NativeMap("MAP_CHARACTER_TEST", "Character test", 4, 4, "tiles", new(1, 1),
            new NativeTerrain[16], [new("ground", false, Enumerable.Repeat<string?>("floor", 16).ToArray())])
        {
            Actors = [new("resident", new(2, 2), NativeFacing.Left, null, "hello") { Sprite = "resident" }],
            Events = [new("hello", [new SayAction("Hello.")])]
        };
        return new NativeProject(1, "character-test", "Character test", [new("tiles", "tiles.png", "Synthetic fixture", [new("floor", 0, 0)])], [map])
        {
            CharacterSprites = [new("resident", "character.png", "Synthetic fixture")],
            PlayerSprites = new("resident", "resident")
        };
    }

    private static byte[] Artwork(int width, int height) => ForgePng.Write(new(width, height, new byte[width * height * 4]));
    private static byte[] ReadAsset(string path) => path == "tiles.png" ? Artwork(16, 16) : Artwork(48, 128);

    [Fact]
    public void ProjectOwnedCharacterSurvivesSerializationAndWorldAdaptation()
    {
        NativeProject project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(Project()));
        Assert.Empty(NativeContentValidation.Validate(project, ReadAsset));
        Assert.Equal("resident", project.PlayerSprites!.Male);
        Assert.Equal("resident", Assert.Single(project.CharacterSprites!).Id);
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var actor = Assert.Single(content.Maps.Find(project.Maps[0].Id)!.Objects);
        Assert.Equal("resident", actor.GraphicsId);
        Assert.NotNull(actor.AuthoredScript);
        Assert.Null(actor.AuthoredStillTile);
    }

    [Fact]
    public void InvalidSpriteDimensionsAndUnknownAvatarAreRejected()
    {
        var project = Project() with { PlayerSprites = new("missing", "resident") };
        var errors = NativeContentValidation.Validate(project, _ => Artwork(16, 16));
        Assert.Contains(errors, issue => issue.Code == "character-sheet-size");
        Assert.Contains(errors, issue => issue.Code == "player-sprite");
    }

    [Fact]
    public void StandaloneNativeCharacterWalksWithoutCampaignStartup()
    {
        var project = Project();
        var map = project.Maps[0];
        map.Actors[0] = map.Actors[0] with
        {
            Movement = new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 1, 1)
        };
        Assert.Empty(NativeContentValidation.Validate(project, ReadAsset));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var session = new TraversalSession(content.Maps, map.Id, 1, 1, Facing.Down,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        Assert.False(session.IsCampaign);
        var poses = new List<TimedMovementPose>();
        for (int tick = 0; tick < 96; tick++)
        {
            session.Tick(null);
            if (session.AmbientActorPose("resident") is { } pose)
                poses.Add(pose);
        }
        Assert.Contains(poses, pose => pose.Facing == Facing.Down);
        Assert.Contains(poses, pose => pose.Facing == Facing.Right);
        Assert.Contains(poses, pose => pose.Facing == Facing.Up);
        Assert.Contains(poses, pose => pose.Facing == Facing.Left);
        Assert.Equal(new MapPosition(map.Id, 1, 1), session.WorldSnapshot.Position);
    }
}
