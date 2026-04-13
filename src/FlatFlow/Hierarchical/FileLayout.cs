using System.Reflection;
using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

public static class FileLayout
{
    public static FileLayoutBuilder Define() => new();
}

public sealed class FileLayoutBuilder
{
    private readonly List<ILayoutNode> _nodes = new();

    public FileLayoutBuilder Record<T>(Action<RecordNodeBuilder<T>> configure) where T : new()
    {
        var builder = new RecordNodeBuilder<T>();
        configure(builder);
        _nodes.Add(builder.Build());
        return this;
    }

    public FileLayoutBuilder Group(Action<GroupBuilder> configure)
    {
        var builder = new GroupBuilder();
        configure(builder);
        _nodes.Add(builder.Build());
        return this;
    }

    public FileLayoutDefinition Build() => new(_nodes.AsReadOnly());
}

/// <summary>Builder for a single record type node in a <see cref="FileLayoutDefinition"/>.</summary>
public sealed class RecordNodeBuilder<T> where T : new()
{
    private bool _required;
    private bool _many;
    private LineIdentifier? _identifier;

    public RecordNodeBuilder<T> Required()  { _required = true;  return this; }
    public RecordNodeBuilder<T> Optional()  { _required = false; return this; }
    public RecordNodeBuilder<T> Many()      { _many = true;      return this; }

    public RecordNodeBuilder<T> IdentifiedBy(LineIdentifier predicate)
    {
        _identifier = predicate;
        return this;
    }

    internal RecordLayoutNode<T> Build()
    {
        if (_identifier is null)
            throw new FlatFlowException(
                $"Record type '{typeof(T).Name}' must have an identification predicate. " +
                $"Call .IdentifiedBy(line => ...) on the record node.");

        var cardinality = new Cardinality { IsRequired = _required, AllowMany = _many };

        var type = typeof(T);
        object schema;
        CompiledMapper<T> mapper;

        if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
        {
            var s = AttributeSchemaBuilder.BuildDelimited<T>();
            schema = s;
            mapper = ReflectionMapperBuilder.Build<T>(s);
        }
        else if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
        {
            var s = AttributeSchemaBuilder.BuildFixedLength<T>();
            schema = s;
            mapper = ReflectionMapperBuilder.Build<T>(s);
        }
        else
        {
            throw new FlatFlowException(
                $"Record type '{type.Name}' has neither [DelimitedRecordAttribute] nor " +
                $"[FixedLengthRecordAttribute]. Annotate the class with a record attribute.");
        }

        return new RecordLayoutNode<T>(cardinality, _identifier, schema, mapper);
    }
}

/// <summary>Builder for a group node in a <see cref="FileLayoutDefinition"/>.</summary>
public sealed class GroupBuilder
{
    private bool _required;
    private bool _many;
    private readonly List<ILayoutNode> _children = new();

    public GroupBuilder Required()  { _required = true;  return this; }
    public GroupBuilder Optional()  { _required = false; return this; }
    public GroupBuilder Many()      { _many = true;      return this; }

    public GroupBuilder Record<T>(Action<RecordNodeBuilder<T>> configure) where T : new()
    {
        var builder = new RecordNodeBuilder<T>();
        configure(builder);
        _children.Add(builder.Build());
        return this;
    }

    internal GroupLayoutNode Build()
    {
        var cardinality = new Cardinality { IsRequired = _required, AllowMany = _many };
        return new GroupLayoutNode(cardinality, _children.AsReadOnly());
    }
}
