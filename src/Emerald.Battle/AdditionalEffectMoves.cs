using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Reviewed effects and targeting for entries already in the move metadata.
/// Base values remain owned by the existing catalog.</summary>
internal static class AdditionalEffectMoves
{
    internal static IReadOnlyList<SourceDirectMoveCatalog067.Row> Rows { get; } = Array.AsReadOnly(new[]
    {
        Damage(MoveId.FlameWheel, [new(SecondaryEffectKind.Burn, 10)], ["makesContact", "thawsUser"]),
        Damage(MoveId.SacredFire, [new(SecondaryEffectKind.Burn, 50)], ["thawsUser"]),
        Damage(MoveId.Scald, [new(SecondaryEffectKind.Burn, 30)], ["thawsUser"]),
        Damage(MoveId.SteamEruption, [new(SecondaryEffectKind.Burn, 30)], ["thawsUser"]),
        Damage(MoveId.SizzlySlide, [new(SecondaryEffectKind.Burn, 100)], ["makesContact", "thawsUser"]),
        Damage(MoveId.PyroBall, [new(SecondaryEffectKind.Burn, 10)], ["ballisticMove", "thawsUser"]),
        Damage(MoveId.ScorchingSands, [new(SecondaryEffectKind.Burn, 30)], ["thawsUser"]),
        Damage(MoveId.BodySlam, [new(SecondaryEffectKind.Paralysis, 30)], ["makesContact", "minimizeDoubleDamage"]),
        Damage(MoveId.BuzzyBuzz, [new(SecondaryEffectKind.Paralysis, 100)]),
        Damage(MoveId.SplishySplash, [new(SecondaryEffectKind.Paralysis, 30)], target: "TARGET_BOTH"),

        Damage(MoveId.HyperFang, [new(SecondaryEffectKind.Flinch, 10)], ["makesContact", "bitingMove"]),
        Damage(MoveId.NeedleArm, [new(SecondaryEffectKind.Flinch, 30)], ["makesContact"]),
        Damage(MoveId.Extrasensory, [new(SecondaryEffectKind.Flinch, 10)]),
        Damage(MoveId.DragonRush, [new(SecondaryEffectKind.Flinch, 20)], ["makesContact", "minimizeDoubleDamage"]),
        Damage(MoveId.FireFang, [new(SecondaryEffectKind.Burn, 10), new(SecondaryEffectKind.Flinch, 10)], ["makesContact", "bitingMove"]),
        Damage(MoveId.IceFang, [new(SecondaryEffectKind.Freeze, 10), new(SecondaryEffectKind.Flinch, 10)], ["makesContact", "bitingMove"]),
        Damage(MoveId.ThunderFang, [new(SecondaryEffectKind.Paralysis, 10), new(SecondaryEffectKind.Flinch, 10)], ["makesContact", "bitingMove"]),

        Damage(MoveId.Psybeam, [new(SecondaryEffectKind.Confusion, 10)]),
        Damage(MoveId.DizzyPunch, [new(SecondaryEffectKind.Confusion, 20)], ["makesContact", "punchingMove"]),
        Damage(MoveId.DynamicPunch, [new(SecondaryEffectKind.Confusion, 100)], ["makesContact", "punchingMove"]),
        Damage(MoveId.SignalBeam, [new(SecondaryEffectKind.Confusion, 10)]),
        Damage(MoveId.RockClimb, [new(SecondaryEffectKind.Confusion, 20)], ["makesContact"]),
        Damage(MoveId.StrangeSteam, [new(SecondaryEffectKind.Confusion, 20)]),
        Register(MoveId.Swagger, "TARGET_SELECTED", ["magicCoatAffected"],
            [new(SecondaryEffectKind.StatStage, 0, Stat.Attack, 2), new(SecondaryEffectKind.Confusion, 0)], "EFFECT_SWAGGER"),
        Register(MoveId.Flatter, "TARGET_SELECTED", ["magicCoatAffected"],
            [new(SecondaryEffectKind.StatStage, 0, Stat.SpecialAttack, 1), new(SecondaryEffectKind.Confusion, 0)], "EFFECT_SWAGGER"),
        Register(MoveId.Splash, "TARGET_USER", ["ignoresProtect", "gravityBanned"], primary: "EFFECT_SPLASH"),

        Damage(MoveId.Crunch, [new(SecondaryEffectKind.StatStage, 20, Stat.Defense, -1)], ["makesContact", "bitingMove"]),
        Damage(MoveId.BugBuzz, [new(SecondaryEffectKind.StatStage, 10, Stat.SpecialDefense, -1)], ["soundMove", "ignoresSubstitute"]),
        Damage(MoveId.ClangingScales, [new(SecondaryEffectKind.StatStage, 0, Stat.Defense, -1, Self: true)], ["soundMove", "ignoresSubstitute"], "TARGET_BOTH"),
        Damage(MoveId.FieryDance, [new(SecondaryEffectKind.StatStage, 50, Stat.SpecialAttack, 1, Self: true)], ["danceMove"]),
        Damage(MoveId.TorchSong, [new(SecondaryEffectKind.StatStage, 100, Stat.SpecialAttack, 1, Self: true)], ["soundMove", "ignoresSubstitute"]),
        Damage(MoveId.AquaStep, [new(SecondaryEffectKind.StatStage, 100, Stat.Speed, 1, Self: true)], ["makesContact", "danceMove"]),

        Bind(MoveId.FireSpin),
        Bind(MoveId.Clamp, "makesContact"),
        Bind(MoveId.Whirlpool, "damagesUnderwater"),
        Bind(MoveId.SandTomb),
        Bind(MoveId.MagmaStorm),
        Bind(MoveId.Infestation, "makesContact"),
        // The metadata preserves the upstream generation expression. Gen 9 uses Grass.
        Bind(MoveId.SnapTrap, "makesContact") with { Type = "TYPE_GRASS" },
        Bind(MoveId.ThunderCage),

        PartnerStats(MoveId.AromaticMist, new SecondaryStatModifier(Stat.SpecialDefense, 1)),
        PartnerStats(MoveId.Coaching, new SecondaryStatModifier(Stat.Attack, 1), new SecondaryStatModifier(Stat.Defense, 1)),

        Recharge(MoveId.HyperBeam),
        Recharge(MoveId.BlastBurn),
        Recharge(MoveId.HydroCannon),
        Recharge(MoveId.FrenzyPlant),
        Recharge(MoveId.GigaImpact, "makesContact"),
        Recharge(MoveId.RockWrecker, "ballisticMove"),
        Recharge(MoveId.RoarOfTime),
        Recharge(MoveId.PrismaticLaser),
        Recharge(MoveId.MeteorAssault),
        Recharge(MoveId.Eternabeam),

        Status(MoveId.Hypnosis, PrimaryStatusCondition.Sleep),
        Status(MoveId.LovelyKiss, PrimaryStatusCondition.Sleep),
        Status(MoveId.Sing, PrimaryStatusCondition.Sleep, ["soundMove", "ignoresSubstitute"]),
        Status(MoveId.GrassWhistle, PrimaryStatusCondition.Sleep, ["soundMove", "ignoresSubstitute"]),
        Status(MoveId.Spore, PrimaryStatusCondition.Sleep, ["powderMove"]),
        Status(MoveId.StunSpore, PrimaryStatusCondition.Paralysis, ["powderMove"]),
        Status(MoveId.Glare, PrimaryStatusCondition.Paralysis),
        Status(MoveId.WillOWisp, PrimaryStatusCondition.Burn),
        Status(MoveId.PoisonGas, PrimaryStatusCondition.Poison, target: "TARGET_BOTH"),

        Register(MoveId.CottonSpore, "TARGET_BOTH", ["powderMove", "magicCoatAffected"],
            [new(SecondaryEffectKind.StatStage, 0, Stat.Speed, -2)], "EFFECT_STAT_CHANGE"),
        Damage(MoveId.Bulldoze, [new(SecondaryEffectKind.StatStage, 100, Stat.Speed, -1)], target: "TARGET_FOES_AND_ALLY"),
        Damage(MoveId.VCreate, [new(SecondaryEffectKind.StatGroup, 0, Self: true, Changes:
            [new(Stat.Defense, -1), new(Stat.SpecialDefense, -1), new(Stat.Speed, -1)])], ["makesContact"]),
        Damage(MoveId.PoisonFang, [new(SecondaryEffectKind.Toxic, 50)], ["makesContact", "bitingMove"]),
        Damage(MoveId.FloatyFall, [new(SecondaryEffectKind.Flinch, 30)], ["makesContact"]),
        Damage(MoveId.BarbBarrage, [new(SecondaryEffectKind.Poison, 50)]),
        Damage(MoveId.InfernalParade, [new(SecondaryEffectKind.Burn, 30)]),

        Damage(MoveId.Thunder, [new(SecondaryEffectKind.Paralysis, 30)], ["alwaysHitsInRain", "damagesAirborne"]),
        Damage(MoveId.Hurricane, [new(SecondaryEffectKind.Confusion, 30)], ["alwaysHitsInRain", "damagesAirborne", "windMove"]),
        Damage(MoveId.BleakwindStorm, [new(SecondaryEffectKind.StatStage, 30, Stat.Speed, -1)], ["alwaysHitsInRain", "windMove"], "TARGET_BOTH"),
        Damage(MoveId.WildboltStorm, [new(SecondaryEffectKind.Paralysis, 20)], ["alwaysHitsInRain", "windMove"], "TARGET_BOTH"),
        Damage(MoveId.SandsearStorm, [new(SecondaryEffectKind.Burn, 20)], ["alwaysHitsInRain", "windMove"], "TARGET_BOTH"),

        Register(MoveId.Haze, "TARGET_FIELD", ["ignoresProtect", "ignoresSubstitute"], primary: "EFFECT_HAZE"),
        Register(MoveId.ClearSmog, "TARGET_SELECTED", []),

        Register(MoveId.DragonRage, "TARGET_SELECTED", [], primary: "EFFECT_FIXED_HP_DAMAGE") with { FixedHpDamage = 40 },
        Register(MoveId.SeismicToss, "TARGET_SELECTED", ["makesContact"], primary: "EFFECT_LEVEL_DAMAGE"),
        Register(MoveId.NightShade, "TARGET_SELECTED", [], primary: "EFFECT_LEVEL_DAMAGE"),
        Register(MoveId.Psywave, "TARGET_SELECTED", [], primary: "EFFECT_PSYWAVE"),
        Register(MoveId.SuperFang, "TARGET_SELECTED", ["makesContact"], primary: "EFFECT_FIXED_PERCENT_DAMAGE"),
        Register(MoveId.NaturesMadness, "TARGET_SELECTED", [], primary: "EFFECT_FIXED_PERCENT_DAMAGE"),
        Register(MoveId.Ruination, "TARGET_SELECTED", [], primary: "EFFECT_FIXED_PERCENT_DAMAGE"),
        Register(MoveId.Endeavor, "TARGET_SELECTED", ["makesContact"], primary: "EFFECT_ENDEAVOR"),
        WeatherRecovery(MoveId.MorningSun, "EFFECT_MORNING_SUN"),
        WeatherRecovery(MoveId.Synthesis, "EFFECT_SYNTHESIS"),
        WeatherRecovery(MoveId.Moonlight, "EFFECT_MOONLIGHT") with { Type = "TYPE_FAIRY" },
        Register(MoveId.HealPulse, "TARGET_SELECTED", ["healingMove", "pulseMove", "magicCoatAffected", "mirrorMoveBanned"], primary: "EFFECT_HEAL_PULSE")
    });

