using Emerald.Core;

namespace Emerald.Battle;

public enum MoveId : ushort
{
    Spikes = 191, ToxicSpikes = 390, StealthRock = 446, StickyWeb = 564, RapidSpin = 229,
    Pound = 1, Scratch = 10, Gust = 16, Snarl = 555, SandAttack = 28, Headbutt = 29, Tackle = 33, TailWhip = 39, Growl = 45, Leer = 43,
    IceBeam = 58, PoisonPowder = 77, SleepPowder = 79, ThunderWave = 86, Toxic = 92, Splash = 150,
    Thunderbolt = 85, Meditate = 96, ConfuseRay = 109, Bide = 117, Sludge = 124, Amnesia = 133, Detect = 197, Charm = 204, Swagger = 207, Pursuit = 228, Flatter = 260, Yawn = 281,
    Confusion = 93, Teleport = 100, DoubleTeam = 104, QuickAttack = 98, Screech = 103, DisarmingVoice = 574,
    WaterGun = 55, Surf = 57, Ember = 52, FirePunch = 7, ThunderPunch = 9, Absorb = 71, Peck = 64,
    PoisonSting = 40, StringShot = 81, Howl = 336, WingAttack = 17,
    MudSlap = 189, Waterfall = 127, ShadowBall = 247,
    Bind = 20, Wrap = 35, DefenseCurl = 111, MudSport = 300, RockThrow = 88, Harden = 106, RockTomb = 317, Block = 335,
    Rage = 99, Bite = 44, FocusEnergy = 116, Supersonic = 48, Astonish = 310, LeechLife = 141,
    Rollout = 205, FuryCutter = 210, RainDance = 240, Stockpile = 254, SpitUp = 255, Swallow = 256, Soak = 487, Bounce = 340, SelfDestruct = 120, SonicBoom = 49,
    Spark = 209, Charge = 268, ShockWave = 351, Leafage = 633, Struggle = 165, MegaDrain = 72, Taunt = 269, Disable = 50, Torment = 259, Encore = 227
,
    // Imported fixed direct-damage family M29; interactions remain bounded.
    KarateChop = 2, MegaPunch = 5, ViseGrip = 11, Cut = 15, Slam = 21, VineWhip = 22, MegaKick = 25, HornAttack = 30, HydroPump = 56, DrillPeck = 65, Strength = 70, EggBomb = 121, Crabhammer = 152, Slash = 163, Aeroblast = 177, MachPunch = 183, FeintAttack = 185, Megahorn = 224, VitalThrow = 233, CrossChop = 238, ExtremeSpeed = 245, ShadowPunch = 325, AerialAce = 332, DragonClaw = 337, MagicalLeaf = 345, LeafBlade = 348, AuraSphere = 396, NightSlash = 400, AquaTail = 401, SeedBomb = 402, XScissor = 404, DragonPulse = 406, PowerGem = 408, VacuumWave = 410, BulletPunch = 418, IceShard = 420, ShadowClaw = 421, ShadowSneak = 425, PsychoCut = 427, PowerWhip = 438, MagnetBomb = 443, StoneEdge = 444, AquaJet = 453, AttackOrder = 454, SpacialRend = 460, StormThrow = 480, FrostBreath = 524, DrillRun = 529, FairyWind = 584, HighHorsepower = 630, SmartStrike = 647, DragonHammer = 655, Accelerock = 663, BranchPoke = 713, FalseSurrender = 721, WickedBlow = 745, JetPunch = 785, KowtowCleave = 797, FlowerTrick = 798, AquaCutter = 821
,
    // Source additional-effect families M31 (ordinary singles).
    IcePunch = 8, RollingKick = 27, Acid = 51, Flamethrower = 53, BubbleBeam = 61, AuroraBeam = 62, RazorLeaf = 75, ThunderShock = 84, Psychic = 94, Lick = 122, Smog = 123, BoneClub = 125, FireBlast = 126, Swift = 129, Constrict = 132, Bubble = 145, RockSlide = 157, PowderSnow = 181, SludgeBomb = 188, Octazooka = 190, ZapCannon = 192, IcyWind = 196, SteelWing = 211, DragonBreath = 225, IronTail = 231, MetalClaw = 232, AncientPower = 246, RockSmash = 249, HeatWave = 257, Superpower = 276, LusterPurge = 295, MistBall = 296, BlazeKick = 299, CrushClaw = 306, MeteorMash = 309, AirCutter = 314, Overheat = 315, SilverWind = 318, MuddyWater = 330, MudShot = 341, PoisonTail = 342, WaterPulse = 352, PsychoBoost = 354, HammerArm = 359, CloseCombat = 370, AquaRing = 392, ForcePalm = 395, PoisonJab = 398, DarkPulse = 399, AirSlash = 403, FocusBlast = 411, EnergyBall = 412, EarthPower = 414, MudBomb = 426, ZenHeadbutt = 428, MirrorShot = 429, FlashCannon = 430, DracoMeteor = 434, Discharge = 435, LavaPlume = 436, LeafStorm = 437, CrossPoison = 440, GunkShot = 441, IronHead = 442, ChargeBeam = 451, SeedFlare = 465, OminousWind = 466, SludgeWave = 482, FlameCharge = 488, LowSweep = 490, AcidSpray = 491, Inferno = 517, StruggleBug = 522, Electroweb = 527, HeartStamp = 531, RazorShell = 534, LeafTornado = 536, NightDaze = 539, SearingShot = 545, Glaciate = 549, BoltStrike = 550, BlueFlare = 551, IcicleCrash = 556, PetalBlizzard = 572, PlayRough = 583, Moonblast = 585, DiamondStorm = 591, MysticalFire = 595, DazzlingGleam = 605, Nuzzle = 609, PowerUpPunch = 612, LandsWrath = 616, OriginPulse = 618, PrecipiceBlades = 619, DragonAscent = 620, IceHammer = 628, Lunge = 642, FireLash = 643, TropKick = 651, BrutalSwing = 656, FleurCannon = 659, ShadowBone = 662, Liquidation = 664, ZingZap = 670, DrumBeating = 706, BreakingSwipe = 712, AppleAcid = 715, SpiritBreak = 717, SkitterSmack = 734, FreezingGlare = 749, FieryWrath = 750, ThunderousKick = 751, GlacialLance = 752, AstralBarrage = 753, PsyshieldBash = 756, SpringtideStorm = 759, MysticalPower = 760, MountainGale = 764, HeadlongRush = 766, EsperWing = 768, BitterMalice = 769, TripleArrows = 771, LuminaCrash = 783, SpinOut = 787, Pounce = 810, Trailblaze = 811, ChillingWater = 812, ArmorCannon = 816, MalignantChain = 847
,
    // Shared original stat-change family M33.
    SwordsDance = 14, Agility = 97, Smokescreen = 108, Withdraw = 110, Barrier = 112, Kinesis = 134, Flash = 148, AcidArmor = 151, Sharpen = 159, ScaryFace = 184, SweetScent = 230, TailGlow = 294, FeatherDance = 297, FakeTears = 313, MetalSound = 319, Tickle = 321, CosmicPower = 322, IronDefense = 334, BulkUp = 339, CalmMind = 347, DragonDance = 349, RockPolish = 397, NastyPlot = 417, DefendOrder = 455, QuiverDance = 483, Coil = 489, ShellSmash = 504, ShiftGear = 508, WorkUp = 526, CottonGuard = 538, NobleRoar = 568, PlayNice = 589, Confide = 590, EerieImpulse = 598, BabyDollEyes = 608, TearfulLook = 669, Decorate = 705, VictoryDance = 765, Shelter = 770, SpicyExtract = 786
,
    // Reviewed source family M63.
    Recover = 105, SoftBoiled = 135, MilkDrink = 208, SlackOff = 303, HealOrder = 456, HealPulse = 505,
    MorningSun = 234, Synthesis = 235, Moonlight = 236
,
    // Reviewed source family M64.
    DoubleKick = 24, Bonemerang = 155, DoubleHit = 458, DualChop = 530, GearGrind = 544, DualWingbeat = 742, SurgingStrikes = 746, TripleDive = 793, TwinBeam = 814, TachyonCutter = 839
,
    // Reviewed source family M65.
    DoubleSlap = 3, CometPunch = 4, FuryAttack = 31, PinMissile = 42, SpikeCannon = 131, Barrage = 140, FurySwipes = 154, BoneRush = 198, ArmThrust = 292, BulletSeed = 331, IcicleSpear = 333, RockBlast = 350, TailSlap = 541
,
    // Reviewed source family M66.
    Twineedle = 41, DoubleIronBash = 689
,
    // Reviewed source family M67.
    ScaleShot = 727
,
    // Reviewed source family M70.
    Protect = 182
,
    // Reviewed source family M71.
    WideGuard = 469, QuickGuard = 501
,
    // Reviewed source family M72.
    Endure = 203
,
    // Reviewed source family M73.
    FalseSwipe = 206, HoldBack = 610
,
    // Reviewed source family M74.
    TakeDown = 36, DoubleEdge = 38, Submission = 66, BraveBird = 413, WoodHammer = 452, HeadSmash = 457, WildCharge = 528, HeadCharge = 543
,
    // Reviewed source family M75.
    VoltTackle = 344, FlareBlitz = 394
,
    // Reviewed source family M76.
    JumpKick = 26, HighJumpKick = 136
,
    // Reviewed source family M77.
    TripleKick = 167, TripleAxel = 741
,
    // Reviewed source family M78.
    PopulationBomb = 788
,
    // Reviewed source family M83.
    GigaDrain = 202, DrainPunch = 409, HornLeech = 532, DrainingKiss = 577, OblivionWing = 613, BouncyBubble = 680, BitterBlade = 817
,
    // Reviewed source family M84.
    Facade = 263, Brine = 362, Venoshock = 474, Hex = 506, Acrobatics = 512, BarbBarrage = 767, InfernalParade = 772
,
    // Reviewed source family M85.
    LowKick = 67, GrassKnot = 447, HeavySlam = 484, HeatCrash = 535
,
    // Reviewed source family M86.
    Punishment = 386, StoredPower = 500, PowerTrip = 644
,
    // Reviewed source family M87.
    GyroBall = 360, ElectroBall = 486
,
    // Reviewed source family M88.
    Flail = 175, Reversal = 179, Eruption = 284, WaterSpout = 323, DragonEnergy = 748
,
    // Reviewed source family M89.
    WringOut = 378, CrushGrip = 462, HardPress = 840
,
    // Reviewed source family M90.
    Psyshock = 473, Psystrike = 540, SecretSword = 548
,
    // Reviewed source family M91.
    FoulPlay = 492, BodyPress = 704,
    HelpingHand = 270,

