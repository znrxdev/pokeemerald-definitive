using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveRoxanneCall(string phase)
    {
        const string counter = "VAR_ROXANNE_CALL_STEP_COUNTER";
        const string received = "FLAG_ENABLE_ROXANNE_MATCH_CALL";
        const string call = "RustboroCity_Gym_EventScript_RegisterRoxanne";
        var events = _session.Events!;
        var menus = events.Menus!;

        await WaitForge(() => _session.SaveBlockedReason is null, "settle Match Call Continue");
        int steps = _session.WorldSnapshot.Vars.GetValueOrDefault(counter);
        if (phase == "roxanne-before")
        {
            if (steps != 248 || _session.WorldSnapshot.Flags.Contains(received))
                throw new InvalidOperationException("Use the isolated post-badge fixture before the call.");
            await PreparePokenavPosition(new("MAP_DEWFORD_TOWN", 11, 9));
            await ForgeStep(Facing.Left);
            if (_session.WorldSnapshot.Vars.GetValueOrDefault(counter) != 249 || events.IsActive)
                throw new InvalidOperationException("Roxanne called before the outdoor step threshold.");
            await SaveForgeCampaignProof(overwrite: true);
            return;
        }

        if (phase == "roxanne-receive")
        {
            if (steps != 249 || _session.WorldSnapshot.Flags.Contains(received))
                throw new InvalidOperationException("Continue lost the saved pre-call step.");
            Inject(nameof(Facing.Left));
            await WaitForge(() => events.Snapshot.EventId == call && events.IsActive, "receive the scheduled call");
            Inject(null);
            var position = _session.WorldSnapshot.Position;
            if (_session.WorldSnapshot.Flags.Contains(received) || _session.SaveBlockedReason is null)
                throw new InvalidOperationException("The call did not retain input and defer registration.");
            await AdvancePokenavScene(() => _session.SaveBlockedReason is null, "roxanne-call");
            if (_session.WorldSnapshot.Position != position || !_session.WorldSnapshot.Flags.Contains(received) ||
                _session.WorldSnapshot.Vars.GetValueOrDefault(counter) != 250)
                throw new InvalidOperationException("The call did not register Roxanne and return to the same field cell.");
            await SaveForgeCampaignProof(overwrite: true);
            return;
        }

        if (steps != 250 || !_session.WorldSnapshot.Flags.Contains(received))
            throw new InvalidOperationException("Continue lost Roxanne's completed call.");
        await ForgeStep(Facing.Right);
        TrainerProofKey(Key.Enter);
        await ChoosePokenavEntry(menus, "POKéNAV");
        await ChoosePokenavEntry(menus, "MATCH CALL");
        if (menus.Snapshot.Entries.Count(entry => entry == "ROXANNE") != 1 || events.IsActive)
            throw new InvalidOperationException("Roxanne was missing or registered twice after reload.");
        await ChoosePokenavEntry(menus, "ROXANNE");
        await ChoosePokenavEntry(menus, "CALL");
        await CaptureForgeViewport("roxanne-contact");
    }
}
