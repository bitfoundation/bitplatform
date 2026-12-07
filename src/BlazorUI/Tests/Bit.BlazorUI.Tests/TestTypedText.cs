using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// Whether a box takes its text from the keys typed into it. On Blazor Server every key is a round trip, and a box
/// whose value the component writes itself (<c>value="@text" @oninput</c>) gets the text of each render written back
/// over the keys typed since: typed fast over a slow link, characters vanish. A binding marks the value as the
/// browser's: its <c>oninput</c> handler carries the attribute it updates, and the renderer takes the browser's value
/// from each event rather than writing its own over it. bUnit has no browser and sends no browser value with its events,
/// so nothing is typed here: the flag on the render tree is what a test can check. The typing itself is tested in the
/// E2E suite, fast and over a slowed down connection (E2ETestBase.TypeFastAsync).
/// </summary>
internal static class TestTypedText
{
#pragma warning disable BL0006 // the render tree is the only place the flag the renderer acts on is visible
    private static readonly MethodInfo GetCurrentRenderTreeFrames =
        typeof(Renderer).GetMethod("GetCurrentRenderTreeFrames", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, [typeof(int)])!;

    /// <summary>
    /// Asserts that every element with the class <paramref name="cssClass"/> the component renders, through the
    /// components inside it as well, is bound to its value on oninput.
    /// </summary>
    public static void AssertBoundToTheBrowsersText(this IRenderedComponent<IComponent> component, BunitRenderer renderer, string cssClass)
    {
        var handlers = new List<RenderTreeFrame>();

        foreach (var componentId in component.FindComponents<IComponent>().Select(c => c.ComponentId).Prepend(component.ComponentId))
        {
            var frames = (ArrayRange<RenderTreeFrame>)GetCurrentRenderTreeFrames.Invoke(renderer, [componentId])!;

            for (var i = 0; i < frames.Count; i++)
            {
                if (frames.Array[i].FrameType != RenderTreeFrameType.Element) continue;

                var attributes = frames.Array.Skip(i + 1).Take(frames.Count - i - 1)
                                       .TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                                       .ToArray();

                var classes = attributes.FirstOrDefault(a => a.AttributeName == "class").AttributeValue as string;
                if (classes is null || classes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(cssClass) is false) continue;

                handlers.Add(attributes.Single(a => a.AttributeName == "oninput"));
            }
        }

        Assert.AreNotEqual(0, handlers.Count, $"No .{cssClass} is rendered.");

        foreach (var handler in handlers)
        {
            Assert.AreEqual("value", handler.AttributeEventUpdatesAttributeName, $".{cssClass} writes its own text over what is typed into it.");
        }
    }
#pragma warning restore BL0006
}
