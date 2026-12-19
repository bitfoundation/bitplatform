using System.Globalization;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SizeBudget;

/// <summary>
/// Port plan O13: the bytes Bsync adds to a published Blazor WebAssembly app stay within
/// <c>Tests/SizeProbes/size-budget.json</c>. Publishes the four probes of <c>Tests/SizeProbes</c> one at a time, measures
/// them (<see cref="SizeMeasurement"/>), and checks every budget of the variant: the bytes Bsync adds over IndexedDB
/// (IndexedDb - Baseline), over Bit.Bsqlite (Bsqlite - BsqliteBaseline) and with Bit.Bsqlite (Bsqlite - Baseline), per
/// file group, raw and Brotli, and the two Bsync apps' absolute Brotli totals.
/// </summary>
/// <remarks>
/// Environment: <c>BSYNC_SIZE_VARIANT=aot</c> publishes with RunAOTCompilation and WasmStripILAfterAOT instead of the
/// default trimmed publish (slow; CI gates the trimmed variant). <c>BSYNC_SIZE_BUDGET_WRITE=true</c> records the measured
/// sizes and new budgets (the file's headroom above them) in size-budget.json for that variant: for an intended increase,
/// together with the table in the README's "Trimming and AOT" section.
/// </remarks>
[TestClass]
public sealed class SizeBudgetTests
{
    private const string ReadmeSection = "src/Utilities/Bsync/README.md#trimming-and-aot";

    private static readonly string Variant = Environment.GetEnvironmentVariable("BSYNC_SIZE_VARIANT") is { Length: > 0 } variant ? variant : SizeProbes.Trimmed;

    /// <summary>The gated sizes: what Bsync adds, with and without Bit.Bsqlite, and the Bsync apps' absolute Brotli totals.</summary>
    private static readonly (string Probe, string? Minus, string[] Groups, string[] Encodings)[] Gated =
    [
        (SizeProbes.IndexedDb, SizeProbes.Baseline, SizeMeasurement.Groups, SizeMeasurement.Encodings),
        (SizeProbes.Bsqlite, SizeProbes.BsqliteBaseline, SizeMeasurement.Groups, SizeMeasurement.Encodings),
        (SizeProbes.Bsqlite, SizeProbes.Baseline, SizeMeasurement.Groups, SizeMeasurement.Encodings),
        (SizeProbes.IndexedDb, null, [SizeMeasurement.Total], [SizeMeasurement.Brotli]),
        (SizeProbes.Bsqlite, null, [SizeMeasurement.Total], [SizeMeasurement.Brotli]),
    ];

    private static readonly Dictionary<string, SizeMeasurement> Measurements = [];
    private static SizeBudgetFile _budgets = new();
    private static string _sdk = "";
    private static string _report = "";

    [ClassInitialize]
    public static void PublishProbes(TestContext context)
    {
        if (Variant is not (SizeProbes.Trimmed or SizeProbes.Aot))
        {
            throw new InvalidOperationException($"BSYNC_SIZE_VARIANT is '{Variant}': use '{SizeProbes.Trimmed}' or '{SizeProbes.Aot}'.");
        }

        if (!SizeProbes.HasWasmTools())
        {
            throw new InvalidOperationException(
                "The wasm-tools workload is not installed. The budgets are recorded with it (it relinks the runtime of every " +
                "WebAssembly publish with InvariantGlobalization, and AOT needs it): run `dotnet workload install wasm-tools` " +
                "inside src, so src/global.json picks the SDK band.");
        }

        _sdk = SizeProbes.SdkVersion();
        foreach (var probe in SizeProbes.All)
        {
            Measurements[probe] = SizeMeasurement.Measure(SizeProbes.Publish(probe, Variant));
        }

        _budgets = SizeBudgetFile.Load(SizeProbes.BudgetFile);
        if (string.Equals(Environment.GetEnvironmentVariable("BSYNC_SIZE_BUDGET_WRITE"), "true", StringComparison.OrdinalIgnoreCase))
        {
            Record();
        }

        _report = Report();
        File.WriteAllText(Path.Combine(SizeProbes.OutputFolder(Variant), "size-report.md"), _report);
        Console.WriteLine(_report);
    }

