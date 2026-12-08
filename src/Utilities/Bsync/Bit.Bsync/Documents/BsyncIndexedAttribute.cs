
namespace Bit.Bsync;

/// <summary>Generates a local index (<c>BsyncIndex</c>) over this property (D4).</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class BsyncIndexedAttribute : Attribute
{
    /// <summary>Names the index after the property in camel case.</summary>
    public BsyncIndexedAttribute()
    {
    }

    /// <summary>Names the index <paramref name="name"/>.</summary>
    public BsyncIndexedAttribute(string name) => Name = name;

    /// <summary>The index name.</summary>
    public string? Name { get; }

    /// <summary>The index version; raise it when the indexed value's meaning changes.</summary>
    public int Version { get; init; } = 1;
}
