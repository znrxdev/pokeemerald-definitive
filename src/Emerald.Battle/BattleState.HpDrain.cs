using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public static class HpDrainRules
{
    private sealed record Row(ushort Id, byte Percent);
    private sealed record Profile(int Schema, int Generation, Row[] Moves,
        Dictionary<string, ushort> UserAbilities, Dictionary<string, ushort> TargetAbilities, ushort Gas);

    private const ushort Illuminate = 35;
    private static readonly Profile Data = Load();
    private static readonly ushort RunAway = BattleConfiguration067.Ability("ABILITY_RUN_AWAY");

    private static Profile Load()
    {
        using var stream = typeof(HpDrainRules).Assembly.GetManifestResourceStream("Emerald.Battle.Data.drain-067.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1 || data.Generation != 9 || data.Moves.Length != 10 || data.Moves.Any(r => r.Percent is not (50 or 75 or 100)) || data.Gas != 256)
            throw new InvalidDataException("Unreviewed HP-drain profile.");
        foreach (var row in data.Moves)
        {
            if (MoveCatalog.Get((MoveId)row.Id).DrainPercent != row.Percent)
                throw new InvalidDataException("HP-drain catalog/profile mismatch.");
        }
        return data;
    }

    public static bool Contains(MoveId move) => Data.Moves.Any(r => r.Id == (ushort)move);
    internal static ushort NeutralizingGas => Data.Gas;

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
        ability == RunAway || ability == Illuminate || ability == SourceAttackModifiers067.ThickFat || Data.TargetAbilities.Values.Contains(ability);
}

public sealed partial class BattleState
{
    private const ushort PickupAbility = 53;
    private const ushort GluttonyAbility = 82;
    private const ushort EarlyBirdAbility = 48;
    private const ushort ScrappyAbility = 113;
    // IDs from the Expansion ability table used by the campaign catalog.
    private const ushort OwnTempoAbility = 20;
    private const ushort SwiftSwimAbility = 33;
    private const ushort ChlorophyllAbility = 34;
    private const ushort HugePowerAbility = 37;
    private const ushort RainDishAbility = 44;
    private const ushort KeenEyeAbility = 51;
    private const ushort GutsAbility = 62;
    private const ushort PoisonHealAbility = 90;
    private const ushort HydrationAbility = 93;
    private const ushort QuickFeetAbility = 95;
    private const ushort PickpocketAbility = 124;
    private const ushort RattledAbility = 155;

    private const int BigRootMultiplier = 1300;
    private const int MultiplierScale = 1000;

    private bool _singlesHeldItemSeen;

    private bool SupportsHpDrainTargetAbility(int actor, MoveId move, BattleParticipant067 target)
    {
        ushort ability = target.Pokemon.AbilityId;
        if (HpDrainRules.TargetSupported(ability))
            return true;
        if (IsDoubleBattle || move is not (MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain))
            return false;
        // These moves are special, non-contact Grass hits. The ordinary speed,
        // rain, stats and residual phases still run for the defending Pokémon.
        if (ability is OwnTempoAbility or SwiftSwimAbility or ChlorophyllAbility or HugePowerAbility or
            RainDishAbility or KeenEyeAbility or GutsAbility or PoisonHealAbility or HydrationAbility or
            QuickFeetAbility or PickpocketAbility or RattledAbility ||
            ability == SourceContactRules067.EffectSpore || ability == SourceShedSkinRules106.Ability)
            return true;
        if (ability == PickupAbility)
        {
            // Pickup can recover an item consumed earlier in the battle.
            return !_singlesHeldItemSeen && _participants.All(member => member.HeldItem is null);
        }
        if (ability == GluttonyAbility)
            return target.HeldItem is null;
        if (ability == EarlyBirdAbility)
            return target.Status.Persistent.Condition != PrimaryStatusCondition.Sleep;
        return ability == ScrappyAbility && !_participants[actor].Types.Contains(PokemonType.Ghost);
    }

    private void ValidateHpDrainTurn(int actor, MoveId move)
    {
        if (!HpDrainRules.Contains(move))
            return;
        if (!SupportsHpDrainUser(_participants[actor]) ||
            _participants.Where((participant, slot) => slot != actor && participant.Hp > 0)
                .Any(target => !SupportsHpDrainTarget(actor, move, target)) ||
            _participants.Any(participant => participant.Hp > 0 && participant.Pokemon.AbilityId == HpDrainRules.NeutralizingGas) ||
            _doublesReserves.SelectMany(side => side)
                .Any(member => !member.IsFainted && member.Pokemon.AbilityId == HpDrainRules.NeutralizingGas))
            throw new NotSupportedException("HP-drain power/type/item/suppression combination requires review; no command committed.");
    }

    private static bool SupportsHpDrainUser(BattleParticipant067 user) =>
        HpDrainRules.UserSupported(user.Pokemon.AbilityId) &&
        (user.HeldItem is not { } item || item is ItemId.BigRoot or ItemId.ProtectivePads ||
            SourcePowerRules067.IsTypePowerItem(item));

    private bool SupportsHpDrainTarget(int actor, MoveId move, BattleParticipant067 target) =>
        SupportsHpDrainTargetAbility(actor, move, target) &&
        (target.HeldItem is not { } item || item is ItemId.WhiteHerb or ItemId.CovertCloak or ItemId.ProtectivePads ||
            SourcePowerRules067.IsTypePowerItem(item));

    private (ushort Heal, ushort Damage) ApplyHpDrain(MoveData data, int actor, int target, int hpLost)
    {
        var user = _participants[actor];
        var defender = _participants[target];
        if (data.DrainPercent == 0 || hpLost == 0 || user.Hp == 0)
            return default;
        int amount = hpLost * data.DrainPercent / 100;
        if (user.HeldItem == ItemId.BigRoot && SourceEntryItemRules067.Active(user.Pokemon.AbilityId))
            amount = amount * BigRootMultiplier / MultiplierScale;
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
