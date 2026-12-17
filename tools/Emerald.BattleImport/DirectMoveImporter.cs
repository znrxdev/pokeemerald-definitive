using Emerald.Core;
using Emerald.Battle;
using System.Text.RegularExpressions;

namespace Emerald.BattleImport;

/// <summary>Verifies the reviewed direct-move profiles against source initializers. Preserve reasons for excluded rows.</summary>
internal static class DirectMoveImporter
{
    public sealed record Row(ushort Id, string Identifier, string Name, ushort Power, byte Accuracy, byte Pp,
        string Type, string Category, int Priority, string Target, int CriticalStage, bool AlwaysCritical, string[] InteractionFlags,
        SecondaryEffectData[]? SecondaryEffects = null, string PrimaryEffect = "EFFECT_HIT", int StrikeCount = 1,
        int RecoilPercent = 0, bool ThawsUser = false);
    public sealed record Exclusion(string Identifier, string Reason, string[]? Dependencies = null, bool AlreadyExecutable = false);
    public sealed record Result(Row[] Moves, Exclusion[] Excluded);

    public static Result Import(string text, string constants, string config,
        IReadOnlyDictionary<string, long> generations, bool composed = false, bool statChanges = false,
        bool fixedStrikes = false, bool recoilEffects = false)
    {
        var symbols = new Dictionary<string, long>(generations, StringComparer.Ordinal);
        var resolver = new ExpansionMacroResolver(symbols);
        void ReadSetting(string key, string missing)
        {
            var define = Regex.Match(config, @"(?m)^#define\s+" + key + @"\s+([^\r\n]+)");
            if (!define.Success)
                throw new InvalidDataException(missing);
            symbols[key] = resolver.Resolve(define.Groups[1].Value.Split("//")[0].Trim());
        }

        foreach (string key in new[]
        {
            "B_UPDATED_MOVE_DATA",
            "B_UPDATED_MOVE_TYPES",
            "B_UPDATED_MOVE_FLAGS"
        }

        )
            ReadSetting(key, "Missing source move config: " + key);
        if (composed)
            ReadSetting("B_USE_FROSTBITE", "Missing frostbite source config.");
        var ids = Regex.Matches(constants, @"(?m)^\s*(MOVE_\w+)\s*=\s*(\d+)\s*,").ToDictionary(m => m.Groups[1].Value, m => ushort.Parse(m.Groups[2].Value));
        var accepted = new List<Row>();
        var excluded = new List<Exclusion>();
        foreach (Match match in Regex.Matches(text, @"\[(MOVE_\w+)\]\s*=\s*\{"))
        {
            string id = match.Groups[1].Value;
            if (!ids.TryGetValue(id, out ushort number))
            {
                excluded.Add(new(id, "No literal active ID"));
                continue;
            }

            string original = Block(text, match.Index + match.Length - 1);
            try
            {
                string body = original;
                SecondaryEffectData[]? secondary = null;
                if (composed)
                {
                    var additional = Regex.Matches(body, @"\.additionalEffects\s*=\s*ADDITIONAL_EFFECTS\s*\(");
                    if (additional.Count > 1)
                        throw new NotSupportedException("Conditional additional-effect lists require separate review");
                    if (additional.Count == 1)
                    {
                        int start = additional[0].Index + additional[0].Length - 1;
                        string content = Block(body, start, '(', ')');
                        secondary = ParseAdditional(content, symbols, statChanges);
                        body = body.Remove(additional[0].Index, start - additional[0].Index + content.Length + 2);
                    }
                }

                var fields = new SourceInitializerFields(body, symbols);
                string Field(string key) => fields.Optional(key) ?? throw new NotSupportedException("Required field missing: " + key);
                long Number(string key, string? zero = null) => resolver.Resolve(fields.Optional(key) ?? zero ?? throw new NotSupportedException("Required numeric field missing: " + key));
                string primaryEffect = Field("effect");
                bool statChange = statChanges && primaryEffect == "EFFECT_STAT_CHANGE";
                bool recoil = recoilEffects && primaryEffect == "EFFECT_RECOIL";
                if (recoilEffects && !recoil || primaryEffect != "EFFECT_HIT" && !statChange && !recoil)
                    throw new NotSupportedException("Primary effect is outside reviewed damage/stat/recoil families");
                string target = Field("target");
                var targetConditional = Regex.Match(target, @"^([^?:]+)\?\s*(TARGET_\w+)\s*:\s*(TARGET_\w+)$");
                if (targetConditional.Success)
                    target = targetConditional.Groups[resolver.Resolve(targetConditional.Groups[1].Value) != 0 ? 2 : 3].Value;
                if (target != "TARGET_SELECTED" && !(composed && target is "TARGET_BOTH" or "TARGET_FOES_AND_ALLY") && !(statChange && target is "TARGET_USER" or "TARGET_USER_AND_ALLY"))
                    throw new NotSupportedException("Target outside supported ordinary single-battle target set");
                if (statChange)
                {
                    if (secondary is null || secondary.Any(e => e.Kind != SecondaryEffectKind.StatGroup || e.Chance != 0 || e.Self))
                        throw new NotSupportedException("Primary stat family requires unconditional source stat vectors and parent recipient");
                    secondary = secondary.Select(e => e with { Self = target is "TARGET_USER" or "TARGET_USER_AND_ALLY" }).ToArray();
                }

                int strikes = 1;
                int recoilPercent = 0;
                if (recoil)
                {
                    var argument = Regex.Match(Field("argument"), @"^\{\s*\.recoilPercentage\s*=\s*([^{}]+?)\s*\}$");
                    if (!argument.Success || target != "TARGET_SELECTED")
                        throw new NotSupportedException("Recoil requires selected target and one percentage argument");
                    recoilPercent = (int)resolver.Resolve(argument.Groups[1].Value.Trim().TrimEnd(','));
                    if (recoilPercent is not (25 or 33 or 50))
                        throw new NotSupportedException("Unreviewed recoil percentage");
                }

                if (fixedStrikes)
                {
                    strikes = (int)Number("strikeCount", "1");
                    if (strikes is not (2 or 3) || primaryEffect != "EFFECT_HIT" || target != "TARGET_SELECTED")
                        throw new NotSupportedException("Explicit fixed-strike family requires ordinary selected2/3 hits");
                    if (fields.Optional("multiHit") is not null)
                        throw new NotSupportedException("Variable hits require their existing separate count projection");
                }

                foreach (string key in new[]
                {
                    "additionalEffects",
                    "argument",
                    "strikeCount",
                    "minStrikeCount",
                    "maxStrikeCount",
                    "recoil",
                    "ignoresDefensive",
                    "ignoresTargetAbility",
                    "ignoresDefenseEvasionStages"
                }

                )
                    if (fields.Optional(key) is not null && !(fixedStrikes && key == "strikeCount") && !(recoil && key == "argument"))
                        throw new NotSupportedException("Requires additional rule: " + key);
                string name = Field("name");
                var literal = Regex.Match(name, "^COMPOUND_STRING\\(\"([^\"\\\\]*)\"\\)$");
                if (!literal.Success)
                    throw new NotSupportedException("Nonliteral move name");
                long power = Number("power");
                long accuracy = Number("accuracy");
                long pp = Number("pp");
                long priority = Number("priority", "0");
                long critical = Number("criticalHitStage", "0");
                long always = Number("alwaysCriticalHit", "0");
                if ((statChange ? power != 0 : power is < 1 or > 250) || accuracy is < 0 or > 100 || pp is < 1 or > 40
                    || priority is < -7 or > 5 || critical is < 0 or > 4 || always is < 0 or > 1)
                    throw new NotSupportedException("Numeric move range outside reviewed contract");
                string type = Field("type");
                var conditional = Regex.Match(type, @"^([^?:]+)\?\s*(TYPE_\w+)\s*:\s*(TYPE_\w+)$");
                if (conditional.Success)
                    type = conditional.Groups[resolver.Resolve(conditional.Groups[1].Value) != 0 ? 2 : 3].Value;
                _ = SourcePokemonData.ParseType(type);
                string category = Field("category");
                if (statChange ? category != "DAMAGE_CATEGORY_STATUS" : category is not ("DAMAGE_CATEGORY_PHYSICAL" or "DAMAGE_CATEGORY_SPECIAL"))
                    throw new NotSupportedException("Category does not match reviewed primary family");
                string[] flags = Regex.Matches(body, @"(?m)^\s*\.(\w+)\s*=")
                    .Select(m => m.Groups[1].Value)
                    .Where(key => key is not ("name" or "description" or "effect" or "power" or "type"
                        or "accuracy" or "pp" or "priority" or "target" or "category" or "criticalHitStage"
                        or "alwaysCriticalHit" or "battleAnimScript")
                        && !key.StartsWith("contest", StringComparison.Ordinal))
                    .Distinct().ToArray();
                foreach (string flag in flags.Where(f =>
                    !(fixedStrikes && (f == "strikeCount" || f == "minimizeDoubleDamage" && Number(f) == 0)) &&
                    !(recoil && (f == "argument" || f == "thawsUser"))))
                    if (flag is not ("makesContact" or "validApprenticeMove" or "slicingMove"
                        or "punchingMove" or "ballisticMove" or "metronomeBanned" or "windMove"
                        or "ignoresKingsRock" or "pulseMove" or "skyBattleBanned")
                        && !(statChange && flag is "zMove" or "snatchAffected" or "magicCoatAffected"
                            or "soundMove" or "danceMove" or "ignoresProtect"
                            or "ignoresSubstitute" or "mirrorMoveBanned"))
                        throw new NotSupportedException("Requires additional move behavior: " + flag);
                accepted.Add(new(number, id, literal.Groups[1].Value, (ushort)power, (byte)accuracy, (byte)pp,
                    type, category, (int)priority, target, (int)critical, always != 0, flags, secondary, primaryEffect,
                    strikes, recoilPercent, recoil && Number("thawsUser", "0") != 0));
            }
            catch (NotSupportedException ex)
            {
                excluded.Add(Exclude(id, number, ex.Message, original));
            }
            catch (ExpansionMacroResolver.MacroResolutionException ex)
            {
                excluded.Add(Exclude(id, number, "Unresolved source expression: " + ex.Message, original));
            }
        }

        if (accepted.Select(m => m.Id).Distinct().Count() != accepted.Count)
            throw new InvalidDataException("Ambiguous direct move IDs.");
        return new(accepted.OrderBy(m => m.Id).ToArray(), excluded.ToArray());
    }

