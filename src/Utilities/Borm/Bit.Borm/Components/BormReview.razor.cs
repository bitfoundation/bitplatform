using Microsoft.AspNetCore.Components;

namespace Bit.Borm;

public partial class BormReview
{
    /// <summary>The form whose answers are shown.</summary>
    [Parameter, EditorRequired] public BormState State { get; set; } = default!;

    /// <summary>A step to leave out — the one the review itself sits on.</summary>
    [Parameter] public BormStep? ExcludeStep { get; set; }

    /// <summary>Offer a "Change" button per step, taking the user back to it (default true).</summary>
    [Parameter] public bool AllowEdit { get; set; } = true;

    /// <summary>The heading level of each step's title, 1-6 (default 3).</summary>
    [Parameter] public int HeadingLevel { get; set; } = 3;

    /// <summary>
    /// Runs when the user asks to change a step, with its index. Inside a <see cref="BormView"/> the
    /// view moves to it (and focus with it) by itself; set this to do something else.
    /// </summary>
    [Parameter] public EventCallback<int> OnEdit { get; set; }
}
