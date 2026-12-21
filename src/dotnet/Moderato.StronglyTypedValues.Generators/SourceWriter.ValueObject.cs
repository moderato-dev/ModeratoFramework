namespace Moderato.StronglyTypedValues.Generators;

/// <summary>The C# of a value object (ADR-0042): every member except the ones the author wrote.</summary>
internal static partial class SourceWriter
{
    private const string Invariant = "global::System.Globalization.CultureInfo.InvariantCulture";
    private const string IsoDate = "\"yyyy-MM-dd\"";

    public static string ValueObject(ValueObjectModel model)
    {
        var self = model.FullyQualifiedName;
        var value = Keyword(model.Kind);
        var members = new List<string> { State(model, value) };
        if (model.Generates("IsDefault"))
        {
            members.Add(IsDefault(model.Kind, value));
        }

        if (model.Generates("Create"))
        {
            members.Add(Create(model, self, value));
        }

        if (model.Generates("TryCreate"))
        {
            members.Add(TryCreate(model, self, value));
        }

        if (model.Generates("From"))
        {
            members.Add($$"""
                /// <summary>Wraps a trusted value without validation: storage, generic code. Input from outside goes through <c>Create</c>.</summary>
                /// <param name="value">The underlying value.</param>
                /// <returns>The value object.</returns>
                {{GeneratedCode}}
                public static {{self}} From({{value}} value) => new(value);
                """);
        }

        if (model.Generates("Parse:string"))
        {
            members.Add(ValueObjectParseString(model, self));
        }

        if (model.Generates("Parse:span"))
        {
            members.Add(ValueObjectParseSpan(model, self));
        }

        if (model.Generates("TryParse:string"))
        {
            members.Add(
                ValueObjectTryParse(
                    model.Kind,
                    self,
                    "string?",
                    "[global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] "));
        }

        if (model.Generates("TryParse:span"))
        {
            members.Add(ValueObjectTryParse(model.Kind, self, "global::System.ReadOnlySpan<char>", string.Empty));
        }

        if (model.Generates("ToString"))
        {
            members.Add($$"""
                /// <summary>Returns the raw value in the invariant culture.</summary>
                /// <returns>The value as text.</returns>
                {{GeneratedCode}}
                public override string ToString() => {{FormatValue(model.Kind)}};
                """);
        }

        if (model.Kind == IdValueKind.String && model.Generates("Equals") && model.Generates("GetHashCode"))
        {
            members.Add($$"""
                /// <summary>Ordinal comparison of <see cref="Value"/>: <c>default</c> equals <c>From("")</c>.</summary>
                /// <param name="other">The other value object.</param>
                /// <returns>Whether both hold the same text.</returns>
                {{GeneratedCode}}
                public bool Equals({{self}} other) => string.Equals(Value, other.Value, global::System.StringComparison.Ordinal);

                /// <inheritdoc/>
                {{GeneratedCode}}
                public override int GetHashCode() => global::System.StringComparer.Ordinal.GetHashCode(Value);
                """);
        }

        var body = string.Join("\n\n", members.Select(member => Indent(member)));
        var attribute = model.GeneratesJsonConverter
            ? $"[global::System.Text.Json.Serialization.JsonConverter(typeof({model.Name}JsonConverter))]\n"
            : string.Empty;
        var converter = model.GeneratesJsonConverter
            ? $$"""


                /// <summary>Reads <see cref="{{self}}"/> from its raw value and validates it (invalid: <c>ValueObjectJsonException</c>). Named by the <c>[JsonConverter]</c> on the type.</summary>
                {{GeneratedCode}}
                {{model.Accessibility}} sealed class {{model.Name}}JsonConverter : global::Moderato.StronglyTypedValues.Json.ValueObjectJsonConverter<{{self}}, {{value}}>
                {
                }
                """
            : string.Empty;
        var source = $"{attribute}readonly partial record struct {model.Name} : "
            + $"global::Moderato.StronglyTypedValues.IValueObject<{self}, {value}>\n{{\n{body}\n}}{converter}";
        return Wrap(model.Namespace, source);
    }

    private static string State(ValueObjectModel model, string value)
    {
        var read = model.Kind == IdValueKind.String ? "_value ?? string.Empty" : "_value";
        return $$"""
            private readonly {{value}} _value;

            {{GeneratedCode}}
            private {{model.Name}}({{value}} value) => _value = value;

            /// <summary>Gets the underlying value: valid when made by <c>Create</c>, <c>TryCreate</c> or parsing; {{(model.Kind == IdValueKind.String ? "empty" : "the type's default")}} for <c>default</c>.</summary>
            {{GeneratedCode}}
            public {{value}} Value => {{read}};
            """;
    }