    // Shared additional effects and partner stat changes.
    Psybeam = 60, IceFang = 423, SignalBeam = 324, DizzyPunch = 146,
    DynamicPunch = 223, RockClimb = 431, StrangeSteam = 718,
    FlameWheel = 172, SacredFire = 221, FireFang = 424, Scald = 503,
    SteamEruption = 592, SizzlySlide = 682, PyroBall = 708, ScorchingSands = 743,
    HyperFang = 158, NeedleArm = 302, Extrasensory = 326, DragonRush = 407, ThunderFang = 422,
    Crunch = 242, BugBuzz = 405, ClangingScales = 654, BodySlam = 34,
    SplishySplash = 677, BuzzyBuzz = 681, FieryDance = 552, TorchSong = 799, AquaStep = 800,
    FireSpin = 83, Clamp = 128, Whirlpool = 250, SandTomb = 328,
    MagmaStorm = 463, Infestation = 611, SnapTrap = 707, ThunderCage = 747,
    AromaticMist = 597, Coaching = 739,

    // Damage followed by a mandatory recharge turn.
    HyperBeam = 63, BlastBurn = 307, HydroCannon = 308, FrenzyPlant = 338,
    GigaImpact = 416, RockWrecker = 439, RoarOfTime = 459, PrismaticLaser = 665,
    MeteorAssault = 722, Eternabeam = 723,

