using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveAuthoredWildBattle()
    {
        const string town = "MAP_OLDALE_TOWN";
        var origin = new MapPosition(town, 5, 11);
        string win = NativeWorldAdapter.FlagKey("proof-wild-won");
        string escape = NativeWorldAdapter.FlagKey("proof-wild-escaped");
        var member = _session.Party.Active ?? throw new InvalidOperationException("A usable party is required.");
        if (_session.WorldSnapshot.Position != new MapPosition(town, 5, 10))
            throw new InvalidOperationException("Start at (5,10) in the isolated Oldale project.");
        _session.SetDeveloperLevel(_session.Party.ActiveSlot, 30);
        byte pp = MoveCatalog.Get(MoveId.GigaDrain).Pp;
        _session.Party.UpdateSlot(_session.Party.ActiveSlot, current => current with
        {
            Moves = [new MoveState((int)MoveId.GigaDrain, pp, pp)]
        });
        uint before = _session.Party.Active!.Pokemon.Experience;

        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.WildBattle is not null, "activate the authored encounter");
        Inject(null);
        var battle = _session.WildBattle!;
        var events = _session.Events!;
        if (_session.WorldSnapshot.Position != origin || !events.IsActive || !events.Snapshot.InputLocked ||
            battle.RunAllowed || battle.CaptureAllowed || battle.Battle.Opponent.Species != SpeciesId.Magikarp ||
            _session.WorldSnapshot.Flags.Contains(win))
            throw new InvalidOperationException("The authored request did not suspend its event with the expected encounter.");

        await PlayDeveloperBattleToField("authored-wild", "Won", MoveId.GigaDrain);
        if (events.IsActive || _session.WorldSnapshot.Position != origin ||
            !_session.WorldSnapshot.Flags.Contains(win) || _session.WorldSnapshot.Flags.Contains(escape) ||
            _session.Party.Active is not { } active || active.Personality != member.Personality || active.Pokemon.Experience <= before)
            throw new InvalidOperationException("The authored victory branch did not preserve the party and return to the field.");
        await ForgeStep(Facing.Left);
        if (_session.WorldSnapshot.Position != new MapPosition(town, 4, 11))
            throw new InvalidOperationException("The field did not accept input after returning from the authored encounter.");

        GD.Print("FORGE_AUTHORED_WILD PASS");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}