    private static string IsDefault(IdValueKind kind, string value) => $$"""
        /// <summary>Gets whether this is <c>default</c> (holds {{(kind == IdValueKind.String ? "no text" : "the type's default value")}}): <c>Create</c> never returns it when <c>Validate</c> rejects that value.</summary>
        {{GeneratedCode}}
        public bool IsDefault => {{(kind == IdValueKind.String ? "string.IsNullOrEmpty(_value)" : $"_value.Equals(default({value}))")}};
        """;

    private static string Create(ValueObjectModel model, string self, string value) => $$"""
        /// <summary>Normalizes and validates <paramref name="value"/>: the edge's way in.</summary>
        /// <param name="value">The input.</param>
        /// <returns>The value object, or why the input is not valid.</returns>
        {{GeneratedCode}}
        public static global::Moderato.Results.Result<{{self}}, {{model.ErrorType}}> Create({{value}} value)
        {
        {{Prepare(model)}}    var error = Validate(value);
            if (error is not null)
                return error;

            return new {{self}}(value);
        }
        """;

    private static string TryCreate(ValueObjectModel model, string self, string value) => $$"""
        /// <inheritdoc/>
        {{GeneratedCode}}
        public static bool TryCreate({{value}} value, out {{self}} result, [global::System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out global::Moderato.Results.DomainError? domainError)
        {
        {{Prepare(model)}}    var error = Validate(value);
            result = error is null ? new {{self}}(value) : default;
            domainError = error;
            return error is null;
        }
        """;

    /// <summary>
    /// The null guard for <c>string</c> and the call to the author's <c>Normalize</c>, each on its own line.
    /// </summary>
    private static string Prepare(ValueObjectModel model) =>
        (model.Kind == IdValueKind.String
            ? "    global::System.ArgumentNullException.ThrowIfNull(value);\n"
            : string.Empty)
        + (model.HasNormalize ? "    value = Normalize(value);\n" : string.Empty);

    private static string ValueObjectParseString(ValueObjectModel model, string self)
    {
        var guard = model.Kind == IdValueKind.String
            ? "global::System.ArgumentNullException.ThrowIfNull(s);\n    "
            : string.Empty;
        return $$"""
            /// <inheritdoc/>
            {{GeneratedCode}}
            public static {{self}} Parse(string s, global::System.IFormatProvider? provider)
            {
                {{guard}}return TryParse(s, provider, out var result) ? result : throw new global::System.FormatException("The value is not a valid {{model.Name}}.");
            }
            """;
    }

    private static string ValueObjectParseSpan(ValueObjectModel model, string self) => $$"""
        /// <inheritdoc/>
        {{GeneratedCode}}
        public static {{self}} Parse(global::System.ReadOnlySpan<char> s, global::System.IFormatProvider? provider) =>
            TryParse(s, provider, out var result) ? result : throw new global::System.FormatException("The value is not a valid {{model.Name}}.");
        """;

    /// <summary>
    /// <c>TryParse</c>: the raw value in the invariant culture, then <c>TryCreate</c> (normalizes and validates).
    /// </summary>
    private static string ValueObjectTryParse(IdValueKind kind, string self, string input, string attribute)
    {
        var (condition, raw) = kind switch
        {
            IdValueKind.String when input == "string?" => ("s is not null && ", "s"),
            IdValueKind.String => (string.Empty, "s.ToString()"),
            IdValueKind.Int32 or IdValueKind.Int64 => (
                $"{Keyword(kind)}.TryParse(s, global::System.Globalization.NumberStyles.Integer, {Invariant}, out var "
                + "value) && ",
                "value"),
            IdValueKind.Decimal => (
                "decimal.TryParse(s, global::System.Globalization.NumberStyles.AllowLeadingSign | "
                + $"global::System.Globalization.NumberStyles.AllowDecimalPoint, {Invariant}, out var value) && ",
                "value"),
            IdValueKind.Guid => ("global::System.Guid.TryParse(s, out var value) && ", "value"),
            _ => (
                $"global::System.DateOnly.TryParseExact(s, {IsoDate}, {Invariant}, "
                + "global::System.Globalization.DateTimeStyles.None, out var value) && ",
                "value"),
        };
        return $$"""
            /// <inheritdoc/>
            {{GeneratedCode}}
            public static bool TryParse({{attribute}}{{input}} s, global::System.IFormatProvider? provider, out {{self}} result)
            {
                if ({{condition}}TryCreate({{raw}}, out result, out _))
                    return true;

                result = default;
                return false;
            }
            """;
    }

    private static string FormatValue(IdValueKind kind) => kind switch
    {
        IdValueKind.String => "Value",
        IdValueKind.Guid => $"Value.ToString(\"D\", {Invariant})",
        IdValueKind.DateOnly => $"Value.ToString({IsoDate}, {Invariant})",
        _ => $"Value.ToString({Invariant})",
    };
}
