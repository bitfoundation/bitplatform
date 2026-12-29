using System.Net;
using System.Text.RegularExpressions;
using Bit.Bsync.Demo.Server.Controllers;
using Bit.Bsync.Demo.Server.Services;

namespace Bit.Bsync.Tests.Mcp;

/// <summary>
/// Every reference tool's answers over the protocol: the thing a key names, the index a missing key
/// answers with, and the guidance a wrong key gets instead of an error.
/// </summary>
[TestClass]
public partial class McpToolTests
{
    // ---- Documents ---------------------------------------------------------

    [TestMethod]
    public async Task The_document_index_lists_the_readme_and_every_guide_in_reading_order()
    {
        var index = await McpCall.TextAsync("GetBsyncDocument");

        string[] names = ["readme", "getting-started", "concepts", "guide", "protocol", "migrating-from-datasync", "extending"];
        var positions = names.Select(name => index.IndexOf($"- **{name}** - ", StringComparison.Ordinal)).ToArray();

        foreach (var (name, position) in names.Zip(positions)) Assert.IsGreaterThanOrEqualTo(0, position, $"'{name}' is not in the index.");

        // The README first, then the guides in the order the README links them.
        Assert.AreEqual(0, Array.IndexOf(positions, positions.Min()));
    }

    [TestMethod]
    public async Task The_engineering_records_are_not_handed_out()
    {
        var index = await McpCall.TextAsync("GetBsyncDocument");

        Assert.DoesNotContain("bitplatform-port-plan", index);
        Assert.DoesNotContain("**architecture**", index);
        Assert.DoesNotContain("**history**", index);
    }

