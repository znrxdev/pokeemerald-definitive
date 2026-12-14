using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private Button _servicesButton = null!;
    private ConfirmationDialog? _servicesDialog;

    private void ShowServices()
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        var dialog = new ConfirmationDialog
        {
            Title = Tr("Map services") + " · " + map.Name,
            OkButtonText = Tr("Apply"), DialogHideOnOk = false
        };
        _servicesDialog = dialog;
        AddChild(dialog);
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                _servicesDialog = null;
                dialog.QueueFree();
            }
        };
        var body = Column(8);
        dialog.AddChild(body);
        var tabs = new TabContainer { CustomMinimumSize = new Vector2(550, 330), SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(tabs);
        var form = Column(8);
        var notice = TextLabel("", 13, StudioTheme.Muted);
        notice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Func<NativeProject> apply = () => source.Project;
        if (map.Shop is { } shop)
        {
            form.Name = "Shop";
            tabs.AddChild(form);
            var readShop = BuildStockForm(form, shop);
            apply = () => ForgeWorkspace.SetShop(source.Project, map.Id, readShop());
        }
        else if (map.Events.FirstOrDefault(entry => entry.PokemonCenter is not null) is { } nurse)
        {
            form.Name = "Nurse";
            tabs.AddChild(form);
            var question = new TextEdit { Text = nurse.PokemonCenter!.Prompt, CustomMinimumSize = new Vector2(510, 150),
                WrapMode = TextEdit.LineWrappingMode.Boundary };
            form.AddChild(TextLabel("Nurse greeting and healing question", 15));
            form.AddChild(question);
            form.AddChild(TextLabel(@"Keep \n for a line and \p for a new page. The player chooses Yes or No.", 13));
            apply = () => ForgeWorkspace.PutEvent(source.Project, map.Id,
                nurse with { PokemonCenter = new(question.Text) });
        }
        var edits = new List<Func<NativeEvent>>();
        foreach (var entry in map.Events)
        {
            if (entry.Scene is { } scene)
            {
                edits.Add(BuildScenePage(tabs, map, entry, scene));
                continue;
            }
            if (entry.ConditionalDialogue is not { } dialogue) continue;
            var page = Column(5);
            page.Name = entry.Id.Split('_').Last();
            tabs.AddChild(page);
            page.AddChild(TextLabel(entry.Id, 13));
            page.AddChild(TextLabel(dialogue.Flag, 14));
            var before = new TextEdit { Text = dialogue.Before, CustomMinimumSize = new Vector2(480, 85), WrapMode = TextEdit.LineWrappingMode.Boundary };
            var after = new TextEdit { Text = dialogue.After, CustomMinimumSize = new Vector2(480, 85), WrapMode = TextEdit.LineWrappingMode.Boundary };
            page.AddChild(TextLabel("Before", 13));
            page.AddChild(before);
            page.AddChild(TextLabel("After", 13));
            page.AddChild(after);
            edits.Add(() => entry with { ConditionalDialogue = dialogue with { Before = before.Text, After = after.Text } });
        }
        body.AddChild(notice);
        dialog.Confirmed += () =>
        {
            try
            {
                var updated = apply();
                foreach (var edit in edits)
                    updated = ForgeWorkspace.PutEvent(updated, map.Id, edit());
                var errors = ForgeWorkspace.Validate(source with { Project = updated });
                if (errors.Count > 0)
                {
                    notice.Text = $"{errors[0].Location} · {errors[0].Message}";
                    return;
                }
                Commit(updated);
                dialog.Hide();
            }
            catch (Exception error) when (error is ArgumentException or InvalidDataException or NativeContentException)
            {
                notice.Text = error.Message;
            }
        };
        dialog.PopupCentered(new Vector2I(600, 390));
    }

    private Func<NativeEvent> BuildScenePage(TabContainer tabs, NativeMap map, NativeEvent entry, NativeCampaignScene scene)
    {
        var page = Column(6);
        page.Name = entry.Id.Split('_').Last();
        tabs.AddChild(page);
        var lines = new Dictionary<string, string>(scene.Lines);
        var choices = new OptionButton();
        foreach (var id in lines.Keys)
            choices.AddItem(id);
        page.AddChild(choices);
        var text = new TextEdit { CustomMinimumSize = new Vector2(480, 115), Text = lines[choices.Text],
            WrapMode = TextEdit.LineWrappingMode.Boundary };
        page.AddChild(text);
        text.TextChanged += () => lines[choices.Text] = text.Text;
        choices.ItemSelected += _ => text.Text = lines[choices.Text];
        page.AddChild(TextLabel("Coordinated walks · timing and story events are linked", 13));
        var routes = new OptionButton();
        foreach (var id in scene.Walks.Keys)
            routes.AddItem(id);
        page.AddChild(routes);
        var summary = TextLabel("", 14);
        summary.CustomMinimumSize = new Vector2(480, 52);
        summary.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        summary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        page.AddChild(summary);
        void Refresh() => summary.Text = string.Join("  →  ", scene.Walks[routes.Text]
            .Select(step => $"{step.Direction} × {step.Tiles}"));
        routes.ItemSelected += _ => Refresh();
        Refresh();
        CheckButton? explicitStarter = null;
        if (ChooseStarterAction.CanUseInLinkedScene(map, entry))
        {
            explicitStarter = new CheckButton
            {
                Name = "ExplicitStarter", Text = Tr("Explicit starter selection"),
                ButtonPressed = entry.Actions is [ChooseStarterAction],
                TooltipText = Tr("Use the campaign starter action at the registered selection point. Turn off to use the linked default.")
            };
            page.AddChild(explicitStarter);
        }
        return () => entry with
        {
            Scene = scene with { Lines = lines },
            Actions = explicitStarter is null ? entry.Actions : explicitStarter.ButtonPressed ? [new ChooseStarterAction()] : []
        };
    }

    private Func<NativeShop> BuildStockForm(VBoxContainer form, NativeShop shop)
    {
        // Cada fase conserva su propia lista. El orden de las filas decide qué stock recibe el jugador.
        var stock = shop.Stock.ToArray();
        var tiers = new OptionButton { Name = "StockConditions" };
        foreach (var row in stock)
            tiers.AddItem(row.RequiredFlag ?? "Default inventory");
        form.AddChild(tiers);
        var items = new TextEdit { Name = "StockItems", CustomMinimumSize = new Vector2(480, 170) };
        form.AddChild(items);
        var controls = Row(6);
        form.AddChild(controls);
        var choices = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var item in NativeShop.AvailableItems)
            choices.AddItem(item);
        controls.AddChild(choices);
        int selected = 0;
        void Store() => stock[selected] = stock[selected] with
        {
            Items = items.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        };
        items.Text = string.Join("\n", stock[0].Items);
        tiers.ItemSelected += index =>
        {
            Store();
            selected = (int)index;
            items.Text = string.Join("\n", stock[selected].Items);
        };
        var add = new Button { Text = "Add item" };
        controls.AddChild(add);
        add.Pressed += () =>
        {
            Store();
            if (!stock[selected].Items.Contains(choices.Text))
                items.Text = string.Join("\n", stock[selected].Items.Append(choices.Text));
        };
        form.AddChild(TextLabel("One item per line. Delete or move lines to change the list. Prices come from the game.", 12));
        return () => { Store(); return new NativeShop(stock); };
    }
}
