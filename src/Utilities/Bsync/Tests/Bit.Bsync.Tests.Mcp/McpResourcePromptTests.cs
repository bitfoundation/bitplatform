using Bit.Bsync.Demo.Server.Services;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Bit.Bsync.Tests.Mcp;

/// <summary>
/// The other two halves of the protocol - resources and prompts - plus the completions that let a
/// client fill in their placeholders and arguments.
/// </summary>
[TestClass]
public class McpResourcePromptTests
{
    // ---- Resources ---------------------------------------------------------

    [TestMethod]
    public async Task The_fixed_resources_the_documents_and_the_setup_guides_are_listed()
    {
        var uris = (await McpTestHost.Client.ListResourcesAsync()).Select(resource => resource.Uri).ToArray();

        CollectionAssert.IsSubsetOf(new[] { "bsync://guide", "bsync://api" }, uris);

        foreach (var document in new[] { "readme", "getting-started", "concepts", "guide", "protocol", "migrating-from-datasync", "extending" })
        {
            CollectionAssert.Contains(uris, $"bsync://docs/{document}");
        }

        foreach (var host in BsyncSetupGuide.Hosts) CollectionAssert.Contains(uris, $"bsync://setup/{host}");
    }

    [TestMethod]
    public async Task The_templates_are_published()
    {
        var templates = (await McpTestHost.Client.ListResourceTemplatesAsync()).Select(template => template.UriTemplate).ToArray();

        CollectionAssert.IsSubsetOf(new[] { "bsync://docs/{name}", "bsync://api/{typeName}", "bsync://setup/{hostingModel}", "bsync://source/{path}" }, templates);
    }

    [TestMethod]
    public async Task Every_listed_resource_reads_back_as_text()
    {
        foreach (var resource in await McpTestHost.Client.ListResourcesAsync())
        {
            var text = await ReadAsync(resource.Uri);

            Assert.IsFalse(string.IsNullOrWhiteSpace(text), resource.Uri);
            Assert.DoesNotContain("There is no Bit.Bsync document", text, resource.Uri);
            Assert.DoesNotContain("is not a known host", text, resource.Uri);
        }
    }

    [TestMethod]
    public async Task The_templates_resolve_the_same_keys_the_tools_do()
    {
        Assert.AreEqual(BsyncApiCatalog.RenderType("BsyncClientBuilder"), await ReadAsync("bsync://api/BsyncClientBuilder"));
        Assert.AreEqual(BsyncSourceCatalog.GetSourceFile("Demo/Server/Program.cs"), await ReadAsync("bsync://source/Demo%2FServer%2FProgram.cs"));
        Assert.AreEqual(BsyncSourceCatalog.GetDocument("concepts"), await ReadAsync("bsync://docs/concepts"));
        Assert.AreEqual(BsyncSetupGuide.Get("efcore"), await ReadAsync("bsync://setup/efcore"));
        Assert.StartsWith("# Bit.Bsync", await ReadAsync("bsync://guide"));
    }

    // ---- Prompts -----------------------------------------------------------

    private static readonly (string Name, Dictionary<string, object?>? Arguments)[] _prompts =
    [
        ("add-bsync-to-app", new() { ["hostingModel"] = "web-app" }),
        ("implement-bsync-feature", new() { ["feature"] = "a notes list that works offline in the browser" }),
        ("debug-bsync-sync", new() { ["symptom"] = "changes saved offline never reach the server" }),
        ("migrate-from-datasync", new() { ["constraints"] = "existing offline data must not be lost" }),
    ];

    [TestMethod]
    public async Task Every_prompt_is_published()
    {
        var names = (await McpTestHost.Client.ListPromptsAsync()).Select(prompt => prompt.Name).ToArray();

        CollectionAssert.AreEquivalent(_prompts.Select(prompt => prompt.Name).ToArray(), names);
    }

    [TestMethod]
    public async Task Every_prompt_carries_its_argument_and_names_only_real_tools()
    {
        foreach (var (name, arguments) in _prompts)
        {
            var text = await PromptTextAsync(name, arguments);

            foreach (var value in arguments!.Values) Assert.Contains((string)value!, text, name);

            var mentioned = ToolNames.MentionedIn(text).ToArray();
            Assert.IsNotEmpty(mentioned, name);

            foreach (var tool in mentioned) CollectionAssert.Contains(McpSurfaceTests.ExpectedTools, tool, $"'{name}' mentions '{tool}', which is not a tool.");
        }
    }

