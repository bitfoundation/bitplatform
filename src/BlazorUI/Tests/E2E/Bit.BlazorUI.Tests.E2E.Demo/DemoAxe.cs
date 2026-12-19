using Deque.AxeCore.Commons;

namespace Bit.BlazorUI.Tests.E2E.Demo;

/// <summary>
/// axe-core - the copy Deque.AxeCore.Commons bundles - run inside a demo page over the whole document, chrome
/// included: the header, the nav panel and the footer are as much what a visitor of the site and a user of its apps
/// get as the content is.
/// </summary>
/// <remarks>
/// <para>The policy:</para>
/// <list type="number">
/// <item>The WCAG 2.0, 2.1 and 2.2 A and AA rules (<see cref="Tags"/>). <c>wcag22aa</c> is what runs
/// <c>target-size</c> (WCAG 2.5.8), which axe leaves off unless a run asks for its tags.</item>
/// <item>No suppressions. A violation is fixed - in the component when the component is at fault, in the demo page when
/// a sample misuses it - never let through.</item>
/// <item>Color contrast is checked everywhere but inside a disabled component (<c>.bit-dis</c>, the class every disabled
/// component's root carries): WCAG 1.4.3 asks no contrast of the text of an inactive user interface component, and axe
/// only knows a control is inactive from <c>disabled</c> or <c>aria-disabled</c> on it or around it, which the library
/// puts on the control that is unavailable rather than on a component's wrapper. Every other rule still runs there.</item>
/// <item>Passing it is necessary, not sufficient: axe sees the page at rest, once, and the keyboard, the screen readers
/// and every state no one opened are still checked by hand.</item>
/// </list>
/// <para>
/// One <c>axe.run</c> per pass rather than Deque.AxeCore.Playwright's <c>RunAxe</c>, which runs axe frame by frame and
/// finishes the run in a page of its own - what cross-origin frames need, and what a frame of the demo (an embedded
/// video) cannot be audited by anyway.
/// </para>
/// </remarks>
public static class DemoAxe
{
    /// <summary>The rules a scan runs: those of WCAG 2.0, 2.1 and 2.2 at levels A and AA.</summary>
    public static readonly string[] Tags = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"];

    private static readonly Lazy<string> Script = new(() => new BundledAxeScriptProvider().GetScript());

    /// <summary>The longest <see cref="WaitForRestAsync"/> waits: well past any entrance transition, short of a page's budget.</summary>
    private const int RestTimeoutMs = 5_000;

    /// <summary>
    /// Every violation on the page once it is at rest: its impact, rule and help, then for up to five of its elements the
    /// selector, the markup and what axe says is wrong with it.
    /// </summary>
    public static async Task<string[]> ViolationsAsync(IPage page)
    {
        await WaitForRestAsync(page);

        if (await page.EvaluateAsync<bool>("() => typeof window.axe === 'undefined'"))
        {
            await page.EvaluateAsync(Script.Value);
        }

        return await page.EvaluateAsync<string[]>(
            """
            async (tags) => {
              const everything = await axe.run(document, { runOnly: { type: 'tag', values: tags }, rules: { 'color-contrast': { enabled: false } } });
              const contrast = await axe.run({ include: [document], exclude: [['.bit-dis']] }, { runOnly: { type: 'rule', values: ['color-contrast'] } });
              return [...everything.violations, ...contrast.violations].map(v =>
                `[${v.impact}] ${v.id}: ${v.help} (${v.helpUrl})\n` +
                v.nodes.slice(0, 5).map(n => `    ${n.target.join(' ')}\n      ${n.html.slice(0, 300)}\n      ${(n.failureSummary ?? '').replace(/\n/g, '\n      ')}`).join('\n') +
                (v.nodes.length > 5 ? `\n    and ${v.nodes.length - 5} more` : ''));
            }
            """, Tags);
    }

    /// <summary>
    /// Waits until every animation and transition that ends has ended: axe reads colors as they are painted, and an
    /// element still fading in is painted blended with what is behind it. The ones that never end (a spinner) are left,
    /// and so is the rest of a long one (a countdown, a progress bar): the wait gives up after
    /// <see cref="RestTimeoutMs"/>, so no page can hold the audit of the others up.
    /// </summary>
    private static Task WaitForRestAsync(IPage page)
    {
        return page.EvaluateAsync(
            """
            async (timeout) => {
              const ending = document.getAnimations().filter(a => a.playState === 'running' && a.effect?.getComputedTiming().endTime !== Infinity);
              await Promise.race([
                Promise.all(ending.map(a => a.finished.catch(() => null))),
                new Promise(resolve => setTimeout(resolve, timeout))
              ]);
            }
            """, RestTimeoutMs);
    }
}
