// Shared source: compiled into Moderato.Localization (net11) and linked into Moderato.Localization.Generators
// (netstandard2.0), so the runtime and the build-time checks parse identically. Keep it netstandard2.0-compatible.
using System.Globalization;
using System.Text;

namespace Moderato.Localization.MessageFormat;

/// <summary>
/// Parses the supported ICU MessageFormat subset: text with apostrophe escaping, <c>{name}</c>,
/// <c>{name, number[, integer|percent]}</c>, <c>{name, date|time[, short|medium|long|full]}</c>,
/// <c>{name, plural|selectordinal, [offset:N] =N {...} one {...} other {...}}</c> with <c>#</c>, and
/// <c>{name, select, key {...} other {...}}</c>, nested. Culture-invariant: ordinal comparisons, invariant numbers.
/// </summary>
internal static class IcuParser
{
    /// <summary>
    /// Nesting limit: overlay files are external input; a deeper message is rejected, not a stack overflow.
    /// </summary>
    public const int MaxDepth = 32;

    public static IcuParseResult Parse(string pattern)
    {
        var parser = new Parser(pattern);
        var message = parser.ParseMessage(isInPlural: false, isSubMessage: false, depth: 0);
        return message is not null && parser.Error is null
            ? new IcuParseResult(message, null)
            : new IcuParseResult(null, parser.Error);
    }

