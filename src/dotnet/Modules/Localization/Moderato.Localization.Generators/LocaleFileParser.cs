using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Generators;

// No JSON library: generators carry no runtime dependencies, and errors need the position of each character.
internal static class LocaleFileParser
{
    private const int MaxDepth = 64;

    public static string? LanguageOf(string path)
    {
        var fileStart = path.LastIndexOfAny(['/', '\\']) + 1;
        var fileName = path.Substring(fileStart);
        if (fileStart < 2 || !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var directoryStart = path.LastIndexOfAny(['/', '\\'], fileStart - 2) + 1;
        var directory = path.Substring(directoryStart, fileStart - 1 - directoryStart);
        var language = fileName.Substring(0, fileName.Length - ".json".Length);
        return string.Equals(directory, "locales", StringComparison.OrdinalIgnoreCase) && IsLanguageTag(language)
            ? language
            : null;
    }

    public static LocaleFileModel Parse(AdditionalText file, string language, CancellationToken cancellationToken)
    {
        var text = file.GetText(cancellationToken);
        if (text is null)
        {
            var nowhere = new LocationInfo(file.Path, default, default);
            return new LocaleFileModel(
                file.Path,
                language,
                EquatableArray<LocaleEntry>.Empty,
                new EquatableArray<DiagnosticInfo>(
                    [DiagnosticInfo.Create(LocalizationDiagnostics.InvalidFile, nowhere, "the file cannot be read")]));
        }

        var reader = new Reader(file.Path, text, language);
        reader.ReadFile();
        return new LocaleFileModel(
            file.Path,
            language,
            new EquatableArray<LocaleEntry>(reader.Entries),
            new EquatableArray<DiagnosticInfo>(reader.Diagnostics));
    }

    private static bool IsLanguageTag(string value)
    {
        var parts = value.Split('-');
        return parts[0].Length is >= 2 and <= 8 && parts[0].All(IsAsciiLetter) &&
            parts.Skip(1).All(
                part => part.Length is >= 1 and <= 8 && part.All(
                    character => IsAsciiLetter(character) || character is >= '0' and <= '9'));
    }

    private static bool IsAsciiLetter(char character) => character is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private sealed class Reader(
        string path,
        SourceText text,
        string language
    )
    {
        private readonly string _json = text.ToString();
        private readonly StringBuilder _builder = new();
        private int _position;

        public List<LocaleEntry> Entries { get; } = [];

        public List<DiagnosticInfo> Diagnostics { get; } = [];

        private bool IsAtEnd => _position >= _json.Length;

        private char Current => _json[_position];

        public void ReadFile()
        {
            SkipTrivia();
            if (IsAtEnd || Current != '{')
            {
                Fail("expected '{' at the start (a flat object: \"area.code\": \"text\")");
                return;
            }

            _position++;
            while (true)
            {
                SkipTrivia();
                if (IsAtEnd)
                {
                    Fail("unexpected end; expected '}'");
                    return;
                }

                if (Current == '}')
                {
                    _position++;
                    break;
                }

                if (!ReadMember())
                {
                    return;
                }

                SkipTrivia();
                if (!IsAtEnd && Current == ',')
                {
                    _position++;
                }
                else if (IsAtEnd || Current != '}')
                {
                    Fail("expected ',' or '}'");
                    return;
                }
            }

            SkipTrivia();
            if (!IsAtEnd)
            {
                Fail("unexpected text after the closing '}'");
            }
        }

        private bool ReadMember()
        {
            if (Current != '"')
            {
                Fail("expected a key in double quotes");
                return false;
            }

            var keyStart = _position;
            if (ReadString() is not { } key)
            {
                return false;
            }

            var keyLocation = LocationInfo.In(path, text, TextSpan.FromBounds(keyStart, _position));
            SkipTrivia();
            if (IsAtEnd || Current != ':')
            {
                Fail("expected ':' after the key");
                return false;
            }

            _position++;
            SkipTrivia();
            if (key.Value.Length > 0 && key.Value[0] == '@')
            {
                return SkipValue(0);
            }

            if (IsAtEnd || Current != '"')
            {
                Diagnostics.Add(DiagnosticInfo.Create(
                    LocalizationDiagnostics.InvalidFile,
                    Here(),
                    $"the value of '{key.Value}' is not a string (keys are flat: \"area.code\": \"text\")"));
                return SkipValue(0);
            }

            if (ReadString() is not { } value)
            {
                return false;
            }

            Entries.Add(Entry(key.Value, keyLocation, value));
            return true;
        }

        private LocaleEntry Entry(string key, LocationInfo keyLocation, JsonString value)
        {
            var parsed = IcuParser.Parse(value.Value);
            if (parsed.Error is { } error)
            {
                Diagnostics.Add(DiagnosticInfo.Create(
                    LocalizationDiagnostics.InvalidMessage,
                    LocationInfo.In(path, text, new TextSpan(value.RawIndex(error.Position), 0)),
                    key,
                    language,
                    error.Position.ToString(CultureInfo.InvariantCulture),
                    error.Reason));
                return new LocaleEntry(
                    key,
                    value.Value,
                    keyLocation,
                    EquatableArray<PlaceholderInfo>.Empty,
                    IsValid: false);
            }

            var placeholders = parsed.Message!.Arguments.Select(argument => new PlaceholderInfo(
                argument.Name,
                LocationInfo.In(
                    path,
                    text,
                    TextSpan.FromBounds(
                        value.RawIndex(argument.Position),
                        value.RawIndex(argument.Position + argument.Name.Length))),
                argument.Type));
            foreach (var position in parsed.Message.PoundsInSelect)
            {
                Diagnostics.Add(DiagnosticInfo.Create(
                    LocalizationDiagnostics.PoundInSelect,
                    LocationInfo.In(
                        path,
                        text,
                        TextSpan.FromBounds(value.RawIndex(position), value.RawIndex(position + 1))),
                    key,
                    language));
            }

            return new LocaleEntry(
                key,
                value.Value,
                keyLocation,
                new EquatableArray<PlaceholderInfo>(placeholders),
                IsValid: true);
        }

        private JsonString? ReadString()
        {
            _position++;
            var contentStart = _position;
            _ = _builder.Clear();
            List<int>? map = null;
            while (!IsAtEnd && Current != '"')
            {
                var character = Current;
                if (character < ' ')
                {
                    Fail("control character in a string; use \\n or \\t");
                    return null;
                }

                var rawIndex = _position;
                if (character != '\\')
                {
                    map?.Add(rawIndex);
                    _ = _builder.Append(character);
                    _position++;
                    continue;
                }

                if (map is null)
                {
                    map = new List<int>(_builder.Length + 16);
                    for (var index = 0; index < _builder.Length; index++)
                    {
                        map.Add(contentStart + index);
                    }
                }

                if (ReadEscape() is not { } decoded)
                {
                    return null;
                }

                map.Add(rawIndex);
                _ = _builder.Append(decoded);
            }

            if (IsAtEnd)
            {
                Fail("unterminated string");
                return null;
            }

            map?.Add(_position);
            _position++;
            return new JsonString(_builder.ToString(), contentStart, map);
        }

        private char? ReadEscape()
        {
            _position++;
            if (IsAtEnd)
            {
                Fail("unterminated escape");
                return null;
            }

            var escape = Current;
            _position++;
            switch (escape)
            {
                case '"' or '\\' or '/':
                    return escape;
                case 'b':
                    return '\b';
                case 'f':
                    return '\f';
                case 'n':
                    return '\n';
                case 'r':
                    return '\r';
                case 't':
                    return '\t';
                case 'u' when _position + 4 <= _json.Length &&
                    int.TryParse(
                        _json.Substring(_position, 4),
                        NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture,
                        out var code):
                    _position += 4;
                    return (char)code;
                default:
                    _position -= 2;
                    Fail("invalid escape sequence");
                    return null;
            }
        }

        private bool SkipValue(int depth)
        {
            if (depth > MaxDepth)
            {
                Fail("nested too deep");
                return false;
            }

            if (IsAtEnd)
            {
                Fail("expected a value");
                return false;
            }

            switch (Current)
            {
                case '"':
                    return ReadString() is not null;
                case '{':
                    return SkipContainer('}', depth, isObject: true);
                case '[':
                    return SkipContainer(']', depth, isObject: false);
                default:
                    var start = _position;
                    while (!IsAtEnd && (char.IsLetterOrDigit(Current) || Current is '-' or '+' or '.'))
                    {
                        _position++;
                    }

                    var literal = _json.Substring(start, _position - start);
                    if (literal is "true" or "false" or "null" ||
                        double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    {
                        return true;
                    }

                    _position = start;
                    Fail("expected a value");
                    return false;
            }
        }

        private bool SkipContainer(char close, int depth, bool isObject)
        {
            _position++;
            while (true)
            {
                SkipTrivia();
                if (IsAtEnd)
                {
                    Fail($"unexpected end; expected '{close}'");
                    return false;
                }

                if (Current == close)
                {
                    _position++;
                    return true;
                }

                if (isObject)
                {
                    if (Current != '"' || ReadString() is null)
                    {
                        Fail("expected a key in double quotes");
                        return false;
                    }

                    SkipTrivia();
                    if (IsAtEnd || Current != ':')
                    {
                        Fail("expected ':'");
                        return false;
                    }

                    _position++;
                    SkipTrivia();
                }

                if (!SkipValue(depth + 1))
                {
                    return false;
                }

                SkipTrivia();
                if (!IsAtEnd && Current == ',')
                {
                    _position++;
                }
                else if (IsAtEnd || Current != close)
                {
                    Fail($"expected ',' or '{close}'");
                    return false;
                }
            }
        }

        private void SkipTrivia()
        {
            while (!IsAtEnd)
            {
                if (char.IsWhiteSpace(Current))
                {
                    _position++;
                }
                else if (Current == '/' && _position + 1 < _json.Length && _json[_position + 1] == '/')
                {
                    var end = _json.IndexOf('\n', _position);
                    _position = end < 0 ? _json.Length : end;
                }
                else if (Current == '/' && _position + 1 < _json.Length && _json[_position + 1] == '*')
                {
                    var end = _json.IndexOf("*/", _position + 2, StringComparison.Ordinal);
                    _position = end < 0 ? _json.Length : end + 2;
                }
                else
                {
                    return;
                }
            }
        }

        private LocationInfo Here() =>
            LocationInfo.In(path, text, new TextSpan(Math.Min(_position, _json.Length), IsAtEnd ? 0 : 1));

        private void Fail(string reason) =>
            Diagnostics.Add(DiagnosticInfo.Create(LocalizationDiagnostics.InvalidFile, Here(), reason));
    }

    private sealed class JsonString(
        string value,
        int contentStart,
        List<int>? map
    )
    {
        public string Value { get; } = value;

        public int RawIndex(int index) => map is null ? contentStart + index : map[Math.Min(index, map.Count - 1)];
    }
}
