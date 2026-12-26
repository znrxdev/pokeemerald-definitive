using Godot;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using File = System.IO.File;

public partial class TraversalHost : Control
{
    private Vector2 Pixel(MapFramePoint p) => Pixel(p.Map, p.X, p.Y);

    private Vector2 Pixel(string map, float x, float y)
    {
        var place = _placements[map];
        return new(place.X + x * 16 + 8, place.Y + y * 16 + 16);
    }

    private Sprite2D? _cameraSubject;
    private string? _cameraSubjectId;

    private void UpdateCameraSubject(CinematicCameraPoint? point)
    {
        if (point is not { SubjectGraphics: { } id } shot)
        {
            if (_cameraSubject is not null) _cameraSubject.Visible = false;
            return;
        }

        if (_cameraSubject is null)
        {
            _cameraSubject = new Sprite2D { Name = "CameraSubject", TextureFilter = TextureFilterEnum.Nearest };
            _actorLayer.AddChild(_cameraSubject);
        }
        if (_cameraSubjectId != id)
        {
            _cameraSubjectId = id;
            _campaignActorDefinitions.Remove(_cameraSubject);
            if (FindCampaignActor(id) is { } actor)
                BindCampaignActor(_cameraSubject, actor);
            else
                GD.PushError($"Missing cinematic actor graphics '{id}'.");
        }
        _cameraSubject.Visible = _campaignActorDefinitions.TryGetValue(_cameraSubject, out var definition);
        if (definition is null) return;
        _cameraSubject.Position = _camera.Position;
        PoseCampaignActor(_cameraSubject, definition, shot.SubjectFacing, false, 0);
    }

    private bool SeparateViewCrossing(MapPosition from, MapPosition to) =>
        from.Map != to.Map && _session.Catalogue.Find(from.Map)?.Connections.Any(edge =>
            edge.DestinationMap == to.Map && edge.SeparateView) == true;

