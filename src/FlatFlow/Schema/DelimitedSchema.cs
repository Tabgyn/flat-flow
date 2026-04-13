namespace FlatFlow;

public sealed class DelimitedSchema
{
    private DelimitedSchema(
        char delimiter,
        char quoteChar,
        bool hasHeader,
        bool trimWhitespace,
        string? commentPrefix,
        IReadOnlyList<FieldDescriptor> fields)
    {
        Delimiter = delimiter;
        QuoteChar = quoteChar;
        HasHeader = hasHeader;
        TrimWhitespace = trimWhitespace;
        CommentPrefix = commentPrefix;
        Fields = fields;
    }

    public char Delimiter { get; }
    public char QuoteChar { get; }
    public bool HasHeader { get; }
    public bool TrimWhitespace { get; }
    public string? CommentPrefix { get; }
    public IReadOnlyList<FieldDescriptor> Fields { get; }

    public static DelimitedSchemaBuilder Define(Action<DelimitedSchemaOptions> configure)
    {
        var opts = new DelimitedSchemaOptions();
        configure(opts);
        return new DelimitedSchemaBuilder(opts);
    }

    internal static DelimitedSchema FromBuilder(DelimitedSchemaBuilder builder,
        List<FieldDescriptor> fields)
    {
        return new DelimitedSchema(
            builder.Options.DelimiterChar,
            builder.Options.QuoteChar,
            builder.Options.HasHeaderRow,
            builder.Options.TrimWhitespace,
            builder.Options.CommentPrefix,
            fields.AsReadOnly());
    }
}

public sealed class DelimitedSchemaOptions
{
    internal char DelimiterChar { get; private set; } = ',';
    internal char QuoteChar { get; private set; } = '"';
    internal bool HasHeaderRow { get; private set; }
    internal bool TrimWhitespace { get; private set; } = true;
    internal string? CommentPrefix { get; private set; }

    public DelimitedSchemaOptions Delimiter(char c) { DelimiterChar = c; return this; }
    public DelimitedSchemaOptions Quote(char c) { QuoteChar = c; return this; }
    public DelimitedSchemaOptions HasHeader() { HasHeaderRow = true; return this; }
    public DelimitedSchemaOptions NoTrimming() { TrimWhitespace = false; return this; }
    public DelimitedSchemaOptions Comment(string prefix) { CommentPrefix = prefix; return this; }
}

public sealed class DelimitedSchemaBuilder
{
    internal DelimitedSchemaOptions Options { get; }
    private readonly List<FieldDescriptor> _fields = new();
    private int _nextIndex;

    internal DelimitedSchemaBuilder(DelimitedSchemaOptions opts) => Options = opts;

    public DelimitedSchemaBuilder AddField<T>(string name,
        Action<DelimitedFieldOptions>? configure = null)
    {
        var fieldOpts = new DelimitedFieldOptions();
        configure?.Invoke(fieldOpts);
        _fields.Add(new FieldDescriptor(
            index: _nextIndex++,
            name: name,
            fieldType: typeof(T),
            isIgnored: false,
            converter: fieldOpts.Converter));
        return this;
    }

    /// <summary>Used by <see cref="AttributeSchemaBuilder"/> — field type resolved at runtime.</summary>
    internal DelimitedSchemaBuilder AddField(Type fieldType, string name, object? converter)
    {
        _fields.Add(new FieldDescriptor(
            index: _nextIndex++,
            name: name,
            fieldType: fieldType,
            isIgnored: false,
            converter: converter));
        return this;
    }

    public DelimitedSchemaBuilder AddIgnoredField()
    {
        _fields.Add(new FieldDescriptor(
            index: _nextIndex++,
            name: $"__ignored_{_nextIndex}",
            fieldType: typeof(string),
            isIgnored: true,
            converter: null));
        return this;
    }

    public DelimitedSchema Build()
    {
        Validate();
        return DelimitedSchema.FromBuilder(this, _fields);
    }

    private void Validate()
    {
        var names = _fields.Where(f => !f.IsIgnored).Select(f => f.Name).ToList();
        var duplicates = names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
            throw new FlatFlowException(
                $"Schema has duplicate field names: {string.Join(", ", duplicates)}.");
    }
}

public sealed class DelimitedFieldOptions
{
    internal object? Converter { get; private set; }

    public DelimitedFieldOptions UseConverter<T>(ITypeConverter<T> converter)
    {
        Converter = converter;
        return this;
    }
}
