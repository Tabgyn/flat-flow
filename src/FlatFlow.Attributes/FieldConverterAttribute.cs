namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class FieldConverterAttribute : Attribute
{
    /// <param name="converterType">
    /// Must implement <c>ITypeConverter&lt;T&gt;</c> where T matches the property type.
    /// Must have a public parameterless constructor.
    /// </param>
    public FieldConverterAttribute(Type converterType)
    {
        ConverterType = converterType;
    }

    public Type ConverterType { get; }
}
