using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;

internal static class ForgeCatalog
{
    public static object Describe(string[] command) => command switch
    {
        ["catalog", "contracts"] => Contracts(),
        ["catalog", "items"] => Items(""),
        ["catalog", "items", var search] => Items(search),
        ["catalog", "species"] => Species(""),
        ["catalog", "species", var search] => Species(search),
        ["catalog", "trainers"] => Trainers(""),
        ["catalog", "trainers", var search] => Trainers(search),
        _ => throw new ArgumentException("Use catalog contracts, catalog trainers [SEARCH], catalog species [SEARCH] or catalog items [SEARCH].")
    };

    public static object Summarize(ForgeProjectFile source) => new
    {
        source.Project.Id, source.Project.Name, source.Project.SchemaVersion, source.Fingerprint,
        trainers = source.Project.Trainers?.Select(t => t.Id).ToArray() ?? [],
        maps = source.Project.Maps.Select(map => new
        {
            map.Id, map.Name, map.CampaignBase, map.Spawn, map.Connections, map.StepTriggers,
            actors = map.Actors.Select(a => new { a.Id, a.At, a.Event }),
            inheritedActors = map.InheritedActors ?? [],
            events = map.Events.Select(e => e.Id),
            hasEntry = map.OnTransition is not null
        })
    };

    private static object Contracts()
    {
        // Los discriminadores y propiedades son los que conoce el serializador del proyecto.
        var options = new JsonSerializerOptions(NativeContentJson.Options)
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };
        string[] Fields(Type type) => options.GetTypeInfo(type).Properties
            .Where(field => field.Set is not null).Select(field => field.Name).ToArray();
        object Variants(Type type) => options.GetTypeInfo(type).PolymorphismOptions!.DerivedTypes
            .Select(variant => new { id = variant.TypeDiscriminator, fields = Fields(variant.DerivedType) }).ToArray();
        return new
        {
            NativeContentJson.SchemaVersion,
            actions = Variants(typeof(NativeAction)),
            activation = new { fields = Fields(typeof(StoryActivation)), phases = new[] { "warp", "frame" } },
            pokemonReceipt = "Issue a local ID. Read it as ID or project:ID from a condition, campaign message or nickname.",
            fanfares = FanfareCatalog.Tracks.Order(StringComparer.Ordinal).ToArray(),
            choice = new
            {
                option = Fields(typeof(NativeChoiceOption)),
                branchSegment = "option:<id>",
                ChoiceAction.MinOptions,
                ChoiceAction.MaxOptions,
                ChoiceAction.MaxOptionText,
                cancellation = "Set cancelOption to an option ID. Omit it to require a selection.",
                campaign = "Use textId with an empty prompt. For yesNo, supply yes and no in order and cancel to no.",
                repetition = "Set repeatOption to the ID that asks again. For another campaign prompt, add repeatTextId."
            },
            pokemonSelection = new
            {
                option = Fields(typeof(PokemonSelectionOption)),
                branchSegment = "option:<id>",
                cancelSegment = "ifCancelled",
                ChoosePokemonAction.MinOptions,
                ChoosePokemonAction.MaxOptions,
                cancellation = "Supply ifCancelled, even an empty array, to enable cancellation."
            },
            wildBattle = new
            {
                branches = new[] { "onWin", "onLoss", "onEscape", "onCapture" },
                recovery = "Omit onLoss for ordinary defeat recovery. Use a branch to resume the event on defeat."
            },
            starter = new { map = ChooseStarterAction.MapId, eventId = ChooseStarterAction.EventId },
            eventFields = Fields(typeof(NativeEvent)),
            trigger = Fields(typeof(NativeStepTrigger)),
            story = Fields(typeof(StoryBindings)),
            storyStep = Fields(typeof(StoryStep)),
            trainer = Fields(typeof(NativeTrainerDefinition)),
            trainerContact = Fields(typeof(NativeTrainerContact)),
            partyMember = Fields(typeof(NativeTrainerMember)),
            trainerSight = Fields(typeof(NativeTrainerSight)),
            actor = Fields(typeof(NativeActor)),
            segment = Fields(typeof(MovementSegment)),
            movementSpeeds = Enum.GetValues<NativeWalkSpeed>(),
            actorPlacement = new
            {
                SetActorPositionAction.MaxConnectedDepth,
                localNpc = "A scene may place an NPC on represented local terrain. Any departure must use a valid destination.",
                player = "Choose a walkable tile or an owned open doorway.",
                connectedNpc = "Choose a walkable tile in the connected map strip, using source-relative coordinates."
            },
            conditions = Variants(typeof(NativeCondition)),
            comparisons = Enum.GetValues<NativeComparison>(),
            expressions = Enum.GetValues<EmoteExpression>(),
            badges = ForgeWorkspace.BadgeNames.Select((name, index) => new { id = index + 1, name }),
            entry = new
            {
                onTransition = Fields(typeof(NativeMapEntry)), placement = Fields(typeof(NativeEntryPlacement)),
                variable = Fields(typeof(NativeEntryVariable)), avatarGraphics = Fields(typeof(NativeAvatarGraphics)),
                graphic = Fields(typeof(NativeEntryGraphic))
            },
            NativeContentValidation.MaxConditionDepth, NativeContentValidation.MaxConditionNodes
        };
    }

    private static object Trainers(string query) => new
    {
        campaignTrainers = Emerald.Battle.SourceTrainerParties.Symbols
            .Where(symbol => symbol.Contains(query, StringComparison.OrdinalIgnoreCase))
    };

    private static object Species(string query) => new
    {
        species = SpeciesCatalog.ValidatedMetadata.Values
            .Where(entry => entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                ushort.TryParse(query, out ushort id) && entry.Id == id)
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => new { id = entry.Id, name = entry.Name })
    };

    private static object Items(string query) => new
    {
        items = ItemCatalog.DefinedItems.Distinct().Where(id => id != 0).Select(value =>
        {
            ushort id = (ushort)value;
            ItemCatalog.TryGet(id, out var metadata);
            string symbol = value.ToString();
            return new { id, symbol, name = metadata?.Name ?? symbol, identifier = metadata?.Identifier };
        }).Where(item => item.symbol.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.identifier?.Contains(query, StringComparison.OrdinalIgnoreCase) == true ||
            ushort.TryParse(query, out ushort id) && item.id == id)
    };
}