    Sing = 47, StunSpore = 78, Thunder = 87, Hypnosis = 95, Haze = 114, Glare = 137,
    PoisonGas = 139, LovelyKiss = 142, Spore = 147, CottonSpore = 178, WillOWisp = 261,
    PoisonFang = 305, GrassWhistle = 320, ClearSmog = 499, Bulldoze = 523, Hurricane = 542, VCreate = 557,
    FloatyFall = 678, BleakwindStorm = 774, WildboltStorm = 775, SandsearStorm = 776,

    SeismicToss = 69, DragonRage = 82, NightShade = 101, Psywave = 149, SuperFang = 162,
    Endeavor = 283, NaturesMadness = 671, Ruination = 803
}
public enum MoveCategory : byte { Physical, Special, Status }
public enum SecondaryEffectKind : byte { Burn, Poison, Paralysis, StatStage, AccuracyStage, Flinch, Freeze, Toxic, StatGroup, Confusion, Binding }
public sealed record SecondaryStatModifier(Stat? Stat,sbyte Delta,AccuracyStat? Accuracy=null);
public sealed record SecondaryEffectData(
    SecondaryEffectKind Kind,
    byte Chance,
    Stat Stat = Stat.Attack,
    sbyte Delta = 0,
    bool Self = false,
    IReadOnlyList<SecondaryStatModifier>? Changes = null);
