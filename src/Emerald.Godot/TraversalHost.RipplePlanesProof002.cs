#if DEBUG
using Emerald.Application;
using Emerald.Core;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private async void ProveRipplePlanes002()
    {
        _finishing = true;
        SetPhysicsProcess(false);
        try
        {
            var rng = _session.GameState.RandomState;
            string save = ProfileProofSaveHash002();
            var transform = _viewport.CanvasTransform;
            var images = await CaptureRipplePlanes002();
            Directory.CreateDirectory(_evidence!);
            using (var field = _viewport.GetTexture().GetImage())
                SaveRippleProofPlane002(field, "field");
            bool transition = OS.GetCmdlineUserArgs().Contains("--ripple-transition-proof002");
            try
            {
                for (int i = 0; i < images.Length; i++) SaveRippleProofPlane002(images[i], RipplePlaneNames002[i]);
                if (transition) await ProveRippleTransition002(images);
            }
            finally
            {
                foreach (var image in images) image.Dispose();
            }

            if (_session.GameState.RandomState != rng || ProfileProofSaveHash002() != save)
                throw new InvalidOperationException("The plane capture changed the owner RNG or input save.");
            using var report = System.IO.File.Open(Path.Combine(_evidence!, "ripple-planes002.json"), FileMode.CreateNew);
            JsonSerializer.Serialize(report, new
            {
                Status = "CAPTURED_DIRECTED_PREPARED_SURF", _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y,
                _session.IsSurfing002, Scroll = new { transform.Origin.X, transform.Origin.Y },
                Margin = SourceWaterRipple002.VerticalMargin, RenderOrder = RipplePlaneNames002,
                RNG = rng, InputSha256 = save, CappedFps = Engine.MaxFps, Transition = transition
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex) { Fail(ex); return; }
        GD.Print("RIPPLE_PLANES002 CAPTURED");
        FinishPokedexProcess002();
    }

    private async Task ProveRippleTransition002(Image[] images)
    {
        var player = _session.Party.Active!;
        var playback = new BattleVisualPlayback003();
        var view = new CampaignBattleSnapshot("ripple-visual-proof", 0, "Actions", 0, true, 0, 0, "",
            player.Pokemon.Species, (SpeciesId)183, player.Pokemon.Level, 30,
            player.CurrentHp, player.MaxHp, 50, 50, [], null, _session.GameState.RandomState)
        { Terrain002 = CampaignBattleTerrain002.Pond };
        playback.Observe(view, false, worldRipple002: true);
        if (playback.Sample.Transition != BattleTransition003.Ripple)
            throw new InvalidOperationException("The prepared water fixture does not select Ripple.");
        // Keep the sampled overlay in charge while the live traversal stays frozen.
        SetProcess(false);
        var overlay = _trainerOverlay!;
        overlay.SetRipplePlanes002(images);
        try
        {
            int[] samples = [0, 7, 47, 48, 49, 55, 70, 89, 112, 127, 128, 129, 132, 136, 142];
            foreach (int tick in samples)
            {
                while (playback.Sample.Tick < tick) playback.Advance();
                var sample = playback.Sample;
                if (sample.Event?.Kind != BattleVisualKind003.Transition)
                    throw new InvalidOperationException("The Ripple renderer advanced beyond its sampled transition.");
                overlay.Visual003 = sample;
                overlay.Present(sample.Snapshot);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = _viewport.GetTexture().GetImage();
                SaveRippleProofPlane002(frame, $"native-{tick:D3}");
            }
        }
        finally
        {
            overlay.ClearRipplePlanes002();
            overlay.Visual003 = null;
            overlay.Present(null);
        }
    }

    private void SaveRippleProofPlane002(Image image, string name)
    {
        if (image.SavePng(Path.Combine(_evidence!, $"ripple-{name}.png")) != Error.Ok)
            throw new IOException("Unable to save source plane " + name);
    }
}
#endif