    private static Exclusion Exclude(string id, ushort number, string reason, string body)
    {
        var dependencies = new List<string>();
        string effect = Regex.Match(body, @"\.effect\s*=\s*([^,\n]+)").Groups[1].Value.Trim();
        if (effect.Length > 0)
            dependencies.Add("primary:" + effect);
        if (body.Contains(".additionalEffects", StringComparison.Ordinal))
            dependencies.AddRange(Regex.Matches(body, @"\.moveEffect\s*=\s*([^,\n]+)").Select(m => "additional:" + m.Groups[1].Value.Trim()));
        dependencies.AddRange(Regex.Matches(body, @"\.(multiHit|strikeCount|cantUseTwice|argument|ignoresTargetAbility|ignoresProtect|target)\s*=\s*([^,\n]+)").Select(m => m.Groups[1].Value + ":" + m.Groups[2].Value.Trim()));
        return new(id, reason, dependencies.Distinct().ToArray(), BattleState.HasPrimaryHandler((MoveId)number));
    }

    private static SecondaryEffectData[] ParseAdditional(string content, IReadOnlyDictionary<string, long> symbols, bool statChanges)
    {
        var result = new List<SecondaryEffectData>();
        int cursor = 0;
        while (cursor < content.Length)
        {
            while (cursor < content.Length && (char.IsWhiteSpace(content[cursor]) || content[cursor] == ','))
                cursor++;
            if (cursor == content.Length)
                break;
            if (content[cursor] != '{')
                throw new NotSupportedException("Additional-effect macro argument is not an initializer");
            string body = Block(content, cursor);
            cursor += body.Length + 2;
            var fields = new SourceInitializerFields(body, symbols);
            var resolver = new ExpansionMacroResolver(symbols);
            long Number(string key, string zero = "0") => resolver.Resolve(fields.Optional(key) ?? zero);
            string kind = fields.Optional("moveEffect") ?? throw new NotSupportedException("Missing additional moveEffect");
            if (statChanges)
                kind = kind switch
                {
                    "STAT_CHANGE_EFFECT_PLUS" => "MOVE_EFFECT_STAT_PLUS",
                    "STAT_CHANGE_EFFECT_MINUS" => "MOVE_EFFECT_STAT_MINUS",
                    _ => kind
                };
            foreach (Match field in Regex.Matches(body, @"(?m)^\s*\.(\w+)\s*="))
                if (field.Groups[1].Value is not ("moveEffect" or "chance" or "self" or "attack" or "defense" or "spAtk" or "spDef" or "speed" or "accuracy" or "evasion"))
                    throw new NotSupportedException("Additional condition or rule: " + field.Groups[1].Value);
            long chance = Number("chance"), self = Number("self");
            if (chance is < 0 or > 100 || self is < 0 or > 1)
                throw new NotSupportedException("Additional probability/recipient out of range");
            if (kind is "MOVE_EFFECT_STAT_PLUS" or "MOVE_EFFECT_STAT_MINUS")
            {
                var modifiers = new List<SecondaryStatModifier>();
                foreach (var(key, stat, accuracy)in new (string, Stat? , AccuracyStat? )[]
                {
                    ("attack", Stat.Attack, null),
                    ("defense", Stat.Defense, null),
                    ("spAtk", Stat.SpecialAttack, null),
                    ("spDef", Stat.SpecialDefense, null),
                    ("speed", Stat.Speed, null),
                    ("accuracy", null, AccuracyStat.Accuracy),
                    ("evasion", null, AccuracyStat.Evasion)
                }

                )
                {
                    long value = Number(key);
                    if (value is < 0 or > 6)
                        throw new NotSupportedException("Stat modifier magnitude out of range");
                    if (value != 0)
                        modifiers.Add(new(stat, (sbyte)(kind == "MOVE_EFFECT_STAT_MINUS" ? -value : value), accuracy));
                }

                if (modifiers.Count == 0)
                    throw new NotSupportedException("Empty additional stat vector");
                result.Add(new(SecondaryEffectKind.StatGroup, (byte)chance, Self: self != 0, Changes: modifiers.AsReadOnly()));
                continue;
            }

            foreach (string stat in new[]
            {
                "attack",
                "defense",
                "spAtk",
                "spDef",
                "speed",
                "accuracy",
                "evasion"
            }

            )
                if (fields.Optional(stat) is not null)
                    throw new NotSupportedException("Stat vector on non-stat additional effect");
            var effect = kind switch
            {
                "MOVE_EFFECT_BURN" => SecondaryEffectKind.Burn,
                "MOVE_EFFECT_POISON" => SecondaryEffectKind.Poison,
                "MOVE_EFFECT_PARALYSIS" => SecondaryEffectKind.Paralysis,
                "MOVE_EFFECT_TOXIC" => SecondaryEffectKind.Toxic,
                "MOVE_EFFECT_FLINCH" => SecondaryEffectKind.Flinch,
                "MOVE_EFFECT_FREEZE" => SecondaryEffectKind.Freeze,
                "MOVE_EFFECT_FREEZE_OR_FROSTBITE" when symbols["B_USE_FROSTBITE"] == 0 => SecondaryEffectKind.Freeze,
                _ => throw new NotSupportedException("Unimplemented additional effect: " + kind)};
            result.Add(new(effect, (byte)chance, Self: self != 0));
        }

        if (result.Count == 0)
            throw new NotSupportedException("Empty additional effects");
        return result.ToArray();
    }

    private static string Block(string text, int start, char open = '{', char close = '}')
    {
        int depth = 0;
        bool quote = false, escape = false, line = false, comment = false;
        for (int i = start; i < text.Length; i++)
        {
            char c = text[i], next = i + 1 < text.Length ? text[i + 1] : '\0';
            if (line)
            {
                if (c == '\n')
                    line = false;
                continue;
            }

            if (comment)
            {
                if (c == '*' && next == '/')
                {
                    comment = false;
                    i++;
                }

                continue;
            }

            if (quote)
            {
                if (escape)
                    escape = false;
                else if (c == '\\')
                    escape = true;
                else if (c == '"')
                    quote = false;
                continue;
            }

            if (c == '/' && next == '/')
            {
                line = true;
                i++;
                continue;
            }

            if (c == '/' && next == '*')
            {
                comment = true;
                i++;
                continue;
            }

            if (c == '"')
            {
                quote = true;
                continue;
            }

            if (c == open)
                depth++;
            else if (c == close && --depth == 0)
                return text[(start + 1)..i];
        }

        throw new InvalidDataException("Unbalanced original move initializer.");
    }
}
