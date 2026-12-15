using Emerald.World;

namespace Emerald.Application;

public sealed record StoryReplayDecision(
    Facing? Direction = null,
    bool Confirm = false,
    bool Interact = false,
    string Stage = "Waiting",
    CampaignBattleCommand? BattleCommand = null,
    bool? SourceAnswer = null,
    bool CancelNickname = false);

/// <summary>Reads the opening story and proposes ordinary player inputs for playtests.</summary>
public sealed class StoryReplay066(
    PlayerAvatar avatar, bool rescue = false, bool battle = false, int starter = 2, bool nickname = false)
{
    private const string BirchLab = "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB";
    private int _clockTicks;

    public bool Complete(TraversalSession session)
    {
        if (session.Events?.IsActive != false)
            return false;

        var variables = session.WorldSnapshot.Vars;
        // The battle replay also includes the rescue. Wait for the return to the lab.
        if (battle)
            return session.Snapshot.Map == BirchLab &&
                variables.GetValueOrDefault("VAR_ROUTE101_STATE") == 3 &&
                variables.GetValueOrDefault("VAR_BIRCH_LAB_STATE") == 3;

        if (rescue)
            return variables.GetValueOrDefault("VAR_ROUTE101_STATE") == 2;

        return variables.GetValueOrDefault("VAR_LITTLEROOT_RIVAL_STATE") == 3;
    }

    public StoryReplayDecision Decide(TraversalSession session)
    {
        var events = session.Events ?? throw new InvalidOperationException("Source events required.");
        if (events.Choice is { } choice)
        {
            bool asksNickname = choice.Prompt.Contains("nickname", StringComparison.OrdinalIgnoreCase);
            return new(Confirm: true, Stage: "Original source yes/no", SourceAnswer: !asksNickname || nickname);
        }
        if (events.Nickname is not null)
            return new(Stage: "Original nickname cancel", CancelNickname: true);
        if (battle && events.PokemonSelection is { } picker)
        {
            var command = picker.Confirming || picker.Selection == starter ? CampaignBattleCommand.Confirm :
                picker.Selection < starter ? CampaignBattleCommand.Right : CampaignBattleCommand.Left;
            return new(BattleCommand: command, Stage: "Choose partner");
        }
        if (battle && session.WildMenu is { } wild)
        {
            var view = wild.Snapshot;
            var command = view.Phase == "Moves" && view.MoveSelection != 0 ? CampaignBattleCommand.Up : CampaignBattleCommand.Confirm;
            return new(BattleCommand: command, Stage: "Opening encounter");
        }
        if (battle && events.StarterBattle?.Snapshot is { } encounter)
        {
            var command = CampaignBattleCommand.Confirm;
            if (encounter.Phase == "SelectingStarter" && encounter.StarterSelection != starter)
                command = encounter.StarterSelection < starter ? CampaignBattleCommand.Right : CampaignBattleCommand.Left;

            // The starter's first damaging move is in slot zero.
            if (encounter.Phase == "Moves" && encounter.MoveSelection != 0)
                command = CampaignBattleCommand.Up;
            return new(Stage: "Actual battle controls", BattleCommand: command);
        }
        if (events.Clock.Snapshot is not null)
        {
            _clockTicks++;
            return new(_clockTicks <= 12 ? Facing.Right : null, _clockTicks > 20, Stage: "Clock controls");
        }
        if (events.Snapshot.Dialogue is not null)
            return events.CanConfirmDialogue ? new(Confirm: true, Stage: "Source dialogue") : new();

        var state = session.Snapshot;
        var warp = session.WarpSnapshot;
        if (events.IsActive || events.RequiresNeutralInput || warp.InputLocked || warp.RequiresNeutralInput ||
            session.Lifecycle?.InputLocked == true || state.Phase != "Idle")
            return new();

        return ContinueOpening(session, state);
    }

    private StoryReplayDecision ContinueOpening(TraversalSession session, TraversalSnapshot state)
    {
        if (battle && state.Map == BirchLab)
            return new(Stage: "Await original lab callback");
        if (state.Map == "MAP_INSIDE_OF_TRUCK")
            return new(Facing.Right, Stage: "Leave source truck");

        var variables = session.WorldSnapshot.Vars;
        bool brendan = avatar == PlayerAvatar.Brendan;
        string own = "MAP_LITTLEROOT_TOWN_" + (brendan ? "BRENDANS" : "MAYS") + "_HOUSE_";
        string rival = "MAP_LITTLEROOT_TOWN_" + (brendan ? "MAYS" : "BRENDANS") + "_HOUSE_";
        bool beforeTv = variables.GetValueOrDefault("VAR_LITTLEROOT_INTRO_STATE") < 6;
        if (state.Map == own + "2F" && beforeTv)
            return InteractAt(session, brendan ? 5 : 3, 2, Facing.Up, "Set own clock");
        if (state.Map == own + "2F")
            return new(Toward(session, brendan ? 7 : 1, 1), Stage: "Return downstairs");
        if (state.Map == own + "1F" && beforeTv)
            return new(TowardWarp(session, own + "2F"), Stage: "Climb own stairs");
        if (state.Map == own + "1F")
            return new(Toward(session, brendan ? 8 : 2, 8), Stage: "Leave own house after TV");

        bool metRival = variables.GetValueOrDefault("VAR_LITTLEROOT_RIVAL_STATE") == 3;
        if (rescue && metRival)
        {
            if (state.Map == "MAP_LITTLEROOT_TOWN")
            {
                int exitRow = variables.GetValueOrDefault("VAR_LITTLEROOT_TOWN_STATE") == 1 ? 1 : 0;
                var direction = state is { X: 11, Y: 0 } ? Facing.Up : Toward(session, 11, exitRow);
                return new(direction, Stage: "Original twin trigger and Route101 exit");
            }
            if (state.Map == rival + "2F")
                return new(TowardWarp(session, rival + "1F"), Stage: "Leave rival bedroom");
            if (state.Map == rival + "1F")
                return new(Toward(session, brendan ? 2 : 8, 8), Stage: "Leave rival house");
        }

        if (battle && state.Map == "MAP_ROUTE101" && variables.GetValueOrDefault("VAR_ROUTE101_STATE") == 2)
            return InteractAt(session, 7, 15, Facing.Up, "Original starter bag interaction");
        if (rescue && state.Map == "MAP_ROUTE101")
            return new(Toward(session, 10, 19), Stage: "Original Birch rescue coordinate trigger");
        if (state.Map == "MAP_LITTLEROOT_TOWN")
            return new(Toward(session, brendan ? 14 : 5, 8), Stage: "Walk to rival house");
        if (state.Map == rival + "1F")
            return new(TowardWarp(session, rival + "2F"), Stage: "Climb rival stairs");
        if (state.Map == rival + "2F")
            return InteractAt(session, brendan ? 5 : 3, 5, Facing.Up, "Interact with rival source ball");

        throw new NotSupportedException("Replay reached unexpected map: " + state.Map);
    }

    private static StoryReplayDecision InteractAt(TraversalSession session, int x, int y, Facing facing, string stage)
    {
        var state = session.Snapshot;
        if (state.X != x || state.Y != y)
            return new(Toward(session, x, y), Stage: stage);
        if (state.Facing != facing)
            return new(facing, Stage: stage);
        return new(Interact: true, Stage: stage);
    }

    internal static Facing? TowardWarp(TraversalSession session, string destination)
    {
        var map = session.Catalogue.Find(session.Snapshot.Map)!;
        var warp = map.Warps.First(w => w.DestinationMap == destination);
        return Toward(session, warp.X, warp.Y);
    }

    // Keep the order stable when more than one shortest path exists.
    private static readonly (Facing Direction, int Dx, int Dy)[] _steps =
    [
        (Facing.Up, 0, -1),
        (Facing.Down, 0, 1),
        (Facing.Left, -1, 0),
        (Facing.Right, 1, 0)
    ];

    public static Facing? Toward(TraversalSession session, int x, int y, IReadOnlySet<(int X, int Y)>? avoid = null)
    {
        var state = session.Snapshot;
        var map = session.Catalogue.Find(state.Map)!;
        if (state.X == x && state.Y == y)
            return WorldWarpResolver.ArrowDirection(session.EffectiveCell(x, y)!.Behavior);

        var queue = new Queue<(int X, int Y, Facing? First)>();
        var seen = new HashSet<(int, int)> { (state.X, state.Y) };
        queue.Enqueue((state.X, state.Y, null));

        while (queue.TryDequeue(out var node))
        {
            foreach (var (direction, dx, dy) in _steps)
            {
                int nextX = node.X + dx;
                int nextY = node.Y + dy;
                if (avoid?.Contains((nextX, nextY)) == true || seen.Contains((nextX, nextY)))
                    continue;
                if (session.EffectiveCell(nextX, nextY) is not { } target)
                    continue;
                if (session.Actors.Any(actor => actor.X == nextX && actor.Y == nextY))
                    continue;

                var origin = session.EffectiveCell(node.X, node.Y)!;
                if (WorldWarpResolver.IsSupported(origin.Behavior) &&
                    WorldWarpResolver.Find(map, node.X, node.Y, origin.Elevation) >= 0)
                    origin = origin with { Behavior = 0 };

                byte elevation = target.Elevation is 0 or 15 ? origin.Elevation : target.Elevation;
                bool warp = WorldWarpResolver.Find(map, nextX, nextY, elevation) >= 0 &&
                    WorldWarpResolver.IsSupported(target.Behavior);
                if (warp)
                {
                    bool door = target.Behavior == WorldWarpResolver.AnimatedDoorBehavior;
                    if (door && direction != Facing.Up)
                        continue;
                    target = target with { Behavior = 0, Collision = door ? (byte)0 : target.Collision };
                }
                if (TerrainRules.Check(origin, target, direction, origin.Elevation) != WorldMovementBlockReason.None)
                    continue;

                Facing first = node.First ?? direction;
                if (nextX == x && nextY == y)
                    return first;
                // Crossing an unrelated warp would change maps before the next step.
                if (warp)
                    continue;
                seen.Add((nextX, nextY));
                queue.Enqueue((nextX, nextY, first));
            }
        }
        throw new InvalidOperationException($"No legal replay route from{state.Map}({state.X},{state.Y}) to({x},{y}).");
    }
}
