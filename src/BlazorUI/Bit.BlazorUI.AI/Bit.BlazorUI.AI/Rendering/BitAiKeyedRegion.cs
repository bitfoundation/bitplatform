using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// Renders its content unchanged, adding no element of its own.
/// </summary>
/// <remarks>
/// It exists to carry a <c>@key</c> around content the library does not own, such as an
/// application's message template. A key needs an element or a component to sit on; this provides
/// the component without adding a wrapper element that would disturb the flex layout and gaps of the
/// list the content sits in.
/// <br />
/// Its content is a new delegate on every render of the list, so it is never compared. The region draws again only
/// when what the content is drawn from changed: the item it is handed (a message of a list, some rows of a table), the
/// version of that item, whether it is the newest one, or the owner's <see cref="Epoch"/> - which a message list moves
/// on every render that is not one a token asked for, since an application's template may read state of the page as
/// well as the message, and a data table whenever its columns or the classes of its rows change (see
/// <see cref="BitAiRowRegions"/>).
/// </remarks>
internal sealed class BitAiKeyedRegion : ComponentBase
{
    private Drawn? _drawn;



    /// <summary>The content to render.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Moves whenever everything the owner draws is to be drawn again.</summary>
    [Parameter]
    public int Epoch { get; set; }

    /// <summary>The item the content is drawn for, compared by reference.</summary>
    [Parameter]
    public object? Item { get; set; }

    /// <summary>Whether the item is the newest one of the owner.</summary>
    [Parameter]
    public bool Latest { get; set; }

    /// <summary>The version of <see cref="Item"/> the content is drawn at.</summary>
    [Parameter]
    public int Version { get; set; }



    /// <inheritdoc />
    // Unwrapped first, so the comparison is the typed one rather than Equals(object), which boxes the nullable.
    protected override bool ShouldRender() => _drawn is not { } drawn || Current().Equals(drawn) is false;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = Current();

        builder.AddContent(0, ChildContent);
    }

    private Drawn Current() => new(Item, Version, Latest, Epoch);



    private readonly struct Drawn(object? item, int version, bool latest, int epoch) : IEquatable<Drawn>
    {
        private readonly object? _item = item;
        private readonly int _version = version;
        private readonly bool _latest = latest;
        private readonly int _epoch = epoch;

        public bool Equals(Drawn other) =>
            ReferenceEquals(_item, other._item) && _version == other._version && _latest == other._latest && _epoch == other._epoch;

        public override bool Equals(object? obj) => obj is Drawn other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(_item), _version, _latest, _epoch);
    }
}
