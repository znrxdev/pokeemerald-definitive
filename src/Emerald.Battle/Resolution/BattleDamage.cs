using Emerald.Core;

namespace Emerald.Battle;

public sealed record DamageInput(PersistentPokemon Attacker, PersistentPokemon Defender, MoveId Move, bool Critical = false, bool Randomize = true,ushort? CurrentHp=null,bool Burned=false,int PresentTargets=1,ushort? PowerOverride=null,ItemId? HeldItem=null,PrimaryStatusCondition AttackerStatus=PrimaryStatusCondition.None,PrimaryStatusCondition DefenderStatus=PrimaryStatusCondition.None,ushort? DefenderHp=null,byte AttackerPositiveStages=0,byte DefenderPositiveCombatStages=0,ushort? AttackerSpeed=null,ushort? DefenderSpeed=null,bool Rain=false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PokemonType>? AttackerTypes=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PokemonType>? DefenderTypes=null,
    [property: System.Text.Json.Serialization.JsonPropertyName("DefenderAirborne107")]
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool DefenderAirborne=false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] uint? AttackerPersonality=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] uint? DefenderPersonality=null);
public readonly record struct DamageResult(uint Damage, byte RollPercent, bool IsCritical, double TypeMultiplier, (uint A, uint B, uint C, uint Counter) RandomState);

public static class DamageCalculator
{
    private static ushort AttackValue(DamageInput input,MoveData move)
    {
        var stats=(SourceDirectMoveCatalog.UsesTargetAttack(move.Id)?input.Defender:input.Attacker).CalculateStats();
        return SourceDirectMoveCatalog.AttackingStat(move) switch{Stat.Defense=>stats.Defense,Stat.SpecialAttack=>stats.SpecialAttack,_=>stats.Attack};
    }
    private static MoveData ResolveMove(DamageInput input)
    {
        var move=MoveCatalog.Get(input.Move);
        if (FixedDamageRules.Applies(move)) return move;
        if(input.PowerOverride is{} power)move=move with{Power=power};
        move=SourceWeightPower.Intrinsic(move,input);
        move=SourceConditionalPower.Intrinsic(move,input);
        uint modifier = SourceConditionalPower.Modifier(move.Id, input);
        modifier = (modifier * SourceSpeciesAbilityRules.RivalryPower(input) + 2048) / 4096;
        return SourcePowerRules.Apply(move,input.Attacker.AbilityId,modifier,input.HeldItem);
    }
    public static DamageResult CalculateRaw(ushort level, ushort attack, ushort defense, MoveData move, bool critical, bool stab, double typeMultiplier, Sfc32Random? random = null, bool randomize = true,bool burned=false,int presentTargets=1,bool rain=false,bool defenderAirborne=false,
        ushort? currentHp = null, ushort? defenderHp = null)
    {
        if (move.Category == MoveCategory.Status || defense == 0) throw new ArgumentOutOfRangeException(nameof(move));
        var rng = random ?? new Sfc32Random(0);
        if(typeMultiplier==0.0)return new(0,100,false,0,rng.State);
        // Source DoMoveDamageCalc: immunity precedes fixed damage; fixed
        // damage then bypasses stats, STAB, resistances, criticals and RNG.
        if (FixedDamageRules.Damage(move, level, currentHp, defenderHp, randomize, ref rng) is uint fixedHp)
            return new(fixedHp, 100, false, 1, rng.State);
        uint damage = checked((uint)((ulong)move.Power * attack * (uint)(2 * level / 5 + 2) / defense / 50 + 2));
        damage=SourceDamagePhaseRules.ApplyTargetModifier(damage,presentTargets);
        if (rain)
            damage = move.Type switch
            {
                PokemonType.Water => damage * 3 / 2,
                PokemonType.Fire => damage / 2,
                _ => damage
            };
        damage=BattleSourceRules.ApplyConfiguredCritical(damage,critical);
        // Expansion's RandomUniform(0, 15) is ((16 * Random16) >> 16),
        // where Random16 is the high half of the SFC32 output.
        byte roll = randomize ? (byte)(100 - ((16u * rng.Next16()) >> 16)) : (byte)100;
        damage = damage * roll / 100;
        if (stab) damage = damage * 3 / 2;
        damage = typeMultiplier switch { 0.0 => 0,0.25=>damage/4,0.5=>damage/2,1.0=>damage,2.0=>checked(damage*2),4.0=>checked(damage*4),_=>throw new NotSupportedException("Unreviewed type multiplier: "+typeMultiplier) };
        if(burned&&move.Category==MoveCategory.Physical&&!SourceConditionalPower.IgnoresBurn(move.Id))damage/=2;
        if (defenderAirborne && SourceMoveSupplement.Flag(move.Id,"damagesAirborneDoubleDamage")) damage=checked(damage*2);
        if (damage == 0 && typeMultiplier != 0.0) damage = 1;
        return new(damage, roll, critical, typeMultiplier, rng.State);
    }

