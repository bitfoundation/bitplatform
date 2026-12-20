using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CommandPalette;

/// <summary>
/// <see cref="BitCommandPaletteCommands"/>: page-scoped commands registered with the service while the component is
/// rendered, swapped when it is handed another collection, kept when it is handed the same one, and removed with it.
/// </summary>
[TestClass]
public class BitCommandPaletteCommandsTests : BunitTestContext
{
    private IBitCommandPaletteService _service = default!;

    [TestInitialize]
    public void Initialize()
    {
        Services.AddBitBlazorUIExtrasServices();
        Services.AddBitCommandPaletteInMemoryHistoryStore();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var handle = Context.JSInterop.SetupModule(BitCommandPaletteTestJs.Setup, _ => true);
        handle.Setup<bool>("isMac").SetResult(false);
        _service = Services.GetRequiredService<IBitCommandPaletteService>();
    }

    [TestMethod]
    public void The_commands_are_registered_while_the_component_is_rendered()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save", "print")));

        Assert.IsNotNull(_service.Find("save"));
        Assert.IsNotNull(_service.Find("print"));
        Assert.AreEqual(string.Empty, cut.Markup.Trim());
    }

    [TestMethod]
    public async Task The_palette_lists_the_registered_commands()
    {
        Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save", "print")));
        var palette = Context.Render<BitCommandPalette>();

        await palette.InvokeAsync(() => _service.OpenAsync());

        palette.WaitForAssertion(() =>
            AssertSequence.AreEqual(["save", "print"], palette.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task The_commands_are_removed_with_the_component()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save")));
        _service.Register(BitCommandPaletteCmd.New("Layout command").Id("layout").Build());

        await cut.InvokeAsync(() => cut.Instance.Dispose());

        Assert.IsNull(_service.Find("save"));
        // Only its own: the rest of the registry stays.
        Assert.IsNotNull(_service.Find("layout"));
    }

    [TestMethod]
    public void The_same_collection_handed_again_keeps_its_registration()
    {
        var commands = Commands("save");
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, commands));

        var changes = 0;
        _service.CommandsChanged += () => changes++;

        cut.Render(p => p.Add(x => x.Commands, commands));

        Assert.AreEqual(0, changes);
        Assert.IsNotNull(_service.Find("save"));
    }

    [TestMethod]
    public void Another_collection_swaps_the_registration()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save", "print")));

        cut.Render(p => p.Add(x => x.Commands, Commands("print", "share")));

        Assert.IsNull(_service.Find("save"));
        Assert.IsNotNull(_service.Find("print"));
        Assert.IsNotNull(_service.Find("share"));
    }

    [TestMethod]
    public void A_collection_rebuilt_with_a_changed_command_replaces_it()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, [BitCommandPaletteCmd.New("Show sidebar").Id("sidebar").Build()]));

        cut.Render(p => p.Add(x => x.Commands, [BitCommandPaletteCmd.New("Hide sidebar").Id("sidebar").Build()]));

        Assert.AreEqual("Hide sidebar", _service.Find("sidebar")!.Title);
        Assert.AreEqual(1, _service.Commands.Count(c => c.Id == "sidebar"));
    }

    [TestMethod]
    public void No_collection_registers_nothing_and_takes_the_last_one_away()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, (IEnumerable<BitCommandPaletteCommand>?)null));

        Assert.IsEmpty(_service.Commands);

        cut.Render(p => p.Add(x => x.Commands, Commands("save")));
        Assert.IsNotNull(_service.Find("save"));

        cut.Render(p => p.Add(x => x.Commands, (IEnumerable<BitCommandPaletteCommand>?)null));
        Assert.IsNull(_service.Find("save"));
    }

    [TestMethod]
    public async Task Two_components_keep_their_registrations_apart()
    {
        var first = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save")));
        Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("share")));

        await first.InvokeAsync(() => first.Instance.Dispose());

        Assert.IsNull(_service.Find("save"));
        Assert.IsNotNull(_service.Find("share"));
    }

    [TestMethod]
    public async Task A_component_disposed_twice_takes_nothing_else_away()
    {
        var cut = Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save")));

        await cut.InvokeAsync(() => cut.Instance.Dispose());
        Context.Render<BitCommandPaletteCommands>(p => p.Add(x => x.Commands, Commands("save")));
        await cut.InvokeAsync(() => cut.Instance.Dispose());

        Assert.IsNotNull(_service.Find("save"));
    }

    private static BitCommandPaletteCommand[] Commands(params string[] ids)
        => ids.Select(id => BitCommandPaletteCmd.New(char.ToUpperInvariant(id[0]) + id[1..]).Id(id).Build()).ToArray();
}
