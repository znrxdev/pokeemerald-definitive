using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public static class SourceDrainRules067
{
    private sealed record Row(ushort Id, byte Percent);
    private sealed record Profile(int Schema, int Generation, Row[] Moves, Dictionary<string, ushort> UserAbilities, Dictionary<string, ushort> TargetAbilities, ushort Gas);
    private static readonly Profile Data = Load();
    private static readonly ushort RunAway = BattleConfiguration067.Ability("ABILITY_RUN_AWAY");
    private static Profile Load()
    {
        using var stream = typeof(SourceDrainRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.drain-067.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1 || data.Generation != 9 || data.Moves.Length != 10 || data.Moves.Any(r => r.Percent is not (50 or 75 or 100)) || data.Gas != 256)
            throw new InvalidDataException("Unreviewed HP-drain profile.");
        foreach (var row in data.Moves)
        if (MoveCatalog.Get((MoveId)row.Id).DrainPercent != row.Percent)
            throw new InvalidDataException("HP-drain catalog/profile mismatch.");
        return data;
    }
    public static bool Contains(MoveId move) => Data.Moves.Any(r => r.Id == (ushort)move);
    // EffectSpore is a defender contact reaction; it does not modify its owner's
    // outgoing HP-drain action. Keep target-side composition separately bounded.
    // Run Away changes escape, so the ordinary drain resolution is unchanged on either side.
    // Compound Eyes is applied by the shared accuracy roll before damage and drain.
    internal static bool UserSupported(ushort ability) => ability is SourceTruantRules.Truant or SourceTruantRules.VitalSpirit
        or SourceSpeciesAbilityRules110.CompoundEyes ||
        ability == RunAway || ability == SourceContactRules067.EffectSpore || Data.UserAbilities.Values.Contains(ability);
    // Illuminate's modern accuracy/evasion effects do not modify damage taken
    // or the drain callback. Its stat-loss protection is resolved separately.
    internal static bool TargetSupported(ushort ability) => ability is SourceTruantRules.Truant or SourceTruantRules.VitalSpirit
        or SourceSpeciesAbilityRules110.CompoundEyes ||
        ability == RunAway || ability == 35 || ability == SourceAttackModifiers067.ThickFat || Data.TargetAbilities.Values.Contains(ability);
    internal static ushort Gas => Data.Gas;
}

public sealed partial class BattleState
{
    private const ushort PickupAbility = 53;
    private const ushort GluttonyAbility = 82;
    private const ushort EarlyBirdAbility = 48;
    private const ushort ScrappyAbility = 113;
    private bool _singlesHeldItemSeen;

    private bool SupportsDrainTarget067(int actor, MoveId move, BattleParticipant067 target)
    {
        ushort ability = target.Pokemon.AbilityId;
        if (SourceDrainRules067.TargetSupported(ability))
            return true;
        if (IsDoubleBattle || move is not (MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain))
            return false;
        // These moves are special, non-contact Grass hits. The ordinary speed,
        // rain, stats and residual phases still run for the defending Pokémon.
        if (ability is 20 or 33 or 34 or 37 or 44 or 51 or 62 or 90 or 93 or 95 or 124 or 155 ||
            ability == SourceContactRules067.EffectSpore || ability == SourceShedSkinRules106.Ability)
            return true;
        if (ability == PickupAbility)
            // Pickup can recover an item consumed earlier in the battle.
            return !_singlesHeldItemSeen && _participants.All(member => member.HeldItem is null);
        if (ability == GluttonyAbility)
            return target.HeldItem is null;
        if (ability == EarlyBirdAbility)
            return target.Status.Persistent.Condition != PrimaryStatusCondition.Sleep;
        return ability == ScrappyAbility && !_participants[actor].Types.Contains(PokemonType.Ghost);
    }

    private void PreflightDrain067(int actor, MoveId move)
    {
        if (!SourceDrainRules067.Contains(move))
            return;
        var user = _participants[actor];
        if (!SourceDrainRules067.UserSupported(user.Pokemon.AbilityId)
            || user.HeldItem is { } item && item is not (ItemId.BigRoot or ItemId.ProtectivePads) && !SourcePowerRules067.IsTypePowerItem(item)
            || _participants.Where((p, id) => id != actor && p.Hp > 0).Any(p => !SupportsDrainTarget067(actor, move, p)
                || p.HeldItem is { } held && held is not (ItemId.WhiteHerb or ItemId.CovertCloak or ItemId.ProtectivePads) && !SourcePowerRules067.IsTypePowerItem(held))
            || _participants.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceDrainRules067.Gas)
            || _doublesReserves.SelectMany(side => side).Any(p => !p.IsFainted && p.Pokemon.AbilityId == SourceDrainRules067.Gas))
            throw new NotSupportedException("HP-drain power/type/item/suppression combination requires review; no command committed.");
    }

    private (ushort Heal, ushort Damage) ApplyDrain067(MoveData data, int actor, int target, int hpLost)
    {
        var user = _participants[actor];
        var defender = _participants[target];
        if (data.DrainPercent == 0 || hpLost == 0 || user.Hp == 0)
            return default;
        int amount = hpLost * data.DrainPercent / 100;
        if (user.HeldItem == ItemId.BigRoot && SourceEntryItemRules067.Active(user.Pokemon.AbilityId))
            amount = amount * 1300 / 1000;
        amount = Math.Max(1, amount);
        if (defender.Pokemon.AbilityId == BattleConfiguration067.Ability("ABILITY_LIQUID_OOZE"))
        {
            if (user.Pokemon.AbilityId == SourceContactRules067.Ability("ABILITY_MAGIC_GUARD"))
                return default;
            ushort loss = (ushort)Math.Min(user.Hp, amount);
            user.Hp -= loss;
            return (0, loss);
        }
        ushort heal = (ushort)Math.Min(user.Pokemon.CalculateStats().Hp - user.Hp, amount);
        user.Hp += heal;
        return (heal, 0);
    }
}
