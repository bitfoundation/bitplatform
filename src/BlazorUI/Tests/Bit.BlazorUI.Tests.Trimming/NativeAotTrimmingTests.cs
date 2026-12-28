using System.Text.RegularExpressions;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// Bit.BlazorUI, Bit.BlazorUI.Extras, the packages split out of it (Bit.BlazorUI.Extras.Editors, .Pdf and .Scheduling)
/// and Bit.BlazorUI.AI in a native AOT app
/// (Bit.BlazorUI.Tests.Trimming.NativeAot): ILC, which analyzes the whole program, and the analyzers of the packages' own
/// build raise no trim or AOT warning about their code, nor about what rendering one of their components brings into the
/// app's.
/// </summary>
[TestClass]
public sealed partial class NativeAotTrimmingTests
{
    private const string NativeAot = "Tests/Bit.BlazorUI.Tests.Trimming.NativeAot/Bit.BlazorUI.Tests.Trimming.NativeAot.csproj";

    [TestMethod]
    public void ThePackagesShouldRaiseNoTrimOrAotWarningInANativeAotApp()
    {
        var publish = Publisher.Publish(NativeAot);

        // Native AOT checks for the platform's linker (MSVC on Windows, clang on Linux) before ILC runs, so without it no
        // warning would be read at all.
        if (publish.ExitCode != 0 && publish.Output.Contains("Platform linker", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Inconclusive("Native AOT needs the platform linker, which this machine does not have.");
        }

        publish.AssertSucceeded();

        var warnings = publish.Output.Split('\n')
            .Select(line => Warning().Match(line.Trim()))
            .Where(match => match.Success && IsAboutThePackages(match))
            .Select(match => match.Value)
            .Distinct()
            .ToArray();

        Assert.IsEmpty(warnings, "The packages raised trim or AOT warnings:\n" + string.Join('\n', warnings));
    }

    // A warning of the analyzers names the file it is in, one of ILC the member it is in.
    private static bool IsAboutThePackages(Match warning) =>
        warning.Groups["file"].Value.StartsWith(Publisher.Root, StringComparison.OrdinalIgnoreCase)
        || warning.Groups["message"].Value.StartsWith("Bit.BlazorUI.", StringComparison.Ordinal)
        || warning.Groups["message"].Value.StartsWith("__Blazor.Bit.BlazorUI.", StringComparison.Ordinal);

    [GeneratedRegex(@"^(?<file>.*?)\s*:\s*(?:(?:Trim|AOT) analysis )?warning (?<code>IL[23]\d{3}):\s*(?<message>.*?)(?:\s+\[[^\]]*\])?$")]
    private static partial Regex Warning();
}
