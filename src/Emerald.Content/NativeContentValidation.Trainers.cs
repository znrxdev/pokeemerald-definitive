using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static void ValidateTrainerSight(NativeTrainerSight sight, string at,
        IReadOnlyDictionary<string, NativeTrainerDefinition> trainers, Action<string, string, string> error)
    {
        if (sight.Trainer is null || !trainers.ContainsKey(sight.Trainer))
            error("unknown-trainer", $"{at}/trainer", "Choose a trainer defined in this package.");
        if (sight.StopAfterBadge is < 1 or > 8)
            error("trainer-badge", at, "Choose a badge from 1 to 8.");
        if (sight.Range is < 1 or > 8)
            error("trainer-sight-range", $"{at}/range", "Use a line-of-sight range from 1 to 8 tiles.");
        if (!IsDialogue(sight.Defeat) || sight.Intro is { } intro && !IsDialogue(intro))
            error("trainer-dialogue", at, "Provide a defeat message and optional introduction.");
    }

    private static IReadOnlyDictionary<string, NativeTrainerDefinition> ValidateTrainers(NativeTrainerDefinition[]? trainers,
        Action<string, string, string> error)
    {
        if (trainers is { Length: > 256 })
        {
            error("trainer-count", "trainers", "Use at most 256 trainers in one package.");
            return new Dictionary<string, NativeTrainerDefinition>();
        }
        var definitions = Index(trainers ?? [], trainer => trainer.Id, "trainers", error);
        foreach (var trainer in definitions.Values)
        {
            string at = $"trainers/{trainer.Id}";
            if (!IsText(trainer.Name, 24) || !IsText(trainer.ClassName, 24))
                error("trainer-name", at, "Provide a trainer name and class of up to 24 characters each.");
            if (trainer.BattleType != NativeTrainerBattleType.Single)
                error("trainer-battle-type", at, "Only ordinary singles are supported.");
            if (trainer.RewardMoney > 999_999)
                error("trainer-reward", at, "Use a reward from 0 to 999999.");
            if (trainer.MatchCall is { } contact)
            {
                if (!IsText(contact.Location, 48))
                    error("trainer-contact-location", $"{at}/matchCall/location", "Enter a location of up to 48 characters.");
                if (contact.Pages is not { Length: >= 1 and <= 16 } || contact.Pages.Any(page => !IsText(page, 84)))
                    error("trainer-contact-pages", $"{at}/matchCall/pages", "Enter 1 to 16 pages of up to 84 characters each.");
                if (contact.RegistrationFlag is { } flag && !IsCatalogId(flag, "FLAG_"))
                    error("trainer-contact-flag", $"{at}/matchCall/registrationFlag", "Use a FLAG_ story flag or omit it to register on victory.");
            }
            if (trainer.Party is not { Length: >= 1 and <= 6 })
            {
                error("trainer-party", at, "Provide 1 to 6 party members.");
                continue;
            }
            for (int i = 0; i < trainer.Party.Length; i++)
                ValidateMember(trainer.Party[i], $"{at}/party/{i}", error);
        }
        return definitions;
    }

    private static bool IsHealingBerry(ItemId item) =>
        item is ItemId.OranBerry or ItemId.SitrusBerry && BerryItemCatalog.TryGet(item, out _);

    public static bool SupportsHeldItem(ItemId item) =>
        IsHealingBerry(item) || Enum.IsDefined(item) && ItemCatalog.TryGet((ushort)item, out var held) &&
        held.OrdinaryTransferReviewed && held.Pocket is "POCKET_ITEMS" or "POCKET_BERRIES" &&
        item != ItemId.OrangeMail && !SourceEntryRules.HasUnsupportedReactionItem(item);

    private static void ValidateMember(NativeTrainerMember? member, string at, Action<string, string, string> error)
    {
        if (member is null || member.Level is < 1 or > 100)
        {
            error("trainer-member", at, "Provide a supported species at level 1 to 100.");
            return;
        }
        var species = (SpeciesId)member.Species;
        SpeciesData data;
        try
        {
            data = SpeciesCatalog.Get(species);
        }
        catch (KeyNotFoundException)
        {
            error("trainer-member", at, "Provide a supported species at level 1 to 100.");
            return;
        }
        if (member.Ability is { } ability && (ability == 0 || !data.Abilities.Contains((int)ability)))
            error("trainer-ability", at, "Choose one of this species' abilities.");
        if (member.HeldItem is { } item && !SupportsHeldItem((ItemId)item))
            error("trainer-held-item", at, "Choose a supported holdable item.");
        if (member.Moves is { } moves && (moves.Length is < 1 or > 4 || moves.Distinct().Count() != moves.Length))
        {
            error("trainer-moves", at, "Choose 1 to 4 distinct executable moves or omit moves to use the level-up set.");
            return;
        }

        try
        {
            _ = SourceProgressionRules.Yield(species);
            var selected = member.Moves is { } specified ? specified.Select(move => (MoveId)move) :
                SourceProgressionRules.InitialMoves(species, member.Level);
            foreach (var move in selected)
            {
                if (!BattleState.HasPrimaryHandler(move))
                    throw new NotSupportedException($"Move {(ushort)move} has no battle handler.");
                _ = BattleSourceRules.Priority(move);
                _ = SourceCriticalRules.Move(move);
            }
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or NotSupportedException)
        {
            error("trainer-runtime-data", at, $"This party member requires executable moves and experience data. {ex.Message}");
        }
    }
}
