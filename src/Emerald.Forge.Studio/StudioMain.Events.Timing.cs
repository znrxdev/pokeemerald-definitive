using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private const int SimulationHz = 60;

    private Label RouteLabel(string caption)
    {
        var label = TextLabel(caption, 13, StudioTheme.Muted);
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        return label;
    }

    private static MoveActorAction NewWalk(string actor) =>
        MoveActorAction.FromPath(actor, [new(NativeFacing.Down, 1)]);

    private string TickDuration(int ticks) => Tr("{0} ticks ({1} s)").FormatWith(ticks, (ticks / (double)SimulationHz).ToString("0.00"));

    private SpinBox TickInput(int value, int minimum) => new()
    {
        MinValue = minimum, MaxValue = WaitAction.MaxTicks, Step = 1, Value = value, Suffix = Tr("ticks"),
        CustomMinimumSize = new Vector2(115, 0), TooltipText = Tr("60 simulation ticks = 1 second.")
    };

    private void BuildEmoteEditor(int index, EmoteAction emote)
    {
        var actor = EventActorPicker(emote.Actor, "EmoteActor");
        actor.ItemSelected += selected => UpdateEventAction<EmoteAction>(index,
            action => action with { Actor = actor.GetItemText((int)selected) });
        AddField(_eventProperties, "Actor", actor);
        EventChoice("Expression", [(EmoteExpression.Exclamation, Tr("Exclamation"))], emote.Expression,
            value => UpdateEventAction<EmoteAction>(index, action => action with { Expression = value }));
        EventBoolean("Wait for completion", emote.WaitForCompletion,
            value => UpdateEventAction<EmoteAction>(index, action => action with { WaitForCompletion = value }));

        var preview = Row(8);
        _eventProperties.AddChild(preview);
        using var stream = typeof(StudioMain).Assembly.GetManifestResourceStream("Emotes.Exclamation.png");
        if (stream is not null)
        {
            byte[] png = new byte[stream.Length];
            stream.ReadExactly(png);
            using var image = new Image();
            if (image.LoadPngFromBuffer(png) == Error.Ok)
                preview.AddChild(new TextureRect
                {
                    Name = "EmotePreview", Texture = ImageTexture.CreateFromImage(image), TextureFilter = TextureFilterEnum.Nearest,
                    CustomMinimumSize = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
                });
        }
        preview.AddChild(RouteLabel(Tr("Duration · {0}").FormatWith(TickDuration(Emerald.World.SourceSceneRules066.ExclamationTicks))));
    }

    private void BuildWaitEditor(int index, WaitAction wait)
    {
        var input = TickInput(wait.Ticks, 1);
        AddField(_eventProperties, "Wait for", input);
        var duration = TextLabel(TickDuration(wait.Ticks), 14, StudioTheme.Accent);
        _eventProperties.AddChild(duration);
        _eventProperties.AddChild(TextLabel("60 ticks = 1 second. The next action starts after this pause.", 13, StudioTheme.Muted));
        input.ValueChanged += value =>
        {
            UpdateEventAction<WaitAction>(index, action => action with { Ticks = (int)value });
            duration.Text = TickDuration((int)value);
        };
    }

    private void GroupAdjacentMoves(int index)
    {
        var actions = CurrentEventActions();
        if (actions[index] is not MoveActorAction first || actions[index + 1] is not MoveActorAction second) return;
        if (first.Actor == second.Actor)
        {
            EventError(Tr("Choose different actors before grouping their routes."));
            return;
        }
        SetEventActions([.. actions.Take(index), new ParallelMovementAction([first, second]), .. actions.Skip(index + 2)]);
        RefreshEventActions(index);
    }

    private void BuildGroupEditor(int index, ParallelMovementAction group, int participant)
    {
        var bar = Row(6);
        _eventProperties.AddChild(bar);
        bar.AddChild(RouteLabel("Edit route"));
        var routes = new OptionButton { Name = "Participants", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bar.AddChild(routes);
        var moves = group.Movements;
        for (int i = 0; i < moves.Length; i++)
            routes.AddItem(Caption(i));
        routes.Select(participant);
        routes.ItemSelected += selected => ShowEventActionForm(index, (int)selected);
        var add = Command(bar, "Add actor", AddParticipant, "Add another simultaneous route.");
        var remove = Command(bar, "Remove actor", RemoveParticipant, "Remove this route from the group.");
        remove.Disabled = moves.Length <= 2;
        Command(bar, "Split", Split, "Run the routes one after another in the listed order.");
        RefreshOptions();

        BuildPathEditor(index, moves[participant], changed =>
        {
            // El borrador y el historial comparten los registros hasta la primera edición.
            moves = [.. moves];
            moves[participant] = changed;
            SaveGroup();
            routes.SetItemText(participant, Caption(participant));
            RefreshOptions();
        }, moves.Where((_, i) => i != participant).Select(m => m.Actor).ToHashSet(StringComparer.Ordinal));

        string Caption(int i) => $"{i + 1}.  {moves[i].Actor} · {TickDuration(moves[i].DurationTicks)}";

        void SaveGroup() => UpdateEventAction<ParallelMovementAction>(index, current => current with { Movements = moves });

        string? AvailableActor() => ActiveMap!.Actors.Select(npc => npc.Id).Prepend("PLAYER")
            .FirstOrDefault(actor => moves.All(m => m.Actor != actor));

        void RefreshOptions()
        {
            add.Disabled = moves.Length >= ParallelMovementAction.MaxActors || AvailableActor() is null;
            routes.TooltipText = string.Join("\n", Enumerable.Range(0, moves.Length).Select(Caption));
        }

        void AddParticipant()
        {
            if (AvailableActor() is not { } actor || moves.Length >= ParallelMovementAction.MaxActors) return;
            moves = [.. moves, NewWalk(actor)];
            SaveGroup();
            ShowEventActionForm(index, moves.Length - 1);
        }

        void RemoveParticipant()
        {
            moves = moves.Where((_, i) => i != participant).ToArray();
            SaveGroup();
            ShowEventActionForm(index, Math.Min(participant, moves.Length - 1));
        }

        void Split()
        {
            var actions = CurrentEventActions();
            SetEventActions([.. actions.Take(index), .. moves, .. actions.Skip(index + 1)]);
            RefreshEventActions(index + participant);
        }
    }
}