    [TestMethod]
    public async Task The_prompts_and_instructions_name_only_types_the_library_has()
    {
        // A prompt that tells an agent to use a type the library does not have sends it straight into the mistake the
        // prompt exists to prevent.
        var types = BsyncApiCatalog.Types.Select(type => type.Name.Split('<')[0]).ToHashSet(StringComparer.Ordinal);

        var texts = new List<(string Source, string Text)> { ("instructions", BsyncServerInstructions.Text) };
        foreach (var (name, arguments) in _prompts) texts.Add((name, await PromptTextAsync(name, arguments)));

        foreach (var (source, text) in texts)
        {
            foreach (var type in System.Text.RegularExpressions.Regex.Matches(text, @"`(I?Bsync[A-Z][A-Za-z]*)").Select(match => match.Groups[1].Value))
            {
                Assert.Contains(type, types, $"'{source}' names '{type}', which is not a public Bit.Bsync type.");
            }
        }
    }

    [TestMethod]
    public async Task An_unknown_prompt_is_an_error()
    {
        await Assert.ThrowsAsync<McpException>(async () => await McpTestHost.Client.GetPromptAsync("write-my-app"));
    }

    // ---- Completions -------------------------------------------------------

    [TestMethod]
    public async Task Resource_placeholders_complete_from_the_catalogs()
    {
        var types = (await McpTestHost.Client.CompleteAsync(new ResourceTemplateReference { Uri = "bsync://api/{typeName}" }, "typeName", "BsyncClientBuilder")).Completion.Values;
        var documents = (await McpTestHost.Client.CompleteAsync(new ResourceTemplateReference { Uri = "bsync://docs/{name}" }, "name", "migr")).Completion.Values;
        var paths = (await McpTestHost.Client.CompleteAsync(new ResourceTemplateReference { Uri = "bsync://source/{path}" }, "path", "Program")).Completion.Values;

        CollectionAssert.Contains(types.ToArray(), "BsyncClientBuilder");
        Assert.AreEqual("BsyncClientBuilder", types[0], "A value the typed text starts should rank first.");
        CollectionAssert.Contains(documents.ToArray(), "migrating-from-datasync");
        CollectionAssert.Contains(paths.ToArray(), "Demo/Server/Program.cs");

        var setup = new ResourceTemplateReference { Uri = "bsync://setup/{hostingModel}" };

        CollectionAssert.AreEquivalent(BsyncSetupGuide.Hosts, (await McpTestHost.Client.CompleteAsync(setup, "hostingModel", "")).Completion.Values.ToArray());
        CollectionAssert.Contains((await McpTestHost.Client.CompleteAsync(setup, "hostingModel", "web")).Completion.Values.ToArray(), "web-app");
    }

    [TestMethod]
    public async Task Prompt_arguments_complete_with_the_phrasings_they_were_written_for()
    {
        var symptoms = (await McpTestHost.Client.CompleteAsync(new PromptReference { Name = "debug-bsync-sync" }, "symptom", "")).Completion.Values;
        var features = (await McpTestHost.Client.CompleteAsync(new PromptReference { Name = "implement-bsync-feature" }, "feature", "offline")).Completion.Values;
        var hosts = (await McpTestHost.Client.CompleteAsync(new PromptReference { Name = "add-bsync-to-app" }, "hostingModel", "")).Completion.Values;

        Assert.IsNotEmpty(symptoms);
        Assert.IsNotEmpty(features);
        CollectionAssert.IsSubsetOf(new[] { "web-app", "standalone-wasm", "server", "hybrid" }, hosts.ToArray());
    }

    private static async Task<string> PromptTextAsync(string name, Dictionary<string, object?>? arguments)
    {
        var result = await McpTestHost.Client.GetPromptAsync(name, arguments);

        return string.Join('\n', result.Messages.Select(message => message.Content).OfType<TextContentBlock>().Select(block => block.Text));
    }

    private static async Task<string> ReadAsync(string uri)
    {
        var result = await McpTestHost.Client.ReadResourceAsync(uri);

        return string.Join('\n', result.Contents.OfType<TextResourceContents>().Select(contents => contents.Text));
    }
}