    public static DamageResult Calculate(DamageInput input, Sfc32Random? random = null)
    {
        SourceMoveSupplement.RequireWindTarget(input.Move,input.Defender.AbilityId);
        var move = ResolveMove(input);
        if (move.Category == MoveCategory.Status) throw new NotSupportedException("Status moves are not damage-calculable yet.");
        if(SourceTargetAbilityRules.Blocks(move,input.Defender.AbilityId))
        {
            if(input.Attacker.AbilityId is 104 or 163 or 164||(ushort)move.Id==614)throw new NotSupportedException("Unreviewed target ability bypass in damage estimate.");
            return new(0,100,false,0,(random??new Sfc32Random(0)).State);
        }
        var def = input.Defender.CalculateStats();
        var attack = AttackValue(input,move);
        attack=SourceAttackModifiers.Apply(attack,move,input);
        var defense = SourceDirectMoveCatalog.DefendingStat(move)==Stat.Defense ? def.Defense : def.SpecialDefense;
        if (defense == 0) throw new ArgumentOutOfRangeException(nameof(input), "Defense must be non-zero.");
        var type = TypeEffectiveness.Multiplier(move.Type, input.DefenderTypes??input.Defender.GetSpeciesFacts().Types);
        return CalculateRaw(input.Attacker.Level, attack, defense, move, input.Critical,
            (input.AttackerTypes??input.Attacker.GetSpeciesFacts().Types).Contains(move.Type), type, random, input.Randomize,input.Burned&&!CampaignBattleRules.IgnoresBurn(input.Attacker.AbilityId),input.PresentTargets,input.Rain,input.DefenderAirborne,
            input.CurrentHp ?? input.Attacker.CalculateStats().Hp, input.DefenderHp ?? def.Hp);
    }

    public static DamageResult Calculate(DamageInput input, byte attackStage, byte defenseStage, Sfc32Random? random = null)
    {
        SourceMoveSupplement.RequireWindTarget(input.Move,input.Defender.AbilityId);
        var move = ResolveMove(input);
        if (move.Category == MoveCategory.Status) throw new NotSupportedException("Status moves are not damage-calculable.");
        if(SourceTargetAbilityRules.Blocks(move,input.Defender.AbilityId))
        {
            if(input.Attacker.AbilityId is 104 or 163 or 164||(ushort)move.Id==614)throw new NotSupportedException("Unreviewed target ability bypass in damage estimate.");
            return new(0,100,false,0,(random??new Sfc32Random(0)).State);
        }
        var def = input.Defender.CalculateStats();
        if(input.Critical){attackStage=Math.Max(attackStage,BattleStages.Default);defenseStage=Math.Min(defenseStage,BattleStages.Default);}
        var attack = BattleStages.Apply(AttackValue(input,move),attackStage);
        attack=SourceAttackModifiers.Apply(attack,move,input);
        var defense = SourceDirectMoveCatalog.DefendingStat(move)==Stat.Defense ? BattleStages.Apply(def.Defense, defenseStage) : BattleStages.Apply(def.SpecialDefense, defenseStage);
        var type = TypeEffectiveness.Multiplier(move.Type, input.DefenderTypes??input.Defender.GetSpeciesFacts().Types);
        return CalculateRaw(input.Attacker.Level, attack, defense, move, input.Critical,
            (input.AttackerTypes??input.Attacker.GetSpeciesFacts().Types).Contains(move.Type), type, random, input.Randomize,input.Burned&&!CampaignBattleRules.IgnoresBurn(input.Attacker.AbilityId),input.PresentTargets,input.Rain,input.DefenderAirborne,
            input.CurrentHp ?? input.Attacker.CalculateStats().Hp, input.DefenderHp ?? def.Hp);
    }
}