    [TestMethod]
    public void EveryGatedSizeHasABudget()
    {
        var variant = BudgetVariant();
        var missing = Expected()
            .Where(expected => !variant.Budgets.Any(b => b.Probe == expected.Probe && b.Minus == expected.Minus && b.Group == expected.Group && b.Encoding == expected.Encoding))
            .Select(expected => $"  {expected.Name} {expected.Group} {expected.Encoding}")
            .ToList();
        Assert.IsEmpty(missing,
            $"{SizeProbes.BudgetFile} has no budget for these sizes of the {Variant} variant:{Environment.NewLine}" +
            $"{string.Join(Environment.NewLine, missing)}{Environment.NewLine}Rerun with BSYNC_SIZE_BUDGET_WRITE=true to record them.");
    }

    [TestMethod]
    public void IndexedDbProbeStaysWithinBudget() => CheckBudgets(SizeProbes.IndexedDb);

    [TestMethod]
    public void BsqliteProbeStaysWithinBudget() => CheckBudgets(SizeProbes.Bsqlite);

    private static void CheckBudgets(string probe)
    {
        var variant = BudgetVariant();
        var checks = variant.Budgets.Where(b => b.Probe == probe).ToList();
        Assert.IsNotEmpty(checks, $"{SizeProbes.BudgetFile} has no budget for {probe} ({Variant}).");

        var over = checks.Where(c => c.Measure(Measurements) > c.Budget).ToList();
        if (over.Count == 0)
        {
            return;
        }

        var message = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"{probe} grew past its size budget ({Variant} publish, SDK {_sdk}; budgets recorded {variant.Recorded} with SDK {variant.Sdk}, {_budgets.Headroom * 100:0}% headroom).")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"{"Size",-28} {"Group",-11} {"Encoding",-8} {"Measured",12} {"Budget",12} {"Recorded",12}")
            .AppendLine(new string('-', 88));
        foreach (var check in checks)
        {
            var measured = check.Measure(Measurements);
            message.AppendLine(CultureInfo.InvariantCulture,
                $"{check.Name,-28} {check.Group,-11} {check.Encoding,-8} {measured,12:N0} {check.Budget,12:N0} {check.Measured,12:N0}{(measured > check.Budget ? $"  OVER by {measured - check.Budget:N0}" : "")}");
        }

        foreach (var reference in over.Select(c => c.Minus).OfType<string>().Distinct())
        {
            message.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"Largest files {probe} adds over {reference} (Brotli bytes):");
            foreach (var (name, bytes) in Growth(Measurements[probe], Measurements[reference]).Take(12))
            {
                message.AppendLine(CultureInfo.InvariantCulture, $"  {bytes,12:N0}  {name}");
            }
        }

        message.AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Full report: {Path.Combine(SizeProbes.OutputFolder(Variant), "size-report.md")}")
            .AppendLine(CultureInfo.InvariantCulture,
                $"If the increase is intended, update the numbers in {ReadmeSection} and record the new budgets: rerun with " +
                $"BSYNC_SIZE_BUDGET_WRITE=true (and BSYNC_SIZE_VARIANT={Variant}), which rewrites {SizeProbes.BudgetFile}.");
        Assert.Fail(message.ToString());
    }

    private static SizeBudgetVariant BudgetVariant()
    {
        if (!_budgets.Variants.TryGetValue(Variant, out var variant))
        {
            Assert.Fail($"{SizeProbes.BudgetFile} has no '{Variant}' variant. Rerun with BSYNC_SIZE_BUDGET_WRITE=true to record it.{Environment.NewLine}{_report}");
        }

        return variant!;
    }

    private static IEnumerable<SizeBudgetCheck> Expected() =>
        from gated in Gated
        from @group in gated.Groups
        from encoding in gated.Encodings
        select new SizeBudgetCheck(gated.Probe, gated.Minus, @group, encoding, 0, 0);

    private static void Record()
    {
        var variant = new SizeBudgetVariant
        {
            Recorded = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Sdk = _sdk,
            Probes = SizeProbes.All.ToDictionary(probe => probe, probe => Measurements[probe].Totals.ToDictionary(t => t.Key, t => t.Value)),
            Budgets = Expected().Select(check =>
            {
                var measured = check.Measure(Measurements);
                return check with { Measured = measured, Budget = _budgets.BudgetFor(measured) };
            }).ToList(),
        };
        _budgets.Comment ??= SizeBudgetFile.DefaultComment;
        _budgets.Variants[Variant] = variant;
        _budgets.Save(SizeProbes.BudgetFile);
    }

    /// <summary>The files of <paramref name="probe"/> that <paramref name="reference"/> lacks or has smaller, largest first.</summary>
    private static IEnumerable<(string Name, long Bytes)> Growth(SizeMeasurement probe, SizeMeasurement reference)
    {
        var before = reference.Files.GroupBy(f => $"{f.Group}/{f.Name}").ToDictionary(g => g.Key, g => g.Sum(f => f.Brotli));
        return probe.Files
            .GroupBy(f => $"{f.Group}/{f.Name}")
            .Select(g => (Name: g.Key, Bytes: g.Sum(f => f.Brotli) - before.GetValueOrDefault(g.Key)))
            .Where(g => g.Bytes > 0)
            .OrderByDescending(g => g.Bytes);
    }

    private static string Report()
    {
        static string Kb(long bytes) => (bytes / 1024.0).ToString("N1", CultureInfo.InvariantCulture);

        var report = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"# Bsync size probes ({Variant}, SDK {_sdk}, {DateTime.UtcNow:yyyy-MM-dd})")
            .AppendLine()
            .AppendLine("KB = 1,024 bytes of wwwroot/_framework + wwwroot/_content (no .br/.gz siblings, .map or .pdb); Brotli = the publish's .br files.")
            .AppendLine()
            .AppendLine("| Probe | _framework raw | _content raw | Total raw | _framework Brotli | _content Brotli | Total Brotli |")
            .AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        void Row(string name, Func<string, SizeGroup> size) =>
            report.AppendLine(CultureInfo.InvariantCulture,
                $"| {name} | {Kb(size(SizeMeasurement.Framework).Raw)} | {Kb(size(SizeMeasurement.Content).Raw)} | {Kb(size(SizeMeasurement.Total).Raw)} | {Kb(size(SizeMeasurement.Framework).Brotli)} | {Kb(size(SizeMeasurement.Content).Brotli)} | {Kb(size(SizeMeasurement.Total).Brotli)} |");

        foreach (var probe in SizeProbes.All)
        {
            Row(probe, g => Measurements[probe].Totals[g]);
        }

        foreach (var (probe, minus) in new[] { (SizeProbes.IndexedDb, SizeProbes.Baseline), (SizeProbes.BsqliteBaseline, SizeProbes.Baseline), (SizeProbes.Bsqlite, SizeProbes.Baseline), (SizeProbes.Bsqlite, SizeProbes.BsqliteBaseline) })
        {
            Row($"{probe} - {minus}", g => Measurements[probe].Totals[g] - Measurements[minus].Totals[g]);
        }

        report.AppendLine().AppendLine("Exact bytes:").AppendLine();
        foreach (var probe in SizeProbes.All)
        {
            var totals = Measurements[probe].Totals;
            var groups = string.Join(", ", SizeMeasurement.Groups.Select(g => string.Create(CultureInfo.InvariantCulture, $"{g} {totals[g].Raw:N0} raw / {totals[g].Brotli:N0} br")));
            report.AppendLine(CultureInfo.InvariantCulture, $"- {probe}: {groups}");
        }

        return report.ToString();
    }

}
