using System.Security.Claims;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.TestSupport;

public static class MembershipReadContract
{
    private static BsyncCallContext User(string? name) => new(new ClaimsPrincipal(new ClaimsIdentity(
        name is null ? [] : [new Claim(ClaimTypes.Name, name)], "test")), "team");

    public static async Task VerifyAsync(IBsyncDocumentReader<Note> reader, IBsyncPublisher<Note> publisher)
    {
        for (var i = 0; i < 5; i++) await publisher.UpsertAsync("team", new Note { Id = "a-hidden-" + i, Body = "bob" });
        await publisher.UpsertAsync("team", new Note { Id = "b-visible", Body = "alice" });
        await publisher.UpsertAsync("team", new Note { Id = "c-visible", Body = "alice" });
        Assert.IsNull(await reader.GetAsync(User("alice"), "a-hidden-0"));
        Assert.IsNull(await reader.GetAsync(User("bob"), "b-visible"));
        Assert.IsNull(await reader.GetAsync(User(null), "b-visible"));
        Assert.IsEmpty(await reader.ListAsync(User(null), 10));
        Assert.IsEmpty(await reader.ListAsync(User("Alice"), 10));
        Assert.IsEmpty(await reader.ListAsync(User("alice "), 10));
        Assert.AreSequenceEqual(new[] { "b-visible", "c-visible" }, (await reader.ListAsync(User("alice"), 2)).Select(d => d.Document.Id));
        Assert.AreEqual("c-visible", Assert.ContainsSingle(await reader.ListAsync(User("alice"), 2, "b-visible")).Document.Id);
        await publisher.UpsertAsync("team", new Note { Id = "b-visible", Body = "bob" });
        Assert.IsNull(await reader.GetAsync(User("alice"), "b-visible"));
        Assert.AreEqual("c-visible", Assert.ContainsSingle(await reader.ListAsync(User("alice"), 2)).Document.Id);
        await publisher.DeleteAsync("team", "c-visible");
        Assert.IsTrue((await reader.GetAsync(User("alice"), "c-visible"))!.Document.Deleted);
        Assert.IsNull(await reader.GetAsync(User("bob"), "c-visible"));
        Assert.IsEmpty(await reader.ListAsync(User("alice"), 2));
    }
}
