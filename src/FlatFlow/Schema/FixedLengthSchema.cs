namespace FlatFlow;

public sealed class FixedLengthSchema
{
    private FixedLengthSchema(IReadOnlyList<FieldDescriptor> fields, int recordWidth)
    {
        Fields = fields;
        RecordWidth = recordWidth;
    }

    public IReadOnlyList<FieldDescriptor> Fields { get; }
    public int RecordWidth { get; }

    public static FixedLengthSchemaBuilder Define() => new();

    internal static FixedLengthSchema FromBuilder(List<FieldDescriptor> fields, int recordWidth) =>
        new(fields.AsReadOnly(), recordWidth);
}

public sealed class FixedLengthSchemaBuilder
{
    private readonly List<FieldDescriptorDraft> _drafts = new();

    public FixedLengthSchemaBuilder AddField<T>(string name,
        Action<FixedLengthFieldOptions>? configure = null)
    {
        var opts = new FixedLengthFieldOptions();
        configure?.Invoke(opts);
        _drafts.Add(new FieldDescriptorDraft(name, typeof(T), IsIgnored: false, opts));
        return this;
    }

    /// <summary>Used by <see cref="AttributeSchemaBuilder"/>.</summary>
    internal FixedLengthSchemaBuilder AddField(
        Type fieldType, string name, int width, Alignment align, char padding, object? converter)
    {
        var opts = new FixedLengthFieldOptions();
        opts.Width(width);
        if (align == Alignment.Right) opts.AlignRight(); else opts.AlignLeft();
        opts.Pad(padding);
        if (converter is not null) opts.UseConverterUntyped(converter);
        _drafts.Add(new FieldDescriptorDraft(name, fieldType, IsIgnored: false, opts));
        return this;
    }

    public FixedLengthSchemaBuilder AddIgnoredField(int width)
    {
        var opts = new FixedLengthFieldOptions();
        opts.Width(width);
        _drafts.Add(new FieldDescriptorDraft($"__ignored_{_drafts.Count}", typeof(string),
            IsIgnored: true, opts));
        return this;
    }

    public FixedLengthSchema Build()
    {
        Validate();

        var fields = new List<FieldDescriptor>(_drafts.Count);
        int offset = 0;
        int index = 0;
        foreach (var d in _drafts)
        {
            fields.Add(new FieldDescriptor(
                index: index++,
                name: d.Name,
                fieldType: d.FieldType,
                isIgnored: d.IsIgnored,
                converter: d.Options.Converter,
                width: d.Options.FieldWidth,
                offset: offset,
                alignment: d.Options.FieldAlignment,
                paddingChar: d.Options.PaddingCharacter));
            offset += d.Options.FieldWidth;
        }

        return FixedLengthSchema.FromBuilder(fields, offset);
    }

    private void Validate()
    {
        foreach (var d in _drafts)
        {
            if (d.Options.FieldWidth <= 0)
                throw new FlatFlowException(
                    $"Field '{d.Name}' has invalid width {d.Options.FieldWidth}. Width must be > 0.");
        }
    }

    private record FieldDescriptorDraft(
        string Name, Type FieldType, bool IsIgnored, FixedLengthFieldOptions Options);
}

public sealed class FixedLengthFieldOptions
{
    internal int FieldWidth { get; private set; }
    internal Alignment FieldAlignment { get; private set; } = Alignment.Left;
    internal char PaddingCharacter { get; private set; } = ' ';
    internal object? Converter { get; private set; }

    public FixedLengthFieldOptions Width(int width) { FieldWidth = width; return this; }
    public FixedLengthFieldOptions AlignLeft() { FieldAlignment = Alignment.Left; return this; }
    public FixedLengthFieldOptions AlignRight() { FieldAlignment = Alignment.Right; return this; }
    public FixedLengthFieldOptions Pad(char c) { PaddingCharacter = c; return this; }

    public FixedLengthFieldOptions UseConverter<T>(ITypeConverter<T> converter)
    {
        Converter = converter;
        return this;
    }

    internal FixedLengthFieldOptions UseConverterUntyped(object converter)
    {
        Converter = converter;
        return this;
    }
}
