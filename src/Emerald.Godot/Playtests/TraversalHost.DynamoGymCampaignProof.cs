using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private const string DynamoCity = "MAP_MAUVILLE_CITY";
    private const string DynamoGym = "MAP_MAUVILLE_CITY_GYM";
    private const string DynamoPackage = "legacy-route104";
    private const string DynamoBadge = "FLAG_BADGE03_GET";
    private const MoveId DynamoProofMove = MoveId.Surf;
    private static readonly string[] DynamoGymChallengers = ["gym-vivian", "gym-kirk", "gym-ben", "gym-angelo", "gym-shawn"];

    private async Task ProveDynamoGymCampaign(bool reload)
    {
        var events = _session.Events!;
        var world = _session.Catalogue.Find(DynamoGym)!;
        var trainers = events.TrainerBattles!;
        string leader = "gym-wattson";
        var cityThreshold = new MapPosition(DynamoCity, 8, 6);

        await WaitForge(() => _session.SaveBlockedReason is null, "settle gym proof Continue");
        if (reload)
        {
            if (_session.WorldSnapshot.Position != cityThreshold)
                throw new InvalidOperationException("Reload did not restore the gym exterior.");
            RequireDynamoReward();
        }
        else
        {
            if (_session.GameState.Inventory.Count(ItemId.ShockWaveTm) != 0 || _session.WorldSnapshot.Flags.Contains(DynamoBadge))
                throw new InvalidOperationException("Use a private pre-gym campaign save.");
            await PositionOfflineInteriorFixture(cityThreshold);
            // Only the party is prepared. The proof never grants a badge or trainer victory.
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.SetDeveloperLevel(_session.Party.ActiveSlot, 100); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            byte pp = MoveCatalog.Get(DynamoProofMove).Pp;
            _session.Party.UpdateSlot(_session.Party.ActiveSlot, pokemon => pokemon with
            {
                CurrentHp = pokemon.MaxHp,
                Moves = [new MoveState((int)DynamoProofMove, pp, pp)]
            });
        }

        await CrossInteriorPortal(Facing.Up, DynamoGym);
        await CaptureForgeViewport("dynamo-gym-entry");
        await Step(Facing.Up);

        if (!reload)
        {
            foreach (string trainer in DynamoGymChallengers)
            {
                if (Defeated(trainer)) continue;
                var approach = await ReachActor(trainer);
                if (Defeated(trainer)) continue; // Trainer sight may start the intended fight on arrival.
                await Speak(approach);
                await FinishInteraction(trainer);
                if (!Defeated(trainer)) throw new InvalidOperationException($"No victory for {trainer}.");
                if (_session.WorldSnapshot.Flags.Contains(DynamoBadge))
                    throw new InvalidOperationException("An ordinary Gym trainer awarded the Dynamo Badge.");
            }
            var approachLeader = await ReachActor(leader);
            if (!HasPuzzleFlag("gym-barriers-alternate") && !world.CoordEvents.Any(trigger => events.Signals.Any(signal =>
                    signal.Kind == "EventStarted" && signal.EventId == trigger.Script)))
                throw new InvalidOperationException("The route to Wattson did not exercise a gym switch.");
            await Speak(approachLeader);
            await FinishInteraction(leader);
            RequireDynamoReward();
            await CaptureForgeViewport("dynamo-gym-reward");
        }

        // This also proves the leader is reachable with the post-victory barrier state.
        await Speak(await ReachActor(leader));
        await FinishInteraction();
        RequireDynamoReward();
        await Reach((4, 19));
        await CrossInteriorPortal(Facing.Down, DynamoCity);
        if (_session.WorldSnapshot.Position == new MapPosition(DynamoCity, 8, 5))
            await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position != cityThreshold)
            throw new InvalidOperationException($"The Gym exit landed at {_session.WorldSnapshot.Position}.");
        await CaptureForgeViewport(reload ? "dynamo-gym-reloaded" : "dynamo-gym-exit");
        if (!reload) await SaveForgeCampaignProof(overwrite: true);

        void RequireDynamoReward()
        {
            if (!Defeated(leader) || !_session.WorldSnapshot.Flags.Contains(DynamoBadge) ||
                !HasPuzzleFlag("gym-puzzle-disabled") || _session.GameState.Inventory.Count(ItemId.ShockWaveTm) != 1 ||
                DynamoGymChallengers.Any(trainer => !Defeated(trainer)))
                throw new InvalidOperationException($"Dynamo reward inconsistent: leader={Defeated(leader)}, " +
                    $"badge={_session.WorldSnapshot.Flags.Contains(DynamoBadge)}, disabled={HasPuzzleFlag("gym-puzzle-disabled")}, " +
                    $"tm={_session.GameState.Inventory.Count(ItemId.ShockWaveTm)}, " +
                    $"missing={string.Join(',', DynamoGymChallengers.Where(trainer => !Defeated(trainer)))}, " +
                    $"event={events.Snapshot.LastResult}; {string.Join(" | ", events.Signals.TakeLast(6))}");
        }

        bool Defeated(string id) => _session.WorldSnapshot.Flags.Contains($"FLAG_FORGE_TRAINER_{DynamoPackage}:{id}");
        bool HasPuzzleFlag(string name) => _session.WorldSnapshot.Flags.Contains(DynamoGymFlag(name));

        async Task FinishInteraction(string? expected = null)
        {
            await AdvanceMuseumUntil(() => trainers.Phase == TrainerCampaignPhase.Active ||
                _session.SaveBlockedReason is null && !events.RequiresNeutralInput, "start trainer battle or return to field");
            if (trainers.Phase != TrainerCampaignPhase.Active) return;
            var symbol = trainers.Request!.TrainerSymbol;
            if (expected is not null && symbol != NativeWorldAdapter.AuthoredTrainerKey(DynamoPackage, expected))
                throw new InvalidOperationException($"Unexpected trainer {symbol}, expected {expected}.");
            if (expected is null && symbol == NativeWorldAdapter.AuthoredTrainerKey(DynamoPackage, leader))
                throw new InvalidOperationException("The defeated leader started another battle.");
            string id = symbol.Split(':')[^1];
            if (id == leader)
            {
                var levels = trainers.ActiveSession!.TrainerParty.Slots.OfType<PartyPokemon>().Select(p => (int)p.Pokemon.Level);
                if (!levels.SequenceEqual(new[] { 20, 20, 22, 24 }) || _session.WorldSnapshot.Flags.Contains(DynamoBadge))
                    throw new InvalidOperationException("The gym leader team or pre-victory badge state is incorrect.");
            }
            await WinForgeTrainerBattle(events, DynamoProofMove, defeatText: null, $"dynamo-{id}");
            await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput,
                "finish victory rewards");
        }

        async Task Speak(Facing direction)
        {
            await ForgeCollision(direction.ToString(), "Object");
            TrainerProofKey(Key.Z);
            await WaitForge(() => events.IsActive, "speak to the Gym trainer");
        }

        async Task Step(Facing direction)
        {
            long before = _session.Snapshot.StepId;
            Inject(direction.ToString());
            await WaitForge(() => _session.Snapshot.StepId > before, $"step {direction} in the Gym");
            Inject(null);
            await WaitForge(() => events.IsActive || _session.SaveBlockedReason is null, "settle the Gym step");
            if (events.IsActive) await FinishInteraction();
        }

        async Task<Facing> ReachActor(string actor)
        {
            (int X, int Y) Target()
            {
                var npc = _session.Actors.SingleOrDefault(item => item.LocalId == actor && item.Map == DynamoGym && !item.IsInvisible);
                if (npc is null) throw new InvalidOperationException($"No visible Gym actor {actor}.");
                return (npc.X, npc.Y);
            }
            var found = await Navigate(Target, adjacent: true);
            return DynamoGymDirections.Single(d => (found.Position.X + d.Dx, found.Position.Y + d.Dy) == found.Target).Direction;
        }

        Task Reach((int X, int Y) point) => Navigate(() => point);

        async Task<((int X, int Y) Position, (int X, int Y) Target)> Navigate(
            Func<(int X, int Y)> locate, bool adjacent = false)
        {
            for (int step = 0; step < 120; step++)
            {
                var position = _session.WorldSnapshot.Position;
                var point = ((int)position.X, (int)position.Y);
                var target = locate();
                int distance = Math.Abs(target.X - point.Item1) + Math.Abs(target.Y - point.Item2);
                if (distance == (adjacent ? 1 : 0)) return (point, target);
                var blockers = _session.Actors.Where(actor => !actor.IsInvisible && actor.Map == DynamoGym)
                    .Select(actor => ((int)actor.X, (int)actor.Y)).ToHashSet();
                var route = FindDynamoGymStep(world, point, target, adjacent, blockers, _session.WorldSnapshot.Flags);
                await Step(route);
            }
            throw new InvalidOperationException("The Gym route did not reach its destination.");
        }
    }

    private static string DynamoGymFlag(string name) => NativeWorldAdapter.FlagKey(DynamoPackage + ":" + name);

    private static readonly (Facing Direction, int Dx, int Dy)[] DynamoGymDirections =
    [
        (Facing.Up, 0, -1), (Facing.Left, -1, 0), (Facing.Right, 1, 0), (Facing.Down, 0, 1)
    ];

    private readonly record struct DynamoGymRouteNode(int X, int Y, bool Alternate, int Switch);

    private static Facing FindDynamoGymStep(WorldMap map, (int X, int Y) from, (int X, int Y) target,
        bool adjacent, HashSet<(int X, int Y)> actors, IReadOnlySet<string> flags)
    {
        string alternateFlag = DynamoGymFlag("gym-barriers-alternate");
        string[] switches = Enumerable.Range(1, 4).Select(i => DynamoGymFlag($"gym-switch-{i}")).ToArray();
        bool disabled = flags.Contains(DynamoGymFlag("gym-puzzle-disabled"));
        var triggerAt = map.CoordEvents.Where(trigger => trigger.Script.Contains(":gym-switch-", StringComparison.Ordinal))
            .ToDictionary(trigger => (trigger.X, trigger.Y), trigger => int.Parse(trigger.Script.Split('-')[^1]));
        var start = new DynamoGymRouteNode(from.X, from.Y, flags.Contains(alternateFlag), Array.FindIndex(switches, flags.Contains) + 1);
        var pending = new Queue<(DynamoGymRouteNode Node, Facing First)>();
        var visited = new HashSet<DynamoGymRouteNode> { start };
        pending.Enqueue((start, default));
        while (pending.TryDequeue(out var entry))
        {
            var current = entry.Node;
            if (Math.Abs(current.X - target.X) + Math.Abs(current.Y - target.Y) == (adjacent ? 1 : 0))
                return entry.First;
            var origin = TerrainAt(current.X, current.Y, current);
            if (origin is null) continue;
            foreach (var (direction, dx, dy) in DynamoGymDirections)
            {
                int x = current.X + dx, y = current.Y + dy;
                if (actors.Contains((x, y)) || map.Warps.Any(warp => warp.X == x && warp.Y == y) ||
                    TerrainAt(x, y, current) is not { } destination || !AllowedForgeStep(origin, destination, direction)) continue;
                var next = current with { X = x, Y = y };
                if (!disabled && triggerAt.TryGetValue((x, y), out int pressed) && pressed != current.Switch)
                    next = next with { Alternate = !current.Alternate, Switch = pressed };
                if (visited.Add(next)) pending.Enqueue((next, current == start ? direction : entry.First));
            }
        }
        throw new InvalidOperationException($"No gym route from {from} to {target}.");

        WorldCell? TerrainAt(int x, int y, DynamoGymRouteNode node)
        {
            var cell = map.Cell(x, y);
            if (cell is null || map.CellVariants?.TryGetValue((x, y), out var variants) != true) return cell;
            foreach (var variant in variants!)
            {
                int index = Array.IndexOf(switches, variant.Flag);
                bool state = variant.Flag == alternateFlag ? node.Alternate :
                    index >= 0 ? node.Switch == index + 1 : flags.Contains(variant.Flag);
                if (state == variant.WhenSet) return cell with { Collision = variant.Blocked ? (byte)1 : (byte)0 };
            }
            return cell;
        }
    }
}
