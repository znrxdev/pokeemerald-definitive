using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private static ChoiceAction NewYesNoChoice() => new("Continue?",
        [new("yes", "Yes", []), new("no", "No", [])], "no");

    private void BuildChoiceEditor(int index, ChoiceAction choice, int selected)
    {
        var prompt = new LineEdit { Name = "ChoicePrompt", Text = choice.Prompt, MaxLength = 84 };
        prompt.TextChanged += value => UpdateEventAction<ChoiceAction>(index, action => action with { Prompt = value });
        AddField(_eventProperties, "Prompt", prompt);

        // Las entradas siguen enlazadas al ID aunque se cambie la etiqueta o el orden.
        var options = new OptionButton { Name = "ChoiceOption" };
        var cancel = new OptionButton { Name = "ChoiceCancellation" };
        cancel.AddItem(Tr("Keep choice open"));
        cancel.Select(0);
        for (int i = 0; i < choice.Options.Length; i++)
        {
            var option = choice.Options[i];
            options.AddItem(ChoiceOptionName(option));
            cancel.AddItem(ChoiceOptionName(option));
            if (choice.CancelOption == option.Id)
                cancel.Select(i + 1);
        }
        cancel.ItemSelected += next =>
        {
            var id = next == 0 ? null : choice.Options[(int)next - 1].Id;
            UpdateEventAction<ChoiceAction>(index, action => action with { CancelOption = id });
        };
        AddField(_eventProperties, "On cancel", cancel);

        var commands = Row(6);
        var add = Command(commands, "Add option", () =>
        {
            var current = ((ChoiceAction)CurrentEventActions()[index]).Options;
            var added = current.Append(NewOption(current)).ToArray();
            SetChoiceOptions(index, added, added.Length - 1);
        }, "Add a response with its own action list");
        add.Disabled = choice.Options.Length >= ChoiceAction.MaxOptions;
        add.Name = "ChoiceAdd";

        if (choice.Options.Length == 0)
        {
            _eventProperties.AddChild(commands);
            return;
        }

        selected = Math.Clamp(selected, 0, choice.Options.Length - 1);
        options.Select(selected);
        options.ItemSelected += next => ShowEventActionForm(index, (int)next);
        AddField(_eventProperties, "Option", options);
        var active = choice.Options[selected];

        var label = new LineEdit { Name = "ChoiceOptionLabel", Text = active.Text, MaxLength = ChoiceAction.MaxOptionText };
        label.TextChanged += text =>
        {
            var edited = active with { Text = text };
            UpdateEventAction<ChoiceAction>(index, action => action with
            {
                Options = action.Options.Select(option => option.Id == active.Id ? option with { Text = text } : option).ToArray()
            });
            options.SetItemText(selected, ChoiceOptionName(edited));
            cancel.SetItemText(selected + 1, ChoiceOptionName(edited));
        };
        AddField(_eventProperties, "Label", label);

        var previous = Command(commands, "↑", () => Move(-1), "Move the selected option up");
        previous.Disabled = selected == 0;
        previous.Name = "ChoicePrevious";
        var next = Command(commands, "↓", () => Move(1), "Move the selected option down");
        next.Disabled = selected + 1 == choice.Options.Length;
        next.Name = "ChoiceNext";
        var remove = Command(commands, "Remove option", () =>
        {
            var current = ((ChoiceAction)CurrentEventActions()[index]).Options;
            var remaining = current.Where(option => option.Id != active.Id).ToArray();
            SetChoiceOptions(index, remaining, Math.Min(selected, remaining.Length - 1));
        }, "Remove the selected response and its actions");
        remove.Disabled = choice.Options.Length <= ChoiceAction.MinOptions;
        remove.Name = "ChoiceRemove";
        _eventProperties.AddChild(commands);
        var actions = Command(_eventProperties, Tr("Edit option actions ({0}) ›").FormatWith(active.Actions.Length),
            () => EnterEventBranch(index, EventBranchKind.Option, active.Id), "Edit the actions for this response");
        actions.Name = "ChoiceActions";

        void Move(int direction)
        {
            var current = ((ChoiceAction)CurrentEventActions()[index]).Options.ToArray();
            int destination = selected + direction;
            (current[destination], current[selected]) = (current[selected], current[destination]);
            SetChoiceOptions(index, current, destination);
        }
    }

    private string ChoiceOptionName(NativeChoiceOption option) =>
        Tr("{0} · {1}").FormatWith(option.Text, option.Id);

    private NativeChoiceOption NewOption(NativeChoiceOption[] options)
    {
        int suffix = 1;
        while (options.Any(option => option.Id.Equals($"option-{suffix}", StringComparison.OrdinalIgnoreCase)))
            suffix++;
        return new($"option-{suffix}", Tr("Option {0}").FormatWith(options.Length + 1), []);
    }

    private void SetChoiceOptions(int index, NativeChoiceOption[] options, int selected)
    {
        UpdateEventAction<ChoiceAction>(index, current => current with
        {
            Options = options,
            CancelOption = options.Any(option => option.Id == current.CancelOption) ? current.CancelOption : null
        });
        ShowEventActionForm(index, selected);
    }
}
