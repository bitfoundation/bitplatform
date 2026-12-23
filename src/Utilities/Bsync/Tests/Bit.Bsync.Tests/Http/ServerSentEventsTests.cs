using System.Net;
using System.Text;
using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Protocol §8: hint and page streams are Server-Sent Events, read as the specification defines them, so an event whose
/// data spans several <c>data:</c> lines arrives whole (joined with line feeds).
/// </summary>
[TestClass]
public sealed class ServerSentEventsTests
{
    private static List<(string Event, string Data)> Read(params string[] lines)
    {
        var reader = new BsyncServerSentEvents();
        var events = new List<(string, string)>();
        foreach (var line in lines)
        {
            if (reader.Read(line) is { } completed)
            {
                events.Add(completed);
            }
        }

        return events;
    }

    [TestMethod(DisplayName = "§8: data lines of one event are joined with line feeds; one leading space is removed")]
    public void DataLinesAreJoined()
    {
        CollectionAssert.AreEqual(
            new[] { ("page", "{\"a\":\n1}"), ("message", "  two"), ("hint", "notes") },
            Read("event: page", "data: {\"a\":", "data: 1}", "", "data:   two", "", "event:hint", "data:notes", "").ToArray());
    }

    [TestMethod(DisplayName = "§8: comments, unknown fields and events without data dispatch nothing")]
    public void CommentsAndEmptyEventsAreSkipped()
    {
        Assert.IsEmpty(Read(": keep-alive", "", "event: resync", "id: 7", "retry: 10", "", ""));
        CollectionAssert.AreEqual(new[] { ("message", "") }, Read("data", "").ToArray());
    }

    [TestMethod(DisplayName = "C2 §8: a page whose JSON spans several data lines answers the pull it was streamed for")]
    public async Task MultiLinePageIsDelivered()
    {
        var types = SyncTestHost.Json;
        var request = new BsyncPullRequest(BsyncCheckpoint.Start, 10);
        var since = JsonSerializer.SerializeToNode(request, types.PullRequest)!["checkpoint"]?.ToJsonString() ?? "null";
        var stream = $"event: page\ndata: {{\"collection\": \"notes\",\ndata:  \"since\": {since},\ndata:  \"result\": {{ \"changes\": [] }} }}\n\n";
        var batch = new BsyncHttpPullBatch(new HttpClient(new Streaming(stream)) { BaseAddress = new Uri("http://localhost/") }, SyncTestHost.SchemaId);
        batch.Remember("notes", request, types.PullRequest);

        var (changes, subscription) = batch.Listen("notes");
        using (subscription)
        {
            Assert.IsTrue(await changes.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
        }

        var page = batch.TakePage("notes", request, types.PullRequest);
        Assert.IsNotNull(page);
        Assert.AreEqual(JsonValueKind.Array, page.Value.GetProperty("changes").ValueKind);
    }

    private sealed class Streaming(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") });
    }
}
