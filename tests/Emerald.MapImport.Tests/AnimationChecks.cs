using Emerald.MapImport;

internal static class AnimationChecks
{
    public static void Run(ImportResult selective)
    {
        var track = selective.Map.Animations.Single(track => track.Program is not null);
        var program = track.Program!;
        var state = new MapAnimationState(selective.Map, selective.AtlasWidth, selective.AtlasRgba);
        for (int tick = 1; tick <= 512; tick++)
        {
            var expected = program.Uploads.Where(upload => upload.Tick == tick % 256);
            if (!state.Advance().SequenceEqual(expected) || state.Counter != tick % 256 || state.Ticks != tick)
                throw new InvalidDataException($"Wrong selected animation at tick {tick}.");
        }
        state.Reset();
        if (state.Counter != 0 || state.Ticks != 0 || !state.AtlasRgba.SequenceEqual(selective.AtlasRgba))
            throw new InvalidDataException("Animation reset failed.");

        var upload = program.Uploads[0];
        Reject([track with { Program = program with { Uploads = [upload, upload] } }]);
        Reject([track with { Program = program with { Uploads = [upload with { DestinationTile = int.MaxValue }] } }]);
        Reject([track with { Program = program with { Uploads = [upload with { Frame = track.Frames.Length }] } }]);
        MapAnimationState.Validate(Enumerable.Repeat(track, 20));
        Reject(Enumerable.Repeat(track, 21));
    }

    private static void Reject(IEnumerable<AnimationTrack> tracks)
    {
        try { MapAnimationState.Validate(tracks); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Accepted an inconsistent animation program.");
    }
}
