using System.Globalization;

namespace Emerald.BattleImport;

/// <summary>
/// Resolves the small, deterministic integer-expression subset used by the
/// Expansion data generators. Unknown identifiers and unsupported C syntax are
/// rejected instead of being guessed.
/// </summary>
internal sealed class ExpansionMacroResolver
{
    private readonly IReadOnlyDictionary<string, long> _symbols;

    public ExpansionMacroResolver(IReadOnlyDictionary<string, long>? symbols = null)
        => _symbols = symbols ?? new Dictionary<string, long>(StringComparer.Ordinal);

    public bool TryResolve(string expression, out long value, out string? rejection)
    {
        try
        {
            var parser = new Parser(expression, _symbols);
            value = parser.Parse();
            rejection = null;
            return true;
        }
        catch (MacroResolutionException ex)
        {
            value = 0;
            rejection = ex.Message;
            return false;
        }
        catch (OverflowException)
        {
            value = 0;
            rejection = "integer overflow";
            return false;
        }
    }

    public long Resolve(string expression)
        => TryResolve(expression, out var value, out var rejection)
            ? value
            : throw new MacroResolutionException(rejection!);

    public sealed class MacroResolutionException(string message) : FormatException(message);

    private sealed class Parser
    {
        private readonly string _text;
        private readonly IReadOnlyDictionary<string, long> _symbols;
        private int _index;

        public Parser(string text, IReadOnlyDictionary<string, long> symbols)
        {
            _text = text ?? throw new ArgumentNullException(nameof(text));
            _symbols = symbols;
        }

        public long Parse()
        {
            var result = ParseConditional();
            SkipWhitespace();
            if (_index != _text.Length)
                throw Reject($"unsupported token near '{_text[_index..]}'");
            return result;
        }

        private long ParseConditional()
        {
            var condition = ParseLogicalOr();
            SkipWhitespace();
            if (!Take('?')) return condition;
            var whenTrue = ParseConditional();
            SkipWhitespace();
            if (!Take(':')) throw Reject("missing conditional false branch");
            var whenFalse = ParseConditional();
            return condition != 0 ? whenTrue : whenFalse;
        }

        private long ParseLogicalOr()
        {
            var result = ParseComparison();
            while (true)
            {
                SkipWhitespace();
                if (_index + 1 >= _text.Length || _text[_index] != '|' || _text[_index + 1] != '|') return result;
                _index += 2;
                var right = ParseComparison();
                result = (result != 0 || right != 0) ? 1 : 0;
            }
        }

        private long ParseComparison()
        {
            var result = ParseBitwiseOr();
            while (true)
            {
                SkipWhitespace();
                string? op = null;
                if (_index + 1 < _text.Length && (_text[_index..(_index + 2)] is ">=" or "<=" or "==" or "!="))
                {
                    op = _text[_index..(_index + 2)];
                    _index += 2;
                }
                else if (_index < _text.Length && (_text[_index] is '>' or '<'))
                {
                    op = _text[_index++].ToString();
                }
                if (op is null) return result;
                var right = ParseBitwiseOr();
                result = op switch
                {
                    ">=" => result >= right ? 1 : 0,
                    "<=" => result <= right ? 1 : 0,
                    "==" => result == right ? 1 : 0,
                    "!=" => result != right ? 1 : 0,
                    ">" => result > right ? 1 : 0,
                    "<" => result < right ? 1 : 0,
                    _ => throw Reject($"unsupported comparison '{op}'")
                };
            }
        }

        private long ParseBitwiseOr()
        {
            var result = ParseBitwiseAnd();
            while (true)
            {
                SkipWhitespace();
                if (_index + 1 < _text.Length && _text[_index] == '|' && _text[_index + 1] == '|') return result;
                if (!Take('|')) return result;
                result |= ParseBitwiseAnd();
            }
        }

        private long ParseBitwiseAnd()
        {
            var result = ParseShift();
            while (true)
            {
                SkipWhitespace();
                if (!Take('&')) return result;
                if (Take('&')) throw Reject("logical AND is unsupported");
                result &= ParseShift();
            }
        }

        private long ParseShift()
        {
            var result = ParseAdditive();
            while (true)
            {
                SkipWhitespace();
                if (_index + 1 < _text.Length && _text[_index] == '<' && _text[_index + 1] == '<')
                {
                    _index += 2;
                    var amount = ParseAdditive();
                    if (amount is < 0 or > 63) throw Reject("shift count is outside the supported range");
                    result = checked(result << (int)amount);
                }
                else if (_index + 1 < _text.Length && _text[_index] == '>' && _text[_index + 1] == '>')
                {
                    _index += 2;
                    var amount = ParseAdditive();
                    if (amount is < 0 or > 63) throw Reject("shift count is outside the supported range");
                    result >>= (int)amount;
                }
                else return result;
            }
        }

        private long ParseAdditive()
        {
            var result = ParseMultiplicative();
            while (true)
            {
                SkipWhitespace();
                if (Take('+')) result = checked(result + ParseMultiplicative());
                else if (Take('-')) result = checked(result - ParseMultiplicative());
                else return result;
            }
        }

        private long ParseMultiplicative()
        {
            var result = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (Take('*')) result = checked(result * ParseUnary());
                else if (Take('/'))
                {
                    var divisor = ParseUnary();
                    if (divisor == 0) throw Reject("division by zero");
                    result /= divisor;
                }
                else return result;
            }
        }

        private long ParseUnary()
        {
            SkipWhitespace();
            if (Take('+')) return ParseUnary();
            if (Take('-')) return checked(-ParseUnary());
            if (Take('('))
            {
                var result = ParseConditional();
                SkipWhitespace();
                if (!Take(')')) throw Reject("missing closing parenthesis");
                return result;
            }
            return ParseAtom();
        }

        private long ParseAtom()
        {
            SkipWhitespace();
            var start = _index;
            while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] == '_'))
                _index++;
            if (start == _index) throw Reject("expected integer literal or symbol");
            var token = _text[start.._index];
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                var hexToken = token[2..].TrimEnd('u', 'U', 'l', 'L');
                if (hexToken.Length > 0 && long.TryParse(hexToken, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex))
                    return hex;
                throw Reject($"invalid hexadecimal literal '{token}'");
            }
            var numericToken = token.TrimEnd('u', 'U', 'l', 'L');
            if (numericToken.Length > 0 && long.TryParse(numericToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
                return integer;
            if (_symbols.TryGetValue(token, out var symbol)) return symbol;
            throw Reject($"unknown symbol '{token}'");
        }

        private bool Take(char expected)
        {
            if (_index < _text.Length && _text[_index] == expected)
            {
                _index++;
                return true;
            }
            return false;
        }

        private void SkipWhitespace()
        {
            while (_index < _text.Length && char.IsWhiteSpace(_text[_index])) _index++;
        }

        private static MacroResolutionException Reject(string message) => new(message);
    }
}
