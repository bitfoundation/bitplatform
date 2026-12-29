using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bit.Bsync;

/// <summary>
/// Maps an Entity Framework Core entity set to a sync collection (D9). The entity's primary key (one property: string,
/// <see cref="Guid"/> written in <see cref="GuidFormat"/>, or a number) is the document id. Members are copied by name
/// and type between the document and the entity's mapped properties as the EF model describes them, except the envelope
/// (<c>Id</c>, <c>UpdatedAt</c>, <c>Deleted</c>), the key, values the database generates on updates and concurrency tokens
/// (which are read but never written) and <see cref="IgnoredMembers"/>; <see cref="ToDocument"/> and <see cref="Apply"/>
/// replace that copy where the shapes differ. A value the database generates only on insert is generated when the document
/// leaves it at its default, and written like any other afterwards. A deleted document removes the row.
/// </summary>
/// <typeparam name="TDocument">The synchronized document type.</typeparam>
/// <typeparam name="TEntity">The EF entity type.</typeparam>
public sealed class BsyncEntitySet<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity>
    where TDocument : class, IBsyncEntity, new()
    where TEntity : class, new()
{
    private readonly Lock _gate = new();
    private Mapping? _mapping;

    /// <summary>
    /// The scope a row belongs to (for example its tenant column): exactly the string the endpoints' <c>ResolveScope</c>
    /// gives, compared ordinally. A navigation it reads must be auto-included (<c>AutoInclude</c>) or lazily loaded.
    /// </summary>
    public required Func<TEntity, string> ScopeOf { get; init; }

    /// <summary>
    /// Sets the scope of a row that a replica writes (for example its tenant column). Called with the caller's scope for a new
    /// row, before the document is copied, and again for a new or changed row when the document changed what
    /// <see cref="ScopeOf"/> gives for the row's own columns, so a document cannot choose the scope. It may run more than once
    /// for a row: set the scope and nothing else. Default: none. A write that leaves the row in another scope than the
    /// caller's is refused as <c>forbidden</c>, unless the application's <c>DbContext</c> sets the scope while saving.
    /// </summary>
    public Action<TEntity, string>? AssignScope { get; init; }

    /// <summary>
    /// Builds the document of a row. Default: same-named members, as mapped by the EF model. A replicated write is published
    /// with the saved row's values by the default copy only; with this set, it is published as the replica sent it.
    /// </summary>
    public Func<TEntity, TDocument>? ToDocument { get; init; }

    /// <summary>Writes a document into a row. Default: same-named members, except the key, values generated on updates and concurrency tokens.</summary>
    public Action<TDocument, TEntity>? Apply { get; init; }

    /// <summary>
    /// How a <see cref="Guid"/> key is written as a document id: <c>"N"</c> (32 hexadecimal digits, the default, as every
    /// earlier version wrote it) or <c>"D"</c> (with hyphens, as <see cref="Guid.ToString()"/> and most .NET code write it).
    /// Either form is accepted when a replica writes; choose once per collection, because changing it gives existing rows
    /// new document ids. Use <see cref="BsyncIds.NewGuid"/> to create time-ordered ids in the same form on clients.
    /// </summary>
    public string GuidFormat
    {
        get;
        init => field = value is "N" or "D" ? value : throw new ArgumentException("Use \"N\" or \"D\".", nameof(value));
    } = "N";

    /// <summary>
    /// Entity members the default copy leaves alone in both directions, for values the application maintains itself
    /// (a tenant column set by its <c>DbContext</c>, audit stamps). Concurrency tokens and values the database generates on
    /// updates are already never written.
    /// </summary>
    public IReadOnlySet<string> IgnoredMembers { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The document of <paramref name="entity"/>, as published.</summary>
    public TDocument Document(DbContext context, TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(entity);
        var mapping = Map(context.Model);
        var document = ToDocument?.Invoke(entity) ?? mapping.ToDocument(entity);
        document.Id = mapping.IdOf(entity);
        return document;
    }

    internal Mapping Map(IModel model)
    {
        lock (_gate)
        {
            return _mapping is { } known && ReferenceEquals(known.Model, model) ? known : _mapping = new Mapping(model, GuidFormat, IgnoredMembers);
        }
    }

    internal void Write(DbContext context, TDocument document, TEntity entity)
    {
        if (Apply is { } apply)
        {
            apply(document, entity);
        }
        else
        {
            Map(context.Model).Apply(document, entity);
        }
    }

    /// <summary>
    /// Gives <paramref name="document"/> the values of the row it was written to, as the application's own publishing would:
    /// the scope column, values the application's context set while saving, generated values and concurrency tokens.
    /// </summary>
    internal void ReadBack(DbContext context, TEntity entity, TDocument document)
    {
        if (ToDocument is null)
        {
            Map(context.Model).Read(entity, document);
        }
    }

    /// <summary>
    /// The row with <paramref name="key"/> as the database has it, whatever the context's query filters hide:
    /// <see cref="ScopeOf"/> decides about it, not they.
    /// </summary>
    internal IQueryable<TEntity> Stored(DbContext context, object key) =>
        context.Set<TEntity>().IgnoreQueryFilters().Where(Map(context.Model).HasKey(key));

    /// <summary>
    /// <see cref="ScopeOf"/> of a copy holding only <paramref name="values"/>, the row's own columns;
    /// <see langword="null"/> when it cannot tell from them (it reads a navigation).
    /// </summary>
    internal string? ScopeOfColumns(PropertyValues values)
    {
        try
        {
            return ScopeOf((TEntity)values.ToObject());
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The EF model of the entity, read once per model.</summary>
    internal sealed class Mapping
    {
        private static readonly HashSet<string> EnvelopeMembers = new(StringComparer.Ordinal) { nameof(IBsyncEntity.Id), nameof(IBsyncEntity.UpdatedAt), nameof(IBsyncEntity.Deleted) };
        private readonly PropertyInfo _key;
        private readonly (PropertyInfo Document, PropertyInfo Entity, bool Writable)[] _members;

        private readonly string _guidFormat;

        public Mapping(IModel model, string guidFormat, IReadOnlySet<string> ignored)
        {
            Model = model;
            _guidFormat = guidFormat;
            var type = model.FindEntityType(typeof(TEntity)) ?? throw new InvalidOperationException($"{typeof(TEntity).Name} is not an entity of this DbContext.");
            var key = type.FindPrimaryKey() is { Properties: [{ PropertyInfo: { } keyInfo }] } ? keyInfo
                : throw new InvalidOperationException($"{typeof(TEntity).Name} needs a primary key of one mapped property to be a sync collection.");
            _key = key;
            var documentMembers = typeof(TDocument).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && !EnvelopeMembers.Contains(p.Name) && !ignored.Contains(p.Name))
                .ToDictionary(p => p.Name, StringComparer.Ordinal);
            _members = [.. type.GetProperties()
                .Where(p => p.PropertyInfo is { CanRead: true, CanWrite: true } && !p.IsPrimaryKey() && documentMembers.TryGetValue(p.Name, out var member) && member.PropertyType == p.ClrType)
                .Select(p => (documentMembers[p.Name], p.PropertyInfo!, p.ValueGenerated is ValueGenerated.Never or ValueGenerated.OnAdd && !p.IsConcurrencyToken))];
        }

        public IModel Model { get; }

        public string IdOf(TEntity entity) => IdOfKey(_key.GetValue(entity));

        private string IdOfKey(object? key) => key switch
        {
            string text => text,
            Guid guid => guid.ToString(_guidFormat, CultureInfo.InvariantCulture),
            IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
            var other => other?.ToString() ?? throw new InvalidOperationException("The entity has no key."),
        };

        public object KeyOf(string id) =>
            _key.PropertyType == typeof(string) ? id
            : _key.PropertyType == typeof(Guid) ? Guid.Parse(id)
            : Convert.ChangeType(id, _key.PropertyType, CultureInfo.InvariantCulture);

        public void SetKey(TEntity entity, string id) => _key.SetValue(entity, KeyOf(id));

        /// <summary>The key of <paramref name="id"/>, when the key type can hold it and writing the key back gives the same id.</summary>
        public bool TryKeyOf(string id, [NotNullWhen(true)] out object? key)
        {
            try
            {
                key = KeyOf(id);
            }
            catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException)
            {
                key = null;
                return false;
            }

            return string.Equals(IdOfKey(key), id, StringComparison.Ordinal);
        }

        /// <summary>Matches the row with <paramref name="key"/>. The key is a member of an object, so EF Core makes it a parameter.</summary>
        public Expression<Func<TEntity, bool>> HasKey(object key)
        {
            var row = Expression.Parameter(typeof(TEntity), "row");
            var value = Expression.Field(Expression.Constant(new StrongBox<object>(key)), nameof(StrongBox<>.Value));
            return Expression.Lambda<Func<TEntity, bool>>(Expression.Equal(Expression.Property(row, _key), Expression.Convert(value, _key.PropertyType)), row);
        }

        public object KeyOf(TEntity entity) => _key.GetValue(entity) ?? throw new InvalidOperationException("The entity has no key.");

        public TDocument ToDocument(TEntity entity)
        {
            var document = new TDocument();
            Read(entity, document);
            return document;
        }

        public void Read(TEntity entity, TDocument document)
        {
            foreach (var (member, property, _) in _members)
            {
                member.SetValue(document, property.GetValue(entity));
            }
        }

        public void Apply(TDocument document, TEntity entity)
        {
            foreach (var (member, property, writable) in _members)
            {
                if (writable)
                {
                    property.SetValue(entity, member.GetValue(document));
                }
            }
        }
    }
}
