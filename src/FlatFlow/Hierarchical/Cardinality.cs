namespace FlatFlow.Hierarchical;

public readonly struct Cardinality
{
    public bool IsRequired { get; init; }
    public bool AllowMany  { get; init; }

    public static readonly Cardinality OptionalSingle  = new() { IsRequired = false, AllowMany = false };
    public static readonly Cardinality RequiredSingle  = new() { IsRequired = true,  AllowMany = false };
    public static readonly Cardinality OptionalMany    = new() { IsRequired = false, AllowMany = true  };
    public static readonly Cardinality RequiredMany    = new() { IsRequired = true,  AllowMany = true  };
}
