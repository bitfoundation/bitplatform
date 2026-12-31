namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// What an input says is wrong with its value keeps the 4.5:1 text needs (WCAG 1.4.3) in every packaged theme, on each of the
/// three surfaces a page is made of (<c>/e2e/error-text-themes</c>), as the browser computes it.
/// </summary>
[TestClass]
[E2ERetry]
public class ErrorTextThemesE2ETests : E2ETestBase
{
    // The message each input draws. Most write it a second time where only a screen reader finds it, which has no color to measure.
    private static readonly string[] Messages =
    [
        ".bit-tfl-erm", ".bit-nfl-erm", ".bit-drp-erm", ".bit-dtp-erm", ".bit-dtrp-erm", ".bit-tpc-erm", ".bit-chb-erm", ".bit-chg-erm",
        ".bit-clp-erm", ".bit-fin-erm", ".bit-otp-dsc", ".bit-rtg-erm", ".bit-srb-erm", ".bit-sld-erm", ".bit-tgi-dsc", ".bit-tgl-erm",
        ".bit-cal-erm", ".bit-ctp-erm", ".bit-upl-erm", ".bit-otp-erm", ".bit-tgi-erm", ".bit-bke-erm", ".bit-cde-erm", ".bit-mde-erm",
        ".bit-lbx-err", ".bit-cnp-erm", ".bit-phi-erm", ".bit-tzp-erm", ".bit-tsl-err", ".bit-str-err .bit-str-txt"
    ];

    [TestMethod]
    [DataRow("light")]
    [DataRow("dark")]
    [DataRow("fluent2-light")]
    [DataRow("fluent2-dark")]
    [DataRow("material-light")]
    [DataRow("material-dark")]
    [DataRow("cupertino-light")]
    [DataRow("cupertino-dark")]
    public async Task EveryErrorMessage_IsReadable_OnEverySurface(string theme)
    {
        await OpenAsync("/e2e/error-text-themes");
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);

        foreach (var surface in new[] { "pri", "sec", "ter" })
        {
            var section = Page.Locator($"#err-{surface}");

            // Each message that is missing, or whose color is under 4.5:1 over the section, painted on a canvas to read any color syntax as sRGB.
            var unreadable = await section.EvaluateAsync<string[]>(
                """
                async (section, messages) => {
                  // A color still fading is not the one to measure; an animation without an end (a spinner) is not waited for.
                  await Promise.all(document.getAnimations()
                    .filter(a => a.playState === 'running' && a.effect?.getComputedTiming().endTime !== Infinity)
                    .map(a => a.finished.catch(() => null)));
                  const context = Object.assign(document.createElement('canvas'), { width: 1, height: 1 }).getContext('2d', { willReadFrequently: true });
                  const luminance = (...layers) => {
                    context.clearRect(0, 0, 1, 1);
                    for (const layer of layers) { context.fillStyle = layer; context.fillRect(0, 0, 1, 1); }
                    const [r, g, b] = [...context.getImageData(0, 0, 1, 1).data].map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
                    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
                  };
                  const background = getComputedStyle(section).backgroundColor;
                  return messages.map(selector => {
                    const message = section.querySelector(selector);
                    const written = message && [message, ...message.querySelectorAll('*')].find(e => [...e.childNodes].some(n => n.nodeType === 3 && n.data.trim() === 'This is wrong'));
                    if (!written) return { ratio: 0, text: `${selector} is missing` };
                    const color = getComputedStyle(written).color;
                    const [low, high] = [luminance(background, color), luminance(background)].sort((a, b) => a - b);
                    return { ratio: (high + 0.05) / (low + 0.05), text: `${selector}: ${color} on ${background}` };
                  })
                    .filter(m => m.ratio < 4.5)
                    .map(m => `${m.ratio.toFixed(2)}:1 ${m.text}`);
                }
                """, Messages);

            Assert.IsEmpty(unreadable, $"{theme}, {surface}:{Environment.NewLine}{string.Join(Environment.NewLine, unreadable)}");
        }
    }
}
