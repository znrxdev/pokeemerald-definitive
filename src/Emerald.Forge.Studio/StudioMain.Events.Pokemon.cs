using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private static PokemonSelectionOption NewPokemonOption(PokemonSelectionOption[] options)
    {
        int number = 1;
        while (options.Any(option => option.Id.Equals($"candidate-{number}", StringComparison.OrdinalIgnoreCase)))
            number++;
        return new($"candidate-{number}", (ushort)SpeciesId.Treecko, 5, []);
    }

    private void BuildPokemonChoiceEditor(int index, ChoosePokemonAction action, int selected)
    {
        var candidates = action.Options;
        var controls = Row(6);
        var add = Command(controls, "Add candidate", () => Save([.. candidates, NewPokemonOption(candidates)], candidates.Length),
            "Add a Pokémon with its own action branch.");
        add.Disabled = candidates.Length >= ChoosePokemonAction.MaxOptions;
        if (candidates.Length == 0)
        {
            _eventProperties.AddChild(controls);
            return;
        }

        selected = Math.Clamp(selected, 0, candidates.Length - 1);
        var candidate = candidates[selected];
        var picker = new OptionButton();
        foreach (var option in candidates)
            picker.AddItem(CandidateLabel(option));
        picker.Select(selected);
        picker.ItemSelected += choice => ShowEventActionForm(index, (int)choice);
        AddField(_eventProperties, "Candidate", picker);

        var initial = new OptionButton { Name = "InitialCandidate" };
        foreach (var option in candidates)
            initial.AddItem(CandidateLabel(option));
        initial.Select(action.InitialSelection);
        initial.ItemSelected += choice => UpdateEventAction<ChoosePokemonAction>(index,
            current => current with { InitialSelection = (int)choice });
        AddField(_eventProperties, "Initially highlighted", initial);

        EventSpecies(candidate.Species, species => Edit(option => option with { Species = species }));
        EventNumber("Level", candidate.Level, 1, level => Edit(option => option with { Level = (byte)level }), 100);
        _eventProperties.AddChild(TextLabel(Tr("Branch ID · {0}").FormatWith(candidate.Id), 12, StudioTheme.Muted));

        Command(controls, "↑", () => Move(-1), "Move the selected candidate earlier.").Disabled = selected == 0;
        Command(controls, "↓", () => Move(1), "Move the selected candidate later.").Disabled = selected == candidates.Length - 1;
        Command(controls, "Remove candidate", () => Save(candidates.Where((_, n) => n != selected).ToArray(),
            Math.Min(selected, candidates.Length - 2)), "Remove this candidate and its actions.").Disabled =
            candidates.Length <= ChoosePokemonAction.MinOptions;
        _eventProperties.AddChild(controls);

        Command(_eventProperties, Tr("Edit candidate actions ({0}) ›").FormatWith(candidate.Actions.Length),
            () => EnterEventBranch(index, EventBranchKind.Option, candidate.Id), "Actions after confirming this Pokémon.");
        var canCancel = new CheckButton
        {
            Text = Tr("Allow cancellation"),
            ButtonPressed = action.IfCancelled is not null,
            Disabled = action.IfCancelled is { Length: > 0 }
        };
        canCancel.Toggled += enabled =>
        {
            UpdateEventAction<ChoosePokemonAction>(index, current => current with { IfCancelled = enabled ? [] : null });
            ShowEventActionForm(index, selected);
        };
        _eventProperties.AddChild(canCancel);
        if (action.IfCancelled is not null)
            AddEventBranches(index, EventBranchKind.Cancelled);

        string CandidateLabel(PokemonSelectionOption option) =>
            Tr("{0} · Lv. {1}").FormatWith(EventSpeciesName(option.Species), option.Level);

        void Edit(Func<PokemonSelectionOption, PokemonSelectionOption> change)
        {
            var current = ((ChoosePokemonAction)CurrentEventActions()[index]).Options.ToArray();
            current[selected] = change(current[selected]);
            UpdateEventAction<ChoosePokemonAction>(index, draft => draft with { Options = current });
            picker.SetItemText(selected, CandidateLabel(current[selected]));
            initial.SetItemText(selected, CandidateLabel(current[selected]));
        }

        void Save(PokemonSelectionOption[] options, int selection)
        {
            UpdateEventAction<ChoosePokemonAction>(index, draft =>
            {
                string? highlighted = draft.Options.ElementAtOrDefault(draft.InitialSelection)?.Id;
                int next = Array.FindIndex(options, option => option.Id == highlighted);
                return draft with { Options = options, InitialSelection = next < 0 ? selection : next };
            });
            ShowEventActionForm(index, selection);
        }

        void Move(int offset)
        {
            var ordered = candidates.ToArray();
            int next = selected + offset;
            (ordered[next], ordered[selected]) = (ordered[selected], ordered[next]);
            Save(ordered, next);
        }
    }

    private void BuildWildBattleEditor(int index, WildBattleAction battle)
    {
        EventSpecies(battle.Species, species => UpdateEventAction<WildBattleAction>(index, current => current with { Species = species }));
        EventNumber("Level", battle.Level, 1, level =>
            UpdateEventAction<WildBattleAction>(index, current => current with { Level = (byte)level }), 100);
        EventBoolean("Allow escape", battle.AllowEscape,
            enabled => UpdateEventAction<WildBattleAction>(index, current => current with { AllowEscape = enabled }));
        EventBoolean("Allow party switching", battle.AllowPartySwitch,
            enabled => UpdateEventAction<WildBattleAction>(index, current => current with { AllowPartySwitch = enabled }));
        EventBoolean("Allow Bag", battle.AllowBag, enabled =>
        {
            UpdateEventAction<WildBattleAction>(index, current => current with
            {
                AllowBag = enabled, AllowCapture = enabled && current.AllowCapture
            });
            ShowEventActionForm(index);
        });
        if (battle.AllowBag)
            EventBoolean("Allow capture", battle.AllowCapture,
                enabled => UpdateEventAction<WildBattleAction>(index, current => current with { AllowCapture = enabled }));
        EventBoolean("Use first battle rules", battle.FirstBattle,
            enabled => UpdateEventAction<WildBattleAction>(index, current => current with { FirstBattle = enabled }));
        EventBoolean("Opponent flees at low player HP", battle.FleeOnLowPlayerHp,
            enabled => UpdateEventAction<WildBattleAction>(index, current => current with { FleeOnLowPlayerHp = enabled }));

        var recovery = new CheckButton
        {
            Text = Tr("Use standard defeat recovery"),
            ButtonPressed = battle.OnLoss is null,
            Disabled = battle.OnLoss is { Length: > 0 }
        };
        recovery.Toggled += enabled =>
        {
            UpdateEventAction<WildBattleAction>(index, current => current with { OnLoss = enabled ? null : [] });
            ShowEventActionForm(index);
        };
        _eventProperties.AddChild(recovery);
        var separateFlee = new CheckButton
        {
            Text = Tr("Separate opponent flee branch"),
            TooltipText = Tr("When off, the Escape branch handles both kinds of escape. Clear its separate actions before merging."),
            ButtonPressed = battle.OnOpponentFlee is not null,
            Disabled = battle.OnOpponentFlee is { Length: > 0 }
        };
        separateFlee.Toggled += enabled =>
        {
            UpdateEventAction<WildBattleAction>(index, current => current with { OnOpponentFlee = enabled ? [] : null });
            ShowEventActionForm(index);
        };
        _eventProperties.AddChild(separateFlee);
        AddEventBranches(index, EventBranchKind.Win, EventBranchKind.Escape, EventBranchKind.Capture);
        if (battle.OnOpponentFlee is not null)
            AddEventBranches(index, EventBranchKind.OpponentFlee);
        if (battle.OnLoss is not null)
            AddEventBranches(index, EventBranchKind.Loss);
    }
}
