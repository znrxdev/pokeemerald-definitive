using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

/// <summary>Verified ordinary entry boundary; unsupported reactions are preflighted
/// rather than silently approximated. Uses the existing shared stat rule engine.</summary>
public static class SourceEntryRules067
{
    private sealed record Profile(int Schema,int Generation,int UpdatedIntimidateGeneration,Dictionary<string,ushort> Abilities,Dictionary<string,ushort> ReactionItems);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceEntryRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.entry-rules-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.UpdatedIntimidateGeneration<8)throw new InvalidDataException("Unreviewed source entry profile.");return data;
    }
    public static ushort IntimidateAbility=>Data.Abilities["ABILITY_INTIMIDATE"];
    public static ushort GuardDogAbility=>Data.Abilities["ABILITY_GUARD_DOG"];
    public const ushort TraceAbility = 36;
    // Early Hoenn singles with no field effects. These copied abilities do
    // not require a second switch-in callback in the reviewed context.
    internal static bool SupportsTraceTarget(ushort ability)
        => ability is 0 or 10 or 11 or 19 or 26 or 27 or 28 or 33 or 34 or TraceAbility or 43
            or 44 or 48 or 50 or 51 or 53 or 61 or 62 or 65 or 66 or 67 or 82 or 90 or 93 or 95 or 155
            or SourceSpeciesAbilityRules110.CompoundEyes or SourceSpeciesAbilityRules110.Swarm
            or SourceSpeciesAbilityRules110.Rivalry or SourceSpeciesAbilityRules110.Moxie;
    // Reviewed ordinary switch/entry profile shared by suspended replacements.
    // No trapping, suppression, switch-out callbacks or unreviewed entry abilities.
    public static bool SupportsOrdinarySwitchAbility067(ushort ability)
        =>ability is 0 or 10 or 11 or 22 or 5 or 9 or 12 or 20 or 24 or 26 or 28 or 38 or 39 or 46 or 49 or 52 or 61 or 73 or 86 or 98 or 99 or 101 or 113 or 126 or 128 or 155 or 160 or 172 or 203 or 212 or 230 or 259 or 275 or 313
            or SourceSpeciesAbilityRules110.CompoundEyes or SourceSpeciesAbilityRules110.QuickFeet or SourceSpeciesAbilityRules110.Moxie
            or SourceTruantRules.Truant or SourceTruantRules.VitalSpirit;
    public static bool BlocksIntimidate(ushort ability)=>new[]{"ABILITY_INNER_FOCUS","ABILITY_SCRAPPY","ABILITY_OWN_TEMPO","ABILITY_OBLIVIOUS"}.Any(n=>Data.Abilities[n]==ability);
    public static bool HasUnsupportedReaction(ushort ability,ItemId? item)
        =>new[]{"ABILITY_MIRROR_ARMOR","ABILITY_FLOWER_VEIL","ABILITY_NEUTRALIZING_GAS","ABILITY_OPPORTUNIST"}.Any(n=>Data.Abilities[n]==ability)
          ||HasUnsupportedReactionItem067(item);
    internal static bool CopiesPositiveStages(ushort ability, ItemId? item)
        => ability == Data.Abilities["ABILITY_OPPORTUNIST"]
            || (ushort?)item == Data.ReactionItems["ITEM_MIRROR_HERB"];
    public static bool HasUnsupportedReactionItem067(ItemId? item)
        =>item is{} held&&new[]{Data.ReactionItems["ITEM_MIRROR_HERB"],Data.ReactionItems["ITEM_EJECT_PACK"]}.Contains((ushort)held);
}