    private sealed class Parser(
        string text
    )
    {
        private readonly string _text = text;
        private readonly StringBuilder _literal = new();
        private readonly List<IcuArgumentReference> _arguments = [];
        private int _position;

        public IcuParseError? Error { get; private set; }

        private bool IsAtEnd => _position >= _text.Length;

        private char Current => _text[_position];

        /// <summary>
        /// Parses up to the end (top level) or up to, not including, the closing <c>}</c> (sub-message).
        /// </summary>
        public IcuMessage? ParseMessage(bool isInPlural, bool isSubMessage, int depth)
        {
            if (depth > MaxDepth)
            {
                return Fail(_position, $"Nested deeper than {MaxDepth} levels");
            }

            var nodes = new List<IcuNode>();
            var start = _literal.Length;
            while (!IsAtEnd)
            {
                var character = Current;
                if (character == '{')
                {
                    Flush(nodes, start);
                    var argument = ParseArgument(isInPlural, depth);
                    if (argument is null)
                    {
                        return null;
                    }

                    nodes.Add(argument);
                }
                else if (character == '}')
                {
                    if (isSubMessage)
                    {
                        break;
                    }

                    return Fail(_position, "Unmatched '}'; quote it as '}'");
                }
                else if (character == '#' && isInPlural)
                {
                    Flush(nodes, start);
                    nodes.Add(IcuPound.Instance);
                    _position++;
                }
                else if (character == '\'')
                {
                    ReadApostrophe(isInPlural);
                }
                else
                {
                    _ = _literal.Append(character);
                    _position++;
                }
            }

            Flush(nodes, start);
            var arguments = depth == 0 ? _arguments.ToArray() : [];
            return new IcuMessage(nodes.ToArray(), arguments);
        }

        /// <summary>
        /// ICU apostrophe mode DOUBLE_OPTIONAL: <c>''</c> is one apostrophe; an apostrophe before a syntax character
        /// (<c>{</c>, <c>}</c>, <c>#</c> in a plural, <c>|</c>) starts quoted literal text up to the next single
        /// apostrophe (or the end); any other apostrophe is literal.
        /// </summary>
        private void ReadApostrophe(bool isInPlural)
        {
            var next = _position + 1 < _text.Length ? _text[_position + 1] : '\0';
            if (next == '\'')
            {
                _ = _literal.Append('\'');
                _position += 2;
                return;
            }

            if (next is not ('{' or '}' or '|') && !(next == '#' && isInPlural))
            {
                _ = _literal.Append('\'');
                _position++;
                return;
            }

            _position++;
            while (!IsAtEnd)
            {
                if (Current == '\'')
                {
                    if (_position + 1 < _text.Length && _text[_position + 1] == '\'')
                    {
                        _ = _literal.Append('\'');
                        _position += 2;
                        continue;
                    }

                    _position++;
                    return;
                }

                _ = _literal.Append(Current);
                _position++;
            }
        }

        private void Flush(List<IcuNode> nodes, int start)
        {
            if (_literal.Length > start)
            {
                nodes.Add(new IcuText(_literal.ToString(start, _literal.Length - start)));
                _literal.Length = start;
            }
        }

        private IcuNode? ParseArgument(bool isInPlural, int depth)
        {
            var start = _position;
            _position++;
            SkipWhiteSpace();
            var nameStart = _position;
            var name = Read(IsNameCharacter);
            if (name.Length == 0)
            {
                return Fail<IcuNode>(_position, "Expected a placeholder name (letters, digits, '_')");
            }

            AddArgument(name, nameStart);
            SkipWhiteSpace();
            if (IsAtEnd || (Current != '}' && Current != ','))
            {
                return Fail<IcuNode>(_position, "Expected ',' or '}'");
            }

            if (Current == '}')
            {
                _position++;
                return new IcuArgument(name, IcuArgumentType.Simple, IcuStyle.Default);
            }

            _position++;
            SkipWhiteSpace();
            var typeStart = _position;
            var type = Read(IsNameCharacter);
            SkipWhiteSpace();
            return type switch
            {
                "number" => ParseFormatted(name, IcuArgumentType.Number, type),
                "date" => ParseFormatted(name, IcuArgumentType.Date, type),
                "time" => ParseFormatted(name, IcuArgumentType.Time, type),
                "plural" => ParsePlural(name, isOrdinal: false, start, depth),
                "selectordinal" => ParsePlural(name, isOrdinal: true, start, depth),
                "select" => ParseSelect(name, isInPlural, start, depth),
                "" => Fail<IcuNode>(typeStart, "Expected an argument type"),
                _ => Fail<IcuNode>(
                    typeStart,
                    $"Unsupported argument type '{type}'; use number, date, time, plural, selectordinal or select"),
            };
        }

        private IcuArgument? ParseFormatted(string name, IcuArgumentType type, string typeName)
        {
            if (IsAtEnd || (Current != '}' && Current != ','))
            {
                return Fail<IcuArgument>(_position, "Expected ',' or '}'");
            }

            if (Current == '}')
            {
                _position++;
                return new IcuArgument(name, type, IcuStyle.Default);
            }

            _position++;
            SkipWhiteSpace();
            var styleStart = _position;
            while (!IsAtEnd && Current != '}')
            {
                _position++;
            }

            if (IsAtEnd)
            {
                return Fail<IcuArgument>(_position, "Expected '}'");
            }

            var styleText = _text.Substring(styleStart, _position - styleStart).TrimEnd();
            _position++;
            IcuStyle? style = type == IcuArgumentType.Number
                ? styleText switch
                {
                    "integer" => IcuStyle.Integer,
                    "percent" => IcuStyle.Percent,
                    _ => null,
                }
                : styleText switch
                {
                    "short" => IcuStyle.Short,
                    "medium" => IcuStyle.Medium,
                    "long" => IcuStyle.Long,
                    "full" => IcuStyle.Full,
                    _ => null,
                };
            if (style is null)
            {
                return Fail<IcuArgument>(styleStart, type == IcuArgumentType.Number
                    ? $"Unsupported number style '{styleText}'; use integer or percent"
                    : $"Unsupported {typeName} style '{styleText}'; use short, medium, long or full");
            }

            return new IcuArgument(name, type, style.Value);
        }

        private IcuPlural? ParsePlural(string name, bool isOrdinal, int start, int depth)
        {
            if (!Expect(','))
            {
                return null;
            }

            SkipWhiteSpace();
            var offset = 0m;
            const string OffsetPrefix = "offset:";
            if (string.CompareOrdinal(_text, _position, OffsetPrefix, 0, OffsetPrefix.Length) == 0)
            {
                _position += OffsetPrefix.Length;
                SkipWhiteSpace();
                var numberStart = _position;
                if (ReadNumber() is not { } value)
                {
                    return Fail<IcuPlural>(numberStart, "Expected a number after 'offset:'");
                }

                offset = value;
            }

            var cases = new List<IcuPluralCase>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            IcuMessage? other = null;
            while (true)
            {
                SkipWhiteSpace();
                if (IsAtEnd || (Current != '}' && Current != '=' && !IsNameCharacter(Current)))
                {
                    return Fail<IcuPlural>(_position, "Expected a case or '}'");
                }

                if (Current == '}')
                {
                    _position++;
                    break;
                }

                var keyStart = _position;
                decimal? exact = null;
                var category = PluralCategory.Other;
                string key;
                if (Current == '=')
                {
                    _position++;
                    var numberStart = _position;
                    if (ReadNumber() is not { } value)
                    {
                        return Fail<IcuPlural>(numberStart, "Expected a number after '='");
                    }

                    exact = value;
                    key = "=" + value.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    key = Read(IsNameCharacter);
                    if (CategoryOf(key) is not { } known)
                    {
                        return Fail<IcuPlural>(
                            keyStart,
                            $"Unknown plural category '{key}'; use zero, one, two, few, many, other or =N");
                    }

                    category = known;
                }

                if (!keys.Add(key))
                {
                    return Fail<IcuPlural>(keyStart, $"Duplicate case '{key}'");
                }

                var message = ParseCaseMessage(isInPlural: true, depth);
                if (message is null)
                {
                    return null;
                }

                if (exact is null && category == PluralCategory.Other)
                {
                    other = message;
                }
                else
                {
                    cases.Add(new IcuPluralCase(exact, category, message));
                }
            }

            return other is null
                ? Fail<IcuPlural>(start, $"{(isOrdinal ? "Selectordinal" : "Plural")} needs an 'other' case")
                : new IcuPlural(name, isOrdinal, offset, cases.ToArray(), other);
        }

        private IcuSelect? ParseSelect(string name, bool isInPlural, int start, int depth)
        {
            if (!Expect(','))
            {
                return null;
            }

            var cases = new List<IcuSelectCase>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            IcuMessage? other = null;
            while (true)
            {
                SkipWhiteSpace();
                if (IsAtEnd || (Current != '}' && !IsNameCharacter(Current)))
                {
                    return Fail<IcuSelect>(_position, "Expected a case or '}'");
                }

                if (Current == '}')
                {
                    _position++;
                    break;
                }

                var keyStart = _position;
                var key = Read(IsNameCharacter);
                if (!IsAtEnd && Current == '-')
                {
                    return Fail<IcuSelect>(
                        _position,
                        $"Select key '{key}-…' contains '-': write it in camelCase, as FormatJS requires");
                }

                if (!keys.Add(key))
                {
                    return Fail<IcuSelect>(keyStart, $"Duplicate case '{key}'");
                }

                var message = ParseCaseMessage(isInPlural, depth);
                if (message is null)
                {
                    return null;
                }

                if (key == "other")
                {
                    other = message;
                }
                else
                {
                    cases.Add(new IcuSelectCase(key, message));
                }
            }

            return other is null
                ? Fail<IcuSelect>(start, "Select needs an 'other' case")
                : new IcuSelect(name, cases.ToArray(), other);
        }

        /// <summary>Parses <c>{ message }</c> after a case key.</summary>
        private IcuMessage? ParseCaseMessage(bool isInPlural, int depth)
        {
            SkipWhiteSpace();
            if (IsAtEnd || Current != '{')
            {
                return Fail(_position, "Expected '{'");
            }

            _position++;
            var message = ParseMessage(isInPlural, isSubMessage: true, depth + 1);
            if (message is null)
            {
                return null;
            }

            if (IsAtEnd)
            {
                return Fail(_position, "Expected '}'");
            }

            _position++;
            return message;
        }

        private bool Expect(char expected)
        {
            if (!IsAtEnd && Current == expected)
            {
                _position++;
                return true;
            }

            _ = Fail<object>(_position, $"Expected '{expected}'");
            return false;
        }

        /// <summary>An invariant decimal: optional '-', digits, optional fraction.</summary>
        private decimal? ReadNumber()
        {
            var start = _position;
            if (!IsAtEnd && Current == '-')
            {
                _position++;
            }

            var digitsStart = _position;
            while (!IsAtEnd && (IsAsciiDigit(Current) || Current == '.'))
            {
                _position++;
            }

#if NETSTANDARD2_0
            var digits = _text.Substring(start, _position - start);
#else
            var digits = _text.AsSpan(start, _position - start);
#endif
            if (_position == digitsStart ||
                !decimal.TryParse(
                    digits,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                _position = start;
                return null;
            }

            return value;
        }

        private string Read(Func<char, bool> predicate)
        {
            var start = _position;
            while (!IsAtEnd && predicate(Current))
            {
                _position++;
            }

            return _text.Substring(start, _position - start);
        }

        private void SkipWhiteSpace()
        {
            while (!IsAtEnd && char.IsWhiteSpace(Current))
            {
                _position++;
            }
        }

        private void AddArgument(string name, int position)
        {
            foreach (var argument in _arguments)
            {
                if (string.Equals(argument.Name, name, StringComparison.Ordinal))
                {
                    return;
                }
            }

            _arguments.Add(new IcuArgumentReference(name, position));
        }

        private T? Fail<T>(int position, string reason)
            where T : class
        {
            Error ??= new IcuParseError(position, reason);
            return null;
        }

        private IcuMessage? Fail(int position, string reason) => Fail<IcuMessage>(position, reason);

        private static PluralCategory? CategoryOf(string keyword) => keyword switch
        {
            "zero" => PluralCategory.Zero,
            "one" => PluralCategory.One,
            "two" => PluralCategory.Two,
            "few" => PluralCategory.Few,
            "many" => PluralCategory.Many,
            "other" => PluralCategory.Other,
            _ => null,
        };

        private static bool IsAsciiDigit(char character) => character is >= '0' and <= '9';

        private static bool IsNameCharacter(char character) => char.IsLetterOrDigit(character) || character == '_';

    }
}