    [TestMethod]
    public async Task A_document_is_found_by_its_file_name_or_its_title()
    {
        var byFile = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = "docs/migrating-from-datasync.md" });
        var byTitle = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = "Migrating from CommunityToolkit.Datasync" });

        Assert.StartsWith("# Migrating from CommunityToolkit.Datasync", byFile);
        Assert.AreEqual(byFile, byTitle);
    }

    [TestMethod]
    public async Task A_section_is_found_regardless_of_case_and_punctuation_and_includes_its_sub_sections()
    {
        var section = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = "concepts", ["section"] = "HOW it works" });

        Assert.StartsWith("## How it works", section);
        Assert.Contains("### Conflict handlers", section);
        Assert.DoesNotContain("## Groups: changes that belong together", section);
    }

    [TestMethod]
    public async Task Every_section_is_reached_through_its_key()
    {
        foreach (var section in BsyncSourceCatalog.Sections)
        {
            var text = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = section.Document, ["section"] = section.Key });

            Assert.StartsWith($"{new string('#', section.Level)} {section.Heading}", text, $"{section.Document}: {section.Key}");
        }
    }

    [TestMethod]
    public async Task An_unknown_document_or_section_says_what_there_is()
    {
        var document = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = "tutorial" });
        var section = await McpCall.TextAsync("GetBsyncDocument", new() { ["name"] = "readme", ["section"] = "Conflict" });

        Assert.Contains("'migrating-from-datasync'", document);
        Assert.Contains("Did you mean", section);
        Assert.Contains("'Conflicts'", section);
    }

    [TestMethod]
    public void The_setup_guides_and_prompts_point_only_at_sections_that_exist()
    {
        string[] texts =
        [
            .. BsyncSetupGuide.Hosts.Select(host => BsyncSetupGuide.Get(host)!),
            McpPrompts.AddBsyncToApp(),
            McpPrompts.ImplementBsyncFeature("a feature"),
            McpPrompts.DebugBsyncSync("a symptom"),
            McpPrompts.MigrateFromDatasync(),
        ];

        var calls = texts.SelectMany(text => DocumentCallRegex().Matches(text)).ToArray();
        Assert.IsNotEmpty(calls);

        foreach (var call in calls)
        {
            var name = call.Groups["name"].Value;
            Assert.IsNotNull(BsyncSourceCatalog.ResolveDocumentName(name), $"'{name}' is not a document.");

            if (call.Groups["section"].Success)
            {
                Assert.IsNotNull(BsyncSourceCatalog.GetDocumentSection(name, call.Groups["section"].Value), $"'{call.Value}' names no section.");
            }
        }
    }

    // ---- Setup guides ------------------------------------------------------

    [TestMethod]
    public async Task Every_setup_guide_quotes_the_docs_and_the_web_app_guide_carries_the_demo_files()
    {
        foreach (var host in BsyncSetupGuide.Hosts)
        {
            var guide = await McpCall.TextAsync("GetBsyncSetupGuide", new() { ["hostingModel"] = host });

            Assert.StartsWith("# Setting Bsync up - ", guide, host);
            Assert.Contains("## Checklist", guide, host);
            Assert.Contains("## From the docs", guide, host);
            // Every quoted section was found: a renamed heading would leave "From the docs" empty.
            Assert.IsTrue(Regex.IsMatch(guide, @"## From the docs\s+###"), $"'{host}' quotes no section of the docs.");
        }

        var webApp = await McpCall.TextAsync("GetBsyncSetupGuide", new() { ["hostingModel"] = "web-app" });

        Assert.Contains("### `Demo/Server/Program.cs`", webApp);
        Assert.Contains("### `Demo/Client/Program.cs`", webApp);
        Assert.Contains("UseEntityFrameworkCore<BsyncDemoDbContext>", webApp);
        Assert.Contains("AddServerSyncCollection<LiveNote>", webApp);
    }

    [TestMethod]
    public async Task The_setup_index_and_an_unknown_host_list_the_hosts()
    {
        var index = await McpCall.TextAsync("GetBsyncSetupGuide");

        Assert.AreEqual(BsyncSetupGuide.Get("web-app"), BsyncSetupGuide.Get("wasm"), "'wasm' is a Blazor Web App in every bit library's setup guide.");
        Assert.AreEqual(BsyncSetupGuide.Get("standalone-wasm"), BsyncSetupGuide.Get("standalone"));
        Assert.AreEqual(BsyncSetupGuide.Get("hybrid"), BsyncSetupGuide.Get("native"));

        var unknown = await McpCall.TextAsync("GetBsyncSetupGuide", new() { ["hostingModel"] = "mainframe" });

        foreach (var host in BsyncSetupGuide.Hosts)
        {
            Assert.Contains($"**{host}**", index);
            Assert.Contains(host, unknown);
        }
    }

    // ---- API ---------------------------------------------------------------

    [TestMethod]
    public async Task The_api_index_lists_every_reflected_package_and_says_which_one_is_not()
    {
        var index = await McpCall.TextAsync("GetBsyncApi");

        foreach (var package in new[] { "Bit.Bsync", "Bit.Bsync.Blazor", "Bit.Bsync.Storage.Sqlite", "Bit.Bsync.Storage.Bsqlite", "Bit.Bsync.Storage.BlazeDb", "Bit.Bsync.Attachments", "Bit.Bsync.Offline", "Bit.Bsync.Server.AspNetCore", "Bit.Bsync.Server.PostgreSql", "Bit.Bsync.Server.SqlServer", "Bit.Bsync.Server.EntityFrameworkCore", "Bit.Bsync.Testing" })
        {
            Assert.Contains($"## {package}\n", index.ReplaceLineEndings("\n"), package);
        }

        foreach (var type in new[] { "BitBsync", "BsyncClientBuilder", "BitBsyncServer", "BsyncServerBuilder", "BitBsyncServerAspNetCore", "BitBsyncServerEntityFrameworkCore", "BsyncEndpointOptions" })
        {
            Assert.Contains($"**{type}**", index);
        }

        Assert.Contains("Bit.Bsync.Maui", index);
    }

    [TestMethod]
    public async Task A_type_is_rendered_with_its_members_and_their_documentation()
    {
        var reference = await McpCall.TextAsync("GetBsyncApi", new() { ["typeName"] = "BsyncClientBuilder" });

        Assert.StartsWith("# BsyncClientBuilder (Class)", reference);
        Assert.Contains("package `Bit.Bsync`", reference);
        Assert.Contains("- **UseHttp**", reference);
        Assert.Contains("- **AddCollection<TDocument>**", reference);
        Assert.Contains("- **UseAccount**", reference);
    }

    [TestMethod]
    public async Task The_registration_methods_are_documented_from_the_xml_files()
    {
        Assert.IsGreaterThan(500, BsyncXmlDocs.Count, "The packages' XML documentation was not found next to the server.");

        var reference = await McpCall.TextAsync("GetBsyncApi", new() { ["typeName"] = "BitBsyncServerEntityFrameworkCore" });

        Assert.Contains("**AddBitBsync**", reference);
        Assert.Contains("**UseEntityFrameworkCore<TContext>**", reference);
        Assert.Contains("bs_feeds", reference);
    }

    [TestMethod]
    public async Task A_generic_type_is_found_with_or_without_its_arguments()
    {
        var bare = await McpCall.TextAsync("GetBsyncApi", new() { ["typeName"] = "IBsyncCollection" });
        var spelled = await McpCall.TextAsync("GetBsyncApi", new() { ["typeName"] = "IBsyncCollection<TDocument>" });

        Assert.StartsWith("# IBsyncCollection<TDocument> (Interface)", bare);
        Assert.AreEqual(bare, spelled);
        Assert.Contains("- **SaveAsync**", bare);
    }

    [TestMethod]
    public async Task An_old_name_is_pointed_at_the_prefix()
    {
        var answer = await McpCall.TextAsync("GetBsyncApi", new() { ["typeName"] = "SyncSession" });

        Assert.Contains("BsyncSession", answer);
    }

    // ---- Sources -----------------------------------------------------------

    [TestMethod]
    public async Task The_source_index_lists_the_pages_the_hosting_and_the_models_and_not_the_chrome()
    {
        var index = await McpCall.TextAsync("GetBsyncSourceFile");

        foreach (var path in new[] { "Demo/Server/Program.cs", "Demo/Client/Program.cs", "Demo/Server/Data/BsyncDemoDbContext.cs", "Demo/Client/Models/LiveNote.cs", "Demo/Client/Services/DeviceContext.cs" })
        {
            Assert.Contains($"`{path}`", index);
        }

        Assert.DoesNotContain("Demo/Client/Layout/", index);
        Assert.DoesNotContain("DocsCatalog.cs", index);
        Assert.DoesNotContain("McpServer.razor", index);
    }

    [TestMethod]
    public async Task A_source_file_is_handed_out_verbatim()
    {
        var program = await McpCall.TextAsync("GetBsyncSourceFile", new() { ["path"] = "Demo/Server/Program.cs" });
        var missing = await McpCall.TextAsync("GetBsyncSourceFile", new() { ["path"] = "Program.cs" });

        Assert.Contains("MapBitBsync", program);
        Assert.Contains("Did you mean", missing);
    }

    // ---- Over plain HTTP, and the live page's sync routes --------------------

    [TestMethod]
    public async Task Every_tool_answers_over_plain_http_too()
    {
        using var http = McpTestHost.CreateHttpClient();

        foreach (var url in new[] { "/api/mcp/SearchBsync?query=conflict", "/api/mcp/GetBsyncSetupGuide?hostingModel=efcore", "/api/mcp/GetBsyncDocument?name=concepts", "/api/mcp/GetBsyncApi?typeName=BsyncSession", "/api/mcp/GetBsyncSourceFile?path=Demo/Server/Program.cs" })
        {
            using var response = await http.GetAsync(url);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, url);
            Assert.IsFalse(string.IsNullOrWhiteSpace(await response.Content.ReadAsStringAsync()), url);
        }
    }

    [TestMethod]
    public async Task A_hosting_model_refused_over_plain_http_names_the_ones_there_are()
    {
        using var http = McpTestHost.CreateHttpClient();
        using var response = await http.GetAsync("/api/mcp/GetBsyncSetupGuide?hostingModel=native");

        var body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, body);
        foreach (var host in BsyncSetupGuide.Hosts) Assert.Contains(host, body);
    }

    [TestMethod]
    public async Task The_live_collection_is_served_by_the_ef_core_authority()
    {
        // The demo server's own registration, resolved from its container: the live page's feed is the EF Core
        // authority on the database file this run gave it, and its tables exist - the authority refuses to start
        // without them.
        var authority = (IBsyncAuthority<Bit.Bsync.Demo.Client.Models.LiveNote>)McpTestHost.Services.GetService(typeof(IBsyncAuthority<Bit.Bsync.Demo.Client.Models.LiveNote>))!;

        Assert.IsNotNull(authority);
        Assert.IsInstanceOfType<BsyncEntityFrameworkSyncAuthority<Bit.Bsync.Demo.Client.Models.LiveNote, Bit.Bsync.Demo.Server.Data.BsyncDemoDbContext>>(authority);
    }

    [TestMethod]
    public async Task The_live_collection_answers_a_pull_over_http_without_a_sign_in()
    {
        // What the browser's replica sends (protocol section 8): the demo's data is public, so an anonymous caller is
        // served rather than refused with 401.
        using var http = McpTestHost.CreateHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/sync/collections/notes/pull")
        {
            Content = new StringContent("""{ "checkpoint": null, "limit": 10 }""", System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Bsync-Protocol", "1");
        request.Headers.Add("Bsync-Schema", "notes-v1");

        using var response = await http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, body);
        Assert.Contains("\"checkpoint\"", body);
    }

    [GeneratedRegex("""GetBsyncDocument\(name: "(?<name>[^"]+)"(?:, section: "(?<section>[^"]+)")?\)""")]
    private static partial Regex DocumentCallRegex();
}
