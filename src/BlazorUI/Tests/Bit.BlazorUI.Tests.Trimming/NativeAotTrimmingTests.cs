using System.Text.RegularExpressions;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// Bit.BlazorUI, Bit.BlazorUI.Extras and Bit.BlazorUI.AI in a native AOT app (Bit.BlazorUI.Tests.Trimming.NativeAot): ILC,
/// which analyzes the whole program, and the analyzers of the packages' own build raise no trim or AOT warning about
/// their code, nor about what rendering one of their components brings into the app's.
/// </summary>
[TestClass]
public sealed partial class NativeAotTrimmingTests
{
    private const string NativeAot = "Tests/Bit.BlazorUI.Tests.Trimming.NativeAot/Bit.BlazorUI.Tests.Trimming.NativeAot.csproj";

    [TestMethod]
    public void ThePackagesShouldRaiseNoTrimOrAotWarningInANativeAotApp()
    {
        var publish = Publisher.Publish(NativeAot);

        // ILC reports its warnings before the platform's linker runs, which a machine may not have.
        if (publish.Output.Contains("Platform linker", StringComparison.OrdinalIgnoreCase) is false)
        {
            publish.AssertSucceeded();
        }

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
