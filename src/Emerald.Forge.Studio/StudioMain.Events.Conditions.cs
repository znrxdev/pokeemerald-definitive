using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private enum Requirement { Inventory, BadgeCount, Badge, Flag, Variable, Trainer, PartyCount, Species, FieldMove, PokemonReceipt, All, Any, Not }

    private static readonly string[] BadgeNames =
        ["Stone Badge", "Knuckle Badge", "Dynamo Badge", "Heat Badge", "Balance Badge", "Feather Badge", "Mind Badge", "Rain Badge"];

    private static string ComparisonSign(NativeComparison comparison) => comparison switch
    {
        NativeComparison.Equal => "=",
        NativeComparison.NotEqual => "≠",
        NativeComparison.LessThan => "<",
        NativeComparison.LessThanOrEqual => "≤",
        NativeComparison.GreaterThan => ">",
        NativeComparison.GreaterThanOrEqual => "≥",
        _ => "?"
    };

    private NativeCondition NewRequirement(Requirement kind) => kind switch
    {
        Requirement.Inventory => new ItemCountCondition((ushort)ItemId.Potion, NativeComparison.GreaterThanOrEqual, 1),
        Requirement.BadgeCount => new BadgeCountCondition(NativeComparison.GreaterThanOrEqual, 1),
        Requirement.Badge => new HasBadgeCondition(1),
        Requirement.Flag => new FlagCondition(""),
        Requirement.Variable => new VariableCondition("", NativeComparison.Equal, 0),
        Requirement.Trainer => new TrainerDefeatedCondition(_source?.Project.Trainers?.FirstOrDefault()?.Id ?? ""),
        Requirement.PartyCount => new PartyCountCondition(NativeComparison.GreaterThanOrEqual, 1),
        Requirement.FieldMove => new FieldMoveCondition(FieldMove.Cut),
        Requirement.Species => new HasSpeciesCondition((ushort)SpeciesId.Treecko),
        Requirement.PokemonReceipt => new HasReceivedPokemonCondition(""),
        Requirement.All => new AllCondition([NewRequirement(Requirement.Inventory)]),
        Requirement.Any => new AnyCondition([NewRequirement(Requirement.Inventory)]),
        _ => new NotCondition(NewRequirement(Requirement.Inventory))
    };

    private string RequirementSummary(NativeCondition condition) => condition switch
    {
        ItemCountCondition c => $"{ItemName(c.Item)} {ComparisonSign(c.Operator)} {c.Value}",
        BadgeCountCondition c => Tr("Badge count · {0} {1}").FormatWith(ComparisonSign(c.Operator), c.Value),
        HasBadgeCondition c => Tr("Has badge · {0}").FormatWith(BadgeNames.ElementAtOrDefault(c.Badge - 1) ?? "?"),
        FlagCondition c => Tr("Flag set · {0}").FormatWith(c.Flag),
        VariableCondition c => $"{c.Variable} {ComparisonSign(c.Operator)} {c.Value}",
        TrainerDefeatedCondition c => Tr("Defeated · {0}").FormatWith(c.Trainer),
        PartyCountCondition c => Tr("Party count · {0} {1}").FormatWith(ComparisonSign(c.Operator), c.Value),
        FieldMoveCondition c => Tr("Party knows · {0}").FormatWith(c.Move.ToString()),
        HasSpeciesCondition c => Tr("Party has · {0}").FormatWith(EventSpeciesName(c.Species)),
        HasReceivedPokemonCondition c => Tr("Received Pokémon · {0}").FormatWith(c.Receipt),
        AllCondition c => Tr("All conditions · {0}").FormatWith(c.Conditions.Length),
        AnyCondition c => Tr("Any condition · {0}").FormatWith(c.Conditions.Length),
        NotCondition c => Tr("Not · {0}").FormatWith(RequirementSummary(c.Condition)),
        _ => Tr("Unknown condition")
    };

    private static NativeCondition[] ChildrenOf(NativeCondition node) => node switch
    {
        AllCondition all => all.Conditions,
        AnyCondition any => any.Conditions,
        NotCondition inverse => [inverse.Condition],
        _ => []
    };

    private static NativeCondition WithChildren(NativeCondition node, NativeCondition[] children) => node switch
    {
        AllCondition => new AllCondition(children),
        AnyCondition => new AnyCondition(children),
        NotCondition => new NotCondition(children.Single()),
        _ => throw new InvalidOperationException("Select a condition group.")
    };

    // Solo se copian las ramas del borrador entre la raíz y la selección actual.
    private static NativeCondition ReplaceRequirement(NativeCondition root, ReadOnlySpan<int> path, NativeCondition replacement)
    {
        if (path.IsEmpty) return replacement;
        NativeCondition[] copy = [.. ChildrenOf(root)];
        copy[path[0]] = ReplaceRequirement(copy[path[0]], path[1..], replacement);
        return WithChildren(root, copy);
    }

    private void BuildRequirementEditor(int index, IfAction action, int[] path)
    {
        ReplaceChildren(_eventProperties);
        _eventPropertiesScroll.ScrollVertical = 0;
        var current = action.Condition;
        var parents = new List<string>();
        foreach (int child in path)
        {
            parents.Add(current switch { AllCondition => Tr("All"), AnyCondition => Tr("Any"), _ => Tr("Not") });
            current = ChildrenOf(current)[child];
        }
        void Open(int[] target) => BuildRequirementEditor(index, (IfAction)CurrentEventActions()[index], target);
        void Edit(NativeCondition changed)
        {
            current = changed;
            UpdateEventAction<IfAction>(index, draft =>
                draft with { Condition = ReplaceRequirement(draft.Condition, path, changed) });
        }
        if (path.Length > 0)
        {
            var top = Row(8);
            Command(top, "‹ Parent condition", () => Open(path[..^1]), "Return to the enclosing requirement.");
            top.AddChild(TextLabel(string.Join(" › ", parents), 13, StudioTheme.Accent));
            _eventProperties.AddChild(top);
        }
        else
            AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);

        var kind = current switch
        {
            ItemCountCondition => Requirement.Inventory, BadgeCountCondition => Requirement.BadgeCount,
            HasBadgeCondition => Requirement.Badge, FlagCondition => Requirement.Flag,
            VariableCondition => Requirement.Variable, TrainerDefeatedCondition => Requirement.Trainer,
            PartyCountCondition => Requirement.PartyCount, HasSpeciesCondition => Requirement.Species,
            FieldMoveCondition => Requirement.FieldMove,
            HasReceivedPokemonCondition => Requirement.PokemonReceipt,
            AllCondition => Requirement.All, AnyCondition => Requirement.Any, _ => Requirement.Not
        };
        (Requirement, string)[] kinds =
        [
            (Requirement.Inventory, Tr("Inventory quantity")), (Requirement.BadgeCount, Tr("Badge count")),
            (Requirement.Badge, Tr("Has badge")), (Requirement.Flag, Tr("Flag set")),
            (Requirement.Variable, Tr("Variable")), (Requirement.Trainer, Tr("Trainer defeated")),
            (Requirement.PartyCount, Tr("Party count")), (Requirement.Species, Tr("Species in party")),
            (Requirement.FieldMove, Tr("Party knows a field move")),
            (Requirement.PokemonReceipt, Tr("Pokémon gift received")),
            (Requirement.All, Tr("All conditions")), (Requirement.Any, Tr("Any condition")),
            (Requirement.Not, Tr("Not"))
        ];
        if (path.Length + 1 >= NativeContentValidation.MaxConditionDepth)
            kinds = kinds[..^3];
        EventChoice("Condition", kinds, kind, selected =>
        {
            if (selected == kind) return;
            var children = ChildrenOf(current);
            NativeCondition next = selected switch
            {
                Requirement.All => new AllCondition(kind == Requirement.Any ? children : [current]),
                Requirement.Any => new AnyCondition(kind == Requirement.All ? children : [current]),
                Requirement.Not => new NotCondition(current),
                _ => NewRequirement(selected)
            };
            if (children.Length != 0 && ChildrenOf(next).Length == 0)
            {
                EventError(Tr("Open a child or select ‘Unwrap’ before replacing a group."));
                Open(path);
                return;
            }
            EventError("");
            Edit(next);
            Open(path);
        });
        void Compare(NativeComparison selected, Action<NativeComparison> change) =>
            EventChoice("Compare", Enum.GetValues<NativeComparison>().Select(op => (op, ComparisonSign(op))).ToArray(), selected, change);
        switch (current)
        {
            case ItemCountCondition item:
                EventItemChoice(item.Item, id => Edit(((ItemCountCondition)current) with { Item = id }), false);
                Compare(item.Operator, op => Edit(((ItemCountCondition)current) with { Operator = op }));
                EventNumber("Quantity", item.Value, 0, value => Edit(((ItemCountCondition)current) with { Value = value }));
                break;
            case BadgeCountCondition count:
                Compare(count.Operator, op => Edit(((BadgeCountCondition)current) with { Operator = op }));
                EventNumber("Badges", count.Value, 0, value => Edit(((BadgeCountCondition)current) with { Value = value }), 8);
                break;
            case PartyCountCondition count:
                Compare(count.Operator, op => Edit(((PartyCountCondition)current) with { Operator = op }));
                EventInteger("Party size", count.Value, 0, 6, value => Edit(((PartyCountCondition)current) with { Value = value }));
                break;
            case FieldMoveCondition move:
                EventChoice("Field move", Enum.GetValues<FieldMove>().Select(m => (m, m.ToString())).ToArray(),
                    move.Move, value => Edit(new FieldMoveCondition(value)));
                break;
            case HasSpeciesCondition species:
                EventSpecies(species.Species, id => Edit(new HasSpeciesCondition(id)));
                break;
            case HasReceivedPokemonCondition gift:
                EventText("Receipt (ID or project:ID)", gift.Receipt, id => Edit(new HasReceivedPokemonCondition(id)));
                break;
            case HasBadgeCondition badge:
                EventChoice("Badge", BadgeNames.Select((name, i) => ((ushort)(i + 1), Tr(name))).ToArray(),
                    badge.Badge, value => Edit(new HasBadgeCondition(value)));
                break;
            case FlagCondition flag:
                EventText("Flag ID", flag.Flag, id => Edit(new FlagCondition(id)));
                break;
            case VariableCondition variable:
                EventText("Variable ID", variable.Variable, id => Edit(((VariableCondition)current) with { Variable = id }));
                Compare(variable.Operator, op => Edit(((VariableCondition)current) with { Operator = op }));
                EventNumber("Value", variable.Value, 0, value => Edit(((VariableCondition)current) with { Value = value }));
                break;
            case TrainerDefeatedCondition trainer:
                EventTrainerChoice(trainer.Trainer, id => Edit(new TrainerDefeatedCondition(id)));
                break;
            default:
                RequirementGroup(current, child => Open([.. path, child]), changed => { Edit(changed); Open(path); });
                break;
        }
    }

    private static string EventSpeciesName(ushort species) =>
        SpeciesCatalog.TryGetMetadata(species, out var entry) ? entry.Name : species.ToString();

    private void EventSpecies(ushort species, Action<ushort> edit)
    {
        var picker = BuildSpeciesPicker();
        picker.Select(picker.GetItemIndex(species));
        picker.ItemSelected += index => edit((ushort)picker.GetItemId((int)index));
        AddField(_eventProperties, "Species", picker);
    }

    private void RequirementGroup(NativeCondition group, Action<int> open, Action<NativeCondition> change)
    {
        var children = ChildrenOf(group);
        _eventProperties.AddChild(TextLabel(group switch
        {
            AllCondition => "Every requirement must pass.",
            AnyCondition => "At least one requirement must pass.",
            _ => "Invert the result of this requirement."
        }, 13, StudioTheme.Muted));
        if (group is not NotCondition)
            Command(_eventProperties, "Add requirement", () =>
                change(WithChildren(group, [.. children, NewRequirement(Requirement.Inventory)])), "Append an editable condition.");
        for (int i = 0; i < children.Length; i++)
        {
            int index = i;
            var row = Row(5);
            var inspect = Command(row, RequirementSummary(children[i]) + " ›", () => open(index), "Edit this requirement.");
            inspect.ClipText = true;
            inspect.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (children.Length == 1)
                Command(row, "Unwrap", () => change(children[0]), "Keep the inner condition and discard its wrapper.");
            else
            {
                void Move(int offset)
                {
                    NativeCondition[] ordered = [.. children];
                    int target = index + offset;
                    (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
                    change(WithChildren(group, ordered));
                }
                Command(row, "↑", () => Move(-1), "Move earlier").Disabled = i == 0;
                Command(row, "↓", () => Move(1), "Move later").Disabled = i == children.Length - 1;
                Command(row, "Remove", () => change(WithChildren(group, children.Where((_, n) => n != index).ToArray())),
                    "Remove this requirement.");
            }
            _eventProperties.AddChild(row);
        }
    }
}