    private void UpdateVisual(float fraction)
    {
        var s = _session.Snapshot;
        bool separateView = s.Phase == "Transition" && SeparateViewCrossing(s.From, s.To);
        RefreshForgeVariants();
        _renderActors.Clear();
        foreach (var actor in _session.Actors)
            _renderActors.Add(actor.Map + ":" + actor.LocalId, actor);
        _renderOccupants.Clear();
        foreach (var occupant in _session.Occupants)
        {
            _renderOccupants.Add(occupant.Map + ":" + occupant.LocalId);
            _renderOccupants.Add(occupant.LocalId);
        }
        if (_visibleMap != s.Map)
        {
            _departingActorSprites.Clear();
            // Walking across a connected edge does not replace the whole camera view.
            // Keep the outgoing poses as presentation only while that map scrolls away.
            if (_normalCampaign && !separateView && s.Phase == "Transition" && s.From.Map == _visibleMap && s.To.Map == s.Map)
                foreach (var npc in _npcs)
                    if (npc.Value.Visible && npc.Key.StartsWith(s.From.Map + ":", StringComparison.Ordinal))
                        _departingActorSprites.Add(npc.Key);
            var component = _forgeComponents?.GetValueOrDefault(s.Map) ?? ConnectedMapLayout.Place(_session.Catalogue, s.Map);
            foreach (var pair in _nodes)
            {
                pair.Value.Visible = component.ContainsKey(pair.Key);
                if (pair.Value.GetNodeOrNull<AmbientMapAnimation>("AmbientAnimation136") is { } animation)
                {
                    animation.SetPhysicsProcess(false);
                    if (pair.Key == s.Map)
                        animation.ResetAnimation();
                }
            }
            int left = component.Min(p => _placements[p.Key].X), top = component.Min(p => _placements[p.Key].Y);
            int width = component.Max(p => _placements[p.Key].X + _session.Catalogue.Find(p.Key)!.Width * 16) - left;
            int height = component.Max(p => _placements[p.Key].Y + _session.Catalogue.Find(p.Key)!.Height * 16) - top;
            // Los interiores menores que la pantalla se centran sobre fondo negro, sin estirar sus tiles.
            _camera.LimitLeft = left - Math.Max(0, (240 - width) / 2);
            _camera.LimitRight = left + width + Math.Max(0, (240 - width) / 2);
            _camera.LimitTop = top - Math.Max(0, (160 - height) / 2);
            _camera.LimitBottom = top + height + Math.Max(0, (160 - height) / 2);
            if (_maps.TryGetValue(s.Map, out var imported) && IsOutdoor(imported))
            {
                _camera.LimitLeft = left - 120;
                _camera.LimitRight = left + width + 120;
                _camera.LimitTop = top - 80;
                _camera.LimitBottom = top + height + 80;
            }
            _visibleMap = s.Map;
        }
        _warpShade.Color = new Color(0, 0, 0, _session.WarpSnapshot.InputLocked ? .7f : 0);
        bool surfJump = s.Phase is "SurfMount" or "SurfDismount";
        int stepElapsed = s.DurationTicks - s.RemainingTicks;
        float progress = s.Phase is "Walking" or "Transition" or "LedgeJump" or "AcroSideHop"
            ? Math.Clamp((stepElapsed + fraction) / s.DurationTicks, 0, 1) : 1;
        if (separateView) _warpShade.Color = new Color(0, 0, 0, (1 - progress) * .7f);
        _avatar.Position = separateView ? Pixel(s.To) : surfJump
            ? Pixel(s.From).MoveToward(Pixel(s.To), SourceMovementRules.SpecialJumpPixels(stepElapsed))
            : Pixel(s.From).Lerp(Pixel(s.To), progress).Round();
        var playerMotion = _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == "PLAYER");
        if (playerMotion is not null)
            _avatar.Position = MotionPixel(playerMotion, fraction);
        int stand = s.Facing == Facing.Down ? 0 : s.Facing == Facing.Up ? 1 : 2;
        int frame = stand;
        if (s.Phase is "Walking" or "Transition")
        {
            int elapsed = s.DurationTicks - s.RemainingTicks;
            int foot = s.Facing == Facing.Down ? 3 : s.Facing == Facing.Up ? 5 : 7;
            frame = elapsed < 8 ? foot + (s.CompletedSteps % 2) : stand;
        }
        if (playerMotion is not null && playerMotion.Command.StartsWith("walk", StringComparison.Ordinal))
            frame = (playerMotion.Facing == Facing.Down ? 3 : playerMotion.Facing == Facing.Up ? 5 : 7) + (playerMotion.ElapsedTicks < playerMotion.DurationTicks / 2 ? 0 : 1);
        var cinematic = _session.WarpSnapshot.InputLocked ? null : _session.Events?.CameraPoint(fraction);
        _camera.Position = cinematic is { } shot
            ? Pixel(shot.Map, shot.X, shot.Y).Round()
            : _avatar.Position;
        UpdateCameraSubject(cinematic);
        _camera.ForceUpdateScroll();
        if (s.Phase == "LedgeJump" || surfJump && stepElapsed > 0)
        {
            _avatar.Position += new Vector2(0, SourceMovementRules.FarJumpOffsetY(
                Math.Max(1, s.DurationTicks - s.RemainingTicks)));
        }
        else if (s.Phase is "AcroSideHop" or "AcroTurnJump" && stepElapsed > 0)
            _avatar.Position += new Vector2(0, SourceMovementRules.NormalJumpOffsetY(stepElapsed));
        _avatar.RegionRect = new Rect2(frame * 16, 0, 16, 32);
        _avatar.FlipH = s.Facing == Facing.Right;
        foreach (var pair in _npcs)
        {
            if (_departingActorSprites.Contains(pair.Key))
                continue;
            bool activeMap = pair.Key.StartsWith(s.Map + ":", StringComparison.Ordinal) ||
                _session.Events?.RetainedConnectedActors.Contains(pair.Key) == true;
            pair.Value.Visible = activeMap && _renderOccupants.Contains(pair.Key);
            if (!activeMap)
                continue;
            _renderActors.TryGetValue(pair.Key, out var actor);
            if (actor is not null)
            {
                var motion = ActorMovementPose(actor.LocalId);
                pair.Value.Visible = pair.Value.Visible && !actor.IsInvisible;
                pair.Value.Position = motion is null ? Pixel(new(actor.Map, actor.X, actor.Y)) : MotionPixel(motion, fraction);
            }
            if (actor is not null && pair.Value.Texture is not null && !_forgeStillActors.Contains(pair.Value))
            {
                int standing = actor.Facing == Facing.Up ? 1 : actor.Facing is Facing.Left or Facing.Right ? 2 : 0;
                pair.Value.RegionRect = new Rect2(standing * 16, 0, 16, 32);
                pair.Value.FlipH = actor.Facing == Facing.Right;
            }
        }
        if (!_normalCampaign)
        {
            _status.Text = $"{_maps[s.Map].Name}\nCelda ({s.X}, {s.Y}) · {s.Facing}\nElevación {s.Elevation} · {s.Phase}";
            _details.Text = $"Tick {s.Tick} · paso {s.StepId}\nPasos completos {s.CompletedSteps}\nTransiciones {s.Transitions}\nResultado: {s.LastOutcome}\n\nPosición: Emerald.World\nCámara: presentación\nTriggers detectados: {_session.Signals.Count(e => e.Kind == "CoordTriggerRecognized")}";
        }
        PresentBattle();
        if (_session.Events is { } events)
        {
            var e = events.Snapshot;
            if (!_normalCampaign)
                _details.Text += $"\n\nEvento: {e.Phase}\nControl: {(e.InputLocked ? "bloqueado" : "libre")}\n{e.LastResult}";
            var d = e.Dialogue;
            _dialoguePanel.Visible = d is not null;
            if (d is not null)
            {
                _dialogueSpeaker.Text = d.Speaker == "LOCALID_3" ? "Niño de Villa Raíz" : d.Speaker == "Sign" ? "Cartel" : d.Speaker;
                _dialogueText.Text = d.VisibleText ?? d.Text;
                _dialogueHint.Text = $"Z / Enter: continuar     {d.Page} / {d.PageCount}";
            }
        }
        PresentFishing();
        UpdateCampaignPresentation();
        PresentFloorDrop(fraction);
        UpdateFieldLighting();
        UpdateFollowerPresentation(s, progress);
        ObserveWorldFixes();
    }

    private Vector2 MotionPixel(TimedMovementPose motion, float fraction)
    {
        float progress = Math.Clamp((motion.ElapsedTicks + fraction) / motion.DurationTicks, 0, 1);
        return Pixel(motion.From).Lerp(Pixel(motion.To), progress).Round() + new Vector2(0, motion.OffsetY);
    }

    private TimedMovementPose? ActorMovementPose(string localId) =>
        _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == localId) ??
        (_session.Events?.IsActive != true ? _session.AmbientActorPose(localId) : null);
}
