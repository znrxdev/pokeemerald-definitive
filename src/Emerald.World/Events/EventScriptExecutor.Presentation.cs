namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void PlayFanfare(EventOperation op, NativeEventServices? services)
    {
        (services?.Fanfare ?? throw new NotSupportedException("Source fanfare service missing.")).Play(ExecutionId, op.Argument);
        _pc++;
    }

    private void WaitFanfare(NativeEventServices? services)
    {
        if (services?.Fanfare is null)
            throw new NotSupportedException("Source fanfare wait missing.");
        if (!services.Fanfare.Complete(ExecutionId))
        {
            Context.Phase = WorldEventPhase.SuspendedForFanfare;
            return;
        }
        _pc++;
    }

    private void PlaySe(EventOperation op, NativeEventServices? services)
    {
        (services?.Sounds ?? throw new NotSupportedException("Sound request service unavailable.")).Play(ExecutionId, op.Argument);
        _pc++;
    }

    private void PlayMonCry(EventOperation op, NativeEventServices? services)
    {
        (services?.Sounds ?? throw new NotSupportedException("Source cry service unavailable."))
            .PlayCry(ExecutionId, op.Argument, op.Argument2);
        _pc++;
    }

    private void WaitForSound(EventOperation op, NativeEventServices? services)
    {
        var playback = (services?.Sounds ?? throw new NotSupportedException("Source sound wait unavailable.")).Playback();
        // Native scripts return after setting the callback and again after it reports completion.
        if (_soundWaitPc == _pc && !(op.Code == EventOpCode.WaitSe ? playback.EffectsBusy : playback.CryBusy))
        {
            _soundWaitPc = null;
            _pc++;
        }
        else
            _soundWaitPc = _pc;
        Context.Phase = WorldEventPhase.SuspendedForSound;
    }

    private void PlayBgm(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (op.Value != 0)
            (world ?? throw new InvalidOperationException("Music requires world.")).SaveMusic(op.Argument);
        (services?.Sounds ?? throw new NotSupportedException("Music request service unavailable.")).Music(ExecutionId, op.Argument, "BGM_START");
        _pc++;
    }

    private void SaveBgm(EventOperation op, WorldState? world)
    {
        (world ?? throw new InvalidOperationException("Saved music requires world.")).SaveMusic(op.Argument);
        _pc++;
    }

    private void FadeDefaultBgm(WorldState? world, NativeEventServices? services)
    {
        (services?.Sounds ?? throw new NotSupportedException("Music request service unavailable.")).Music(ExecutionId, (world ?? throw new InvalidOperationException("Default music requires world.")).MapDefaultMusic, "BGM_FADE_TO_DEFAULT");
        _pc++;
    }

    private void MoveCamera(EventOperation op, NativeEventServices? services)
    {
        var camera = services?.Camera ?? throw new NotSupportedException("Event camera unavailable.");
        int cameraDuration = op.Value;
        if (op.Code == EventOpCode.CameraMove)
        {
            if (!int.TryParse(op.Argument, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out cameraDuration))
                throw new InvalidDataException("Invalid camera movement duration.");
            camera.Move(ExecutionId, op.Value, op.Value2, cameraDuration, op.Argument2,
                op.Target == "PLAYER" ? null : op.Target);
        }
        else
            camera.Focus(ExecutionId, ResolveObjectTarget(op.Target), cameraDuration, follow: op.Value2 == 1);
        _pc++;
        if (cameraDuration == 0)
            return;
        Context.Phase = WorldEventPhase.SuspendedForCamera;
    }

    private void CameraRestore(NativeEventServices? services)
    {
        services?.Camera?.Restore(ExecutionId);
        _pc++;
    }

    private void Delay(EventOperation op)
    {
        if (op.Value < 0 || op.Value > 65535)
            throw new ArgumentOutOfRangeException(nameof(op.Value));
        if (op.Value == 0)
        {
            _pc++;
            return;
        }
        Context.DelayRemaining = op.Value;
        Context.DelayKind = "event-script";
        Context.Phase = WorldEventPhase.SuspendedForDelay;
        _pc++;
    }

    private void Emote(EventOperation op, NativeEventServices? services)
    {
        if (services?.Emotes is null)
            throw new InvalidOperationException("Emote service unavailable.");
        string targetActor = ResolveObjectTarget(op.Target);
        services.Emotes.Show(ExecutionId, targetActor, op.Argument);
        _pc++;
        if (op.Value == 0)
            return;
        _waitingEmote = targetActor;
        Context.Phase = WorldEventPhase.SuspendedForEmote;
    }

    private void WaitMessagePrinted(NativeEventServices? services)
    {
        if (services?.Dialogue is { IsFullyPrinted: false })
        {
            Context.Phase = WorldEventPhase.SuspendedForText;
            return;
        }
        _pc++;
    }

    private void WaitMessageButton(NativeEventServices? services, Func<bool>? confirmationProvider)
    {
        _pc++;
        if (confirmationProvider is not null && services?.Dialogue.IsOpen == true)
        {
            Context.Phase = WorldEventPhase.SuspendedForChoice;
            return;
        }
    }

    private void Message(EventOperation op, NativeEventServices? services, Func<bool>? confirmationProvider)
    {
        if (op.SpeciesBinding is { } binding)
            (services?.Authored ?? throw new InvalidOperationException("Missing campaign party.")).BufferSpecies(binding);
        // Native message/msgbox replaces the existing field printer.
        // PC menus intentionally keep their prompt open across a special.
        if (services?.Dialogue.IsOpen == true)
            services.Dialogue.Close();
        services?.Dialogue.Show(op.Argument);
        _pc++;
        if (op.Value == 0 && confirmationProvider is not null)
        {
            Context.Phase = WorldEventPhase.SuspendedForChoice;
            return;
        }
    }

    private void CloseMessage(NativeEventServices? services)
    {
        services?.Dialogue.Close();
        _pc++;
    }

    private static bool RetainsAcknowledgedMessage(EventOperation next) =>
        next.Code is EventOpCode.CloseMessage or EventOpCode.WaitSe or EventOpCode.WaitMonCry ||
        next is { Code: EventOpCode.Special, Argument: SourceCampaignServiceLowering.YesNoInfo } or
        { Code: EventOpCode.Choice, Menu: not null };
}