public sealed record MoveData(
    MoveId Id,
    string Name,
    ushort Power,
    byte Accuracy,
    byte Pp,
    PokemonType Type,
    MoveCategory Category,
    PrimaryStatusCondition? Effect = null,
    IReadOnlyList<SecondaryEffectData>? SecondaryEffects = null,
    byte DrainPercent = 0,
    ushort FixedHpDamage = 0,
    bool SoundBased = false,
    bool RequiresRecharge = false);

public static class MoveCatalog
{
    private static readonly IReadOnlyDictionary<MoveId, MoveData> Entries = CreateEntries();

    public static IReadOnlyDictionary<ushort, ValidatedMoveMetadata> ValidatedMetadata => GeneratedMoveMetadata.Entries;
    public static string MetadataSource => GeneratedMoveMetadata.Source;
    public static string MetadataConfigurationSha256 => GeneratedMoveMetadata.ConfigurationSha256;

    private static Dictionary<MoveId, MoveData> CreateEntries()
    {
        var entries = new Dictionary<MoveId, MoveData>
        {
        [MoveId.Spikes] = SourceHazardRules067.SpikesDefinition,
        [MoveId.StealthRock] = SourceHazardRules067.StealthRockDefinition,
        [MoveId.ToxicSpikes] = SourceHazardRules067.ToxicSpikesDefinition,
        [MoveId.StickyWeb] = SourceHazardRules067.StickyWebDefinition,
        [MoveId.Encore] = new(MoveId.Encore,"Encore",0,100,5,PokemonType.Normal,MoveCategory.Status),
        [MoveId.Disable] = new(MoveId.Disable,"Disable",0,100,20,PokemonType.Normal,MoveCategory.Status),
        [MoveId.Torment] = new(MoveId.Torment,"Torment",0,100,15,PokemonType.Dark,MoveCategory.Status),
        [MoveId.Taunt] = new(MoveId.Taunt,"Taunt",0,100,20,PokemonType.Dark,MoveCategory.Status),
        [MoveId.Leafage] = new(MoveId.Leafage,"Leafage",40,100,40,PokemonType.Grass,MoveCategory.Physical),
        [MoveId.MegaDrain] = new(MoveId.MegaDrain,"Mega Drain",40,100,15,PokemonType.Grass,MoveCategory.Special,DrainPercent:50),
        [MoveId.Struggle] = new(MoveId.Struggle,"Struggle",50,0,1,PokemonType.Mystery,MoveCategory.Physical),
        [MoveId.Scratch] = new(MoveId.Scratch, "Scratch", 40, 100, 35, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.SandAttack] = new(MoveId.SandAttack, "Sand-Attack", 0, 100, 15, PokemonType.Ground, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.AccuracyStage, 0, Delta: -1)]),
        [MoveId.Headbutt] = new(MoveId.Headbutt, "Headbutt", 70, 100, 15, PokemonType.Normal, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Flinch, 30)]),
        [MoveId.Tackle] = new(MoveId.Tackle, "Tackle", 35, 95, 35, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.TailWhip] = new(MoveId.TailWhip, "Tail Whip", 0, 100, 30, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 0, Stat.Defense, -1)]),
        [MoveId.Pound] = new(MoveId.Pound, "Pound", 40, 100, 35, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.Growl] = new(MoveId.Growl, "Growl", 0, 100, 40, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 0, Stat.Attack, -1)]),
        [MoveId.Leer] = new(MoveId.Leer, "Leer", 0, 100, 30, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 0, Stat.Defense, -1)]),
        [MoveId.Rage] = new(MoveId.Rage, "Rage", 20, 100, 20, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.Bite] = new(MoveId.Bite, "Bite", 60, 100, 25, PokemonType.Dark, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Flinch, 30)]),
        [MoveId.FocusEnergy] = new(MoveId.FocusEnergy, "Focus Energy", 0, 100, 30, PokemonType.Normal, MoveCategory.Status),
        [MoveId.Supersonic] = new(MoveId.Supersonic, "Supersonic", 0, 55, 20, PokemonType.Normal, MoveCategory.Status, SecondaryEffects:[new(SecondaryEffectKind.Confusion,0)]),
        [MoveId.Rollout] = new(MoveId.Rollout, "Rollout", 30, 90, 20, PokemonType.Rock, MoveCategory.Physical),
        [MoveId.RainDance] = new(MoveId.RainDance, "Rain Dance", 0, 0, 5, PokemonType.Water, MoveCategory.Status),
        [MoveId.SelfDestruct] = new(MoveId.SelfDestruct, "Self-Destruct", 200, 100, 5, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.SonicBoom] = new(MoveId.SonicBoom, "Sonic Boom", 1, 90, 20, PokemonType.Normal, MoveCategory.Special, FixedHpDamage:20),
        [MoveId.Astonish] = new(MoveId.Astonish, "Astonish", 30, 100, 15, PokemonType.Ghost, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Flinch, 30)]),
        [MoveId.LeechLife] = new(MoveId.LeechLife, "Leech Life", 80, 100, 10, PokemonType.Bug, MoveCategory.Physical,DrainPercent:50),
        [MoveId.PoisonPowder] = SourcePrimaryStatusRules067.Definition(MoveId.PoisonPowder),
        [MoveId.SleepPowder] = SourcePrimaryStatusRules067.Definition(MoveId.SleepPowder),
        [MoveId.ThunderWave] = SourcePrimaryStatusRules067.Definition(MoveId.ThunderWave),
        [MoveId.Thunderbolt] = new(MoveId.Thunderbolt, "Thunderbolt", 95, 100, 15, PokemonType.Electric, MoveCategory.Special,
            SecondaryEffects: [new(SecondaryEffectKind.Paralysis, 10)]),
        [MoveId.Toxic] = SourcePrimaryStatusRules067.Definition(MoveId.Toxic),
        [MoveId.Confusion] = new(MoveId.Confusion, "Confusion", 50, 100, 25, PokemonType.Psychic, MoveCategory.Special, SecondaryEffects:[new(SecondaryEffectKind.Confusion,10)]),
        [MoveId.Meditate] = new(MoveId.Meditate, "Meditate", 0, 100, 40, PokemonType.Psychic, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Attack, 1)]),
        [MoveId.ConfuseRay] = new(MoveId.ConfuseRay, "Confuse Ray", 0, 100, 10, PokemonType.Ghost, MoveCategory.Status, SecondaryEffects:[new(SecondaryEffectKind.Confusion,0)]),
        [MoveId.Bide] = new(MoveId.Bide, "Bide", 1, 0, 10, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.Sludge] = new(MoveId.Sludge, "Sludge", 65, 100, 20, PokemonType.Poison, MoveCategory.Special,
            SecondaryEffects: [new(SecondaryEffectKind.Poison, 30)]),
        [MoveId.Amnesia] = new(MoveId.Amnesia, "Amnesia", 0, 100, 20, PokemonType.Psychic, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.SpecialDefense, 2)]),
        [MoveId.Detect] = new(MoveId.Detect, "Detect", 0, 100, 5, PokemonType.Normal, MoveCategory.Status),
        [MoveId.Charm] = new(MoveId.Charm, "Charm", 0, 100, 20, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Attack, -2)]),
        [MoveId.Yawn] = new(MoveId.Yawn, "Yawn", 0, 0, 10, PokemonType.Normal, MoveCategory.Status),
        [MoveId.Teleport] = new(MoveId.Teleport, "Teleport", 0, 100, 20, PokemonType.Psychic, MoveCategory.Status),
        [MoveId.DoubleTeam] = new(MoveId.DoubleTeam, "Double Team", 0, 100, 15, PokemonType.Normal, MoveCategory.Status),
        [MoveId.QuickAttack] = new(MoveId.QuickAttack, "Quick Attack", 40, 100, 30, PokemonType.Normal, MoveCategory.Physical),
        [MoveId.Screech] = new(MoveId.Screech, "Screech", 0, 85, 40, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Defense, -2)]),
        [MoveId.WaterGun] = new(MoveId.WaterGun, "Water Gun", 40, 100, 25, PokemonType.Water, MoveCategory.Special),
        [MoveId.Ember] = new(MoveId.Ember, "Ember", 40, 100, 25, PokemonType.Fire, MoveCategory.Special,
            SecondaryEffects: [new(SecondaryEffectKind.Burn, 10)]),
        [MoveId.FirePunch] = new(MoveId.FirePunch, "Fire Punch", 75, 100, 15, PokemonType.Fire, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Burn, 10)]),
        [MoveId.ThunderPunch] = new(MoveId.ThunderPunch, "Thunder Punch", 75, 100, 15, PokemonType.Electric, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Paralysis, 10)]),
        [MoveId.Absorb] = new(MoveId.Absorb, "Absorb", 20, 100, 25, PokemonType.Grass, MoveCategory.Special),
        [MoveId.Peck] = new(MoveId.Peck, "Peck", 35, 100, 35, PokemonType.Flying, MoveCategory.Physical),
        [MoveId.WingAttack] = new(MoveId.WingAttack, "Wing Attack", 60, 100, 35, PokemonType.Flying, MoveCategory.Physical),
        [MoveId.PoisonSting] = new(MoveId.PoisonSting, "Poison Sting", 15, 100, 35, PokemonType.Poison, MoveCategory.Physical),
        [MoveId.StringShot] = new(MoveId.StringShot, "String Shot", 0, 95, 40, PokemonType.Bug, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 0, Stat.Speed, -2)]),
        [MoveId.Howl] = new(MoveId.Howl, "Howl", 0, 100, 40, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Attack, 1)]),
        [MoveId.MudSlap] = new(MoveId.MudSlap, "Mud-Slap", 20, 100, 10, PokemonType.Ground, MoveCategory.Special,
            SecondaryEffects: [new(SecondaryEffectKind.AccuracyStage, 100, Delta: -1)]),
        [MoveId.Waterfall] = new(MoveId.Waterfall, "Waterfall", 80, 100, 15, PokemonType.Water, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Flinch, 20)]),
        [MoveId.ShadowBall] = new(MoveId.ShadowBall, "Shadow Ball", 80, 100, 15, PokemonType.Ghost, MoveCategory.Special,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 20, Stat.SpecialDefense, -1)]),
        [MoveId.DefenseCurl] = new(MoveId.DefenseCurl, "Defense Curl", 0, 0, 40, PokemonType.Normal, MoveCategory.Status,SecondaryEffects:[new(SecondaryEffectKind.StatStage,100,Stat.Defense,1,true)]),
        [MoveId.MudSport] = new(MoveId.MudSport, "Mud Sport", 0, 0, 15, PokemonType.Ground, MoveCategory.Status),
        [MoveId.RockThrow] = new(MoveId.RockThrow, "Rock Throw", 50, 90, 15, PokemonType.Rock, MoveCategory.Physical),
        [MoveId.Harden] = new(MoveId.Harden, "Harden", 0, 100, 30, PokemonType.Normal, MoveCategory.Status,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Defense, 1)]),
        [MoveId.RockTomb] = new(MoveId.RockTomb, "Rock Tomb", 60, 95, 15, PokemonType.Rock, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.StatStage, 100, Stat.Speed, -1)]),
        [MoveId.Block] = new(MoveId.Block, "Block", 0, 100, 5, PokemonType.Normal, MoveCategory.Status),
        [MoveId.Spark] = new(MoveId.Spark, "Spark", 65, 100, 20, PokemonType.Electric, MoveCategory.Physical,
            SecondaryEffects: [new(SecondaryEffectKind.Paralysis, 30)]),
        [MoveId.Charge] = new(MoveId.Charge, "Charge", 0, 100, 20, PokemonType.Electric, MoveCategory.Status),
        [MoveId.ShockWave] = new(MoveId.ShockWave, "Shock Wave", 60, 100, 20, PokemonType.Electric, MoveCategory.Special),
        };
        foreach (var generated in GeneratedMoveCatalog.Entries)
            entries[generated.Key] = generated.Value;
        entries[MoveId.Absorb] = entries[MoveId.Absorb] with { DrainPercent = 50 };
        foreach(var row in SourceDirectMoveCatalog067.Rows)entries[(MoveId)row.Id]=SourceDirectMoveCatalog067.Definition(row);
        return entries;
    }
    public static IReadOnlyList<string> UnsupportedGeneratedEffects => GeneratedMoveCatalog.UnsupportedEffects;
    public static bool TryGet(MoveId move, out MoveData data) => Entries.TryGetValue(move, out data!);
    public static MoveData Get(MoveId move)
    {
        if (Entries.TryGetValue(move, out var value)) return value;
        if (GeneratedMoveMetadata.Entries.ContainsKey((ushort)move))
            throw new NotSupportedException($"Move {move} has validated Expansion metadata but no executable C# mechanic.");
        throw new KeyNotFoundException($"Move {move} is absent from the validated Expansion catalog.");
    }
    public static ValidatedMoveMetadata GetMetadata(ushort moveId) => GeneratedMoveMetadata.Entries.TryGetValue(moveId, out var value)
        ? value
        : throw new KeyNotFoundException($"Validated move metadata is missing for ID {moveId}.");
    public static bool TryGetMetadata(ushort moveId, out ValidatedMoveMetadata metadata) => GeneratedMoveMetadata.Entries.TryGetValue(moveId, out metadata!);
}

public static class TypeEffectiveness
{
    public readonly record struct TypeSet(PokemonType Primary, PokemonType? Secondary = null)
    {
        public IEnumerable<PokemonType> All
        {
            get { yield return Primary; if (Secondary is { } secondary && secondary != Primary) yield return secondary; }
        }
    }

    public static double Multiplier(PokemonType move, TypeSet target) => target.All.Aggregate(1.0, (value, type) => value * Multiplier(move, type));

    public static double Multiplier(PokemonType move,IReadOnlyList<PokemonType> target)
    {
        if(target.Count is <1 or >2)throw new InvalidDataException("Expected one or two original defender types.");
        return target.Distinct().Aggregate(1.0,(value,type)=>value*BattleSourceRules.BaseTypeFactor(move,type));
    }
    public static double Multiplier(PokemonType move, PokemonType target)=>BattleSourceRules.BaseTypeFactor(move,target);
}