    private static readonly HashSet<MoveId> SheerForceMoves = Rows
        .Where(row => row.PrimaryEffect == "EFFECT_HIT" && row.SecondaryEffects?.Any(effect =>
            effect.Kind is not SecondaryEffectKind.Binding && (!effect.Self || effect.Delta > 0)) == true)
        .Select(row => (MoveId)row.Id).ToHashSet();

    internal static bool SheerForceApplies(MoveId move, ushort ability) => ability == 125 && SheerForceMoves.Contains(move);

    private static SourceDirectMoveCatalog067.Row Damage(MoveId move, SecondaryEffectData[] effects,
        string[]? flags = null, string target = "TARGET_SELECTED") => Register(move, target, flags ?? [], effects);

    private static SourceDirectMoveCatalog067.Row Bind(MoveId move, params string[] flags) =>
        Damage(move, [new(SecondaryEffectKind.Binding, 0)], flags);

    private static SourceDirectMoveCatalog067.Row PartnerStats(MoveId move, params SecondaryStatModifier[] changes) =>
        Register(move, "TARGET_ALLY", ["ignoresProtect", "ignoresSubstitute"],
            [new(SecondaryEffectKind.StatGroup, 0, Changes: changes)], "EFFECT_STAT_CHANGE");

    private static SourceDirectMoveCatalog067.Row Recharge(MoveId move, params string[] flags) =>
        Register(move, "TARGET_SELECTED", flags) with { RequiresRecharge = true };

    private static SourceDirectMoveCatalog067.Row WeatherRecovery(MoveId move, string effect) =>
        Register(move, "TARGET_USER", ["healingMove", "ignoresProtect", "snatchAffected", "mirrorMoveBanned"], primary: effect);

    private static SourceDirectMoveCatalog067.Row Status(MoveId move, PrimaryStatusCondition condition,
        string[]? flags = null, string target = "TARGET_SELECTED") =>
        Register(move, target, [.. flags ?? [], "magicCoatAffected"], primary: "EFFECT_NON_VOLATILE_STATUS") with { Status = condition };

    private static SourceDirectMoveCatalog067.Row Register(MoveId move, string target, string[] flags,
        SecondaryEffectData[]? effects = null, string primary = "EFFECT_HIT")
    {
        var metadata = GeneratedMoveMetadata.Entries[(ushort)move];
        return new(metadata.Id, metadata.Identifier, metadata.Name, metadata.Power, metadata.Accuracy,
            metadata.Pp, metadata.Type, metadata.Category, 0, target, 0, false, flags, effects, primary);
    }
}
