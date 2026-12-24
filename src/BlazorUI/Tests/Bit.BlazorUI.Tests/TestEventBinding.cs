using AngleSharp.Dom;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// Which events an element is heard for. An element a component binds nothing on sends nothing to .NET, which bUnit
/// reports as an exception where a browser does nothing at all: a test of an event that must do nothing says so with
/// <see cref="AssertDoesNotHear"/> rather than by raising it.
/// </summary>
internal static class TestEventBinding
{
    /// <summary>Whether a handler is bound on the element for the event (<c>onclick</c>).</summary>
    public static bool Hears(this IElement element, string eventName) => element.HasAttribute($"blazor:{eventName}");

    /// <summary>Asserts that no handler is bound on the element for any of the events.</summary>
    public static void AssertDoesNotHear(this IElement element, params string[] eventNames)
    {
        foreach (var eventName in eventNames)
        {
            Assert.IsFalse(element.Hears(eventName), $"<{element.LocalName} class=\"{element.ClassName}\"> has a handler bound for {eventName}.");
        }
    }
}
