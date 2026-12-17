using Emerald.Core;
using System.Text.RegularExpressions;

namespace Emerald.BattleImport;

/// <summary>Only selected one-line initializer fields and their enclosing conditional branches.
/// Never evaluates unrelated source fields or executes the C preprocessor.</summary>
internal sealed class SourceInitializerFields(string body, IReadOnlyDictionary<string, long> symbols)
{
    public string? Optional(string field)
    {
        var stack = new List<Branch>();
        var matches = new List<string>();
        foreach (string raw in body.Split('\n'))
        {
            string line = raw.Split("//")[0].Trim();
            var directive = Regex.Match(line, @"^#(if|elif|else|endif|ifdef|ifndef)\b(.*)$");
            if (directive.Success)
            {
                string op = directive.Groups[1].Value, condition = directive.Groups[2].Value.Trim();
                if ((op is "else" or "endif") && condition.Length != 0)
                    throw new InvalidDataException("Trailing source directive tokens.");
                if ((op is "if" or "elif") && condition.Length == 0)
                    throw new InvalidDataException("Missing source branch condition.");
                if (op is "if" or "ifdef" or "ifndef")
                {
                    if (op != "if")
                        condition = "UNSUPPORTED_DIRECTIVE_" + op + " " + condition;
                    stack.Add(new Branch(condition));
                }
                else
                {
                    if (stack.Count == 0)
                        throw new InvalidDataException("Unbalanced source conditional.");
                    var frame = stack[^1];
                    if (op == "endif")
                        stack.RemoveAt(stack.Count - 1);
                    else if (frame.Else)
                        throw new InvalidDataException("Source branch after else.");
                    else if (op == "else")
                        frame.Else = true;
                    else
                        frame.Conditions.Add(condition);
                }

                continue;
            }

            var m = Regex.Match(line, @"^\." + Regex.Escape(field) + @"\s*=\s*(.+)$");
            if (m.Success && stack.All(f => f.Active(symbols)))
                matches.Add(m.Groups[1].Value.Trim().TrimEnd(',').Trim());
        }

        if (stack.Count != 0)
            throw new InvalidDataException("Unclosed source conditional.");
        return matches.Count switch
        {
            0 => null,
            1 => matches[0],
            _ => throw new NotSupportedException("Ambiguous configured source field: " + field)};
    }

    private sealed class Branch(string first)
    {
        public List<string> Conditions { get; } = [first];
        public bool Else { get; set; }

        public bool Active(IReadOnlyDictionary<string, long> symbols)
        {
            var resolver = new ExpansionMacroResolver(symbols);
            for (int i = 0; i < Conditions.Count; i++)
                if (resolver.Resolve(Conditions[i]) != 0)
                    return !Else && i == Conditions.Count - 1;
            return Else;
        }
    }

    public static string ResolveType(string token, string header, IReadOnlyDictionary<string, long> symbols)
    {
        if (token.StartsWith("TYPE_", StringComparison.Ordinal))
        {
            _ = SourcePokemonData.ParseType(token);
            return token;
        }

        var definitions = Regex.Matches(header, @"(?m)^\s*#define\s+" + Regex.Escape(token) + @"\s+([^\r\n]+)");
        if (definitions.Count != 1)
            throw new NotSupportedException("Ambiguous original type alias: " + token);
        string expression = definitions[0].Groups[1].Value.Split("//")[0].Trim();
        if (Regex.IsMatch(expression, @"^TYPE_\w+$"))
        {
            _ = SourcePokemonData.ParseType(expression);
            return expression;
        }

        var m = Regex.Match(expression, @"^\(\s*([^?:]+)\?\s*(TYPE_\w+)\s*:\s*(TYPE_\w+)\s*\)$");
        if (!m.Success)
            throw new NotSupportedException("Unsupported source type macro: " + token);
        _ = SourcePokemonData.ParseType(m.Groups[2].Value);
        _ = SourcePokemonData.ParseType(m.Groups[3].Value);
        return m.Groups[new ExpansionMacroResolver(symbols).Resolve(m.Groups[1].Value) != 0 ? 2 : 3].Value;
    }
}
