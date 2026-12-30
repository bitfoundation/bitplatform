using Microsoft.Extensions.Logging;

namespace Bit.Belemetry.Tests.Pipeline;

[TestClass]
public class BelemetryPrivacyTests
{
    private static BelemetryPrivacy Create(Action<BelemetryPrivacyOptions>? configure = null)
    {
        var options = new BelemetryPrivacyOptions();
        configure?.Invoke(options);
        return new BelemetryPrivacy(options);
    }

    [TestMethod]
    public void RedactsSensitiveQueryParameters_CaseInsensitively()
    {
        var privacy = Create();
        Assert.AreEqual("https://x.test/p?TOKEN=REDACTED&page=2&api_key=REDACTED&flag",
            privacy.RedactUrl("https://x.test/p?TOKEN=abc&page=2&api_key=s3cr3t&flag"));
        Assert.AreEqual("https://x.test/p?access%5Ftoken=REDACTED", privacy.RedactUrl("https://x.test/p?access%5Ftoken=abc"));
    }

    [TestMethod]
    public void StripsFragmentByDefault_AndRedactsTokenFragmentsWhenKept()
    {
        Assert.AreEqual("https://x.test/cb", Create().RedactUrl("https://x.test/cb#access_token=abc"));
        Assert.AreEqual("https://x.test/cb#access_token=REDACTED&state=1",
            Create(o => o.StripFragment = false).RedactUrl("https://x.test/cb#access_token=abc&state=1"));
        Assert.AreEqual("https://x.test/cb#section", Create(o => o.StripFragment = false).RedactUrl("https://x.test/cb#section"));
    }

    [TestMethod]
    public void StripsQueryString()
    {
        Assert.AreEqual("https://x.test/p", Create(o => o.StripQueryString = true).RedactUrl("https://x.test/p?a=1#f"));
    }

    [TestMethod]
    public void ScrubsPatterns()
    {
        var privacy = Create();
        Assert.AreEqual("contact [email] now", privacy.Scrub("contact jane.doe+x@example.co.uk now"));
        Assert.AreEqual("token [jwt] end", privacy.Scrub("token eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc-_DEF end"));
        Assert.AreEqual("Authorization: Bearer [token]", privacy.Scrub("Authorization: Bearer abc.DEF-123~+/=="));
        Assert.AreEqual("card [card] ok", privacy.Scrub("card 4111 1111 1111 1111 ok"));
        Assert.AreEqual("card [card]", privacy.Scrub("card 4111-1111-1111-1111"));
        Assert.AreEqual("from [ip]:80", privacy.Scrub("from 192.168.10.1:80"));
    }

    [TestMethod]
    public void LeavesNonMatchesAlone()
    {
        var privacy = Create();
        Assert.AreEqual("order 4111111111111112 failed", privacy.Scrub("order 4111111111111112 failed"), "Not Luhn-valid.");
        Assert.AreEqual("System.Private.CoreLib, Version=10.0.0.0, Culture=neutral", privacy.Scrub("System.Private.CoreLib, Version=10.0.0.0, Culture=neutral"));
        Assert.AreEqual("version 1.2.3 released", privacy.Scrub("version 1.2.3 released"));
        Assert.AreEqual("a@b", privacy.Scrub("a@b"));
        Assert.AreEqual("jane@example.com", Create(o => o.ScrubPatterns = false).Scrub("jane@example.com"));
    }

    [TestMethod]
    public void Luhn()
    {
        Assert.IsTrue(BelemetryPrivacy.IsLuhnValid("4111111111111111"));
        Assert.IsTrue(BelemetryPrivacy.IsLuhnValid("5500 0000 0000 0004"));
        Assert.IsFalse(BelemetryPrivacy.IsLuhnValid("4111111111111112"));
        Assert.IsFalse(BelemetryPrivacy.IsLuhnValid("0000"), "Too short.");
        Assert.IsFalse(BelemetryPrivacy.IsLuhnValid("41111111a1111111"));
    }

    [TestMethod]
    public void AnAllZeroId_IsNoCardNumber()
    {
        // ASP.NET Core's logging scope gives every request without a parent "ParentId": "0000000000000000", which passes
        // the Luhn checksum.
        var privacy = Create();
        Assert.AreEqual("0000000000000000", privacy.Scrub("0000000000000000"));
        Assert.AreEqual("8888888888888888 0412345678901233", privacy.Scrub("8888888888888888 0412345678901233"), "One repeated digit, or a leading 0.");
        Assert.AreEqual("[card]", privacy.Scrub("4111111111111111"));
        Assert.IsTrue(BelemetryPrivacy.IsLuhnValid("0000000000000000"));
        Assert.IsFalse(BelemetryPrivacy.IsCardNumber("0000000000000000"));
        Assert.IsTrue(BelemetryPrivacy.IsLuhnValid("8888888888888888") && BelemetryPrivacy.IsLuhnValid("0412345678901233"), "Both pass the checksum.");

        var log = Records.Log("Request starting");
        log.Attributes.Set("ParentId", "0000000000000000");
        privacy.Apply(log);
        Assert.AreEqual("0000000000000000", log.Attributes["ParentId"]);
    }

    [TestMethod]
    public void RedactsTheUrlsInALogBody_AndTheQueryStringAndUriOfFrameworkLogs()
    {
        // ASP.NET Core's request logs and HttpClient's carry the query string the span's url.query redacts.
        var privacy = Create();
        var log = Records.Log("Request starting HTTP/1.1 GET http://localhost:5000/orders?token=abc&page=2&sessionId=7 - - -");
        log.Attributes.Set("QueryString", "?token=abc&page=2").Set("Uri", "https://api.test/v1?api_key=k&q=1").Set("Path", "/orders");

        privacy.Apply(log);

        Assert.AreEqual("Request starting HTTP/1.1 GET http://localhost:5000/orders?token=REDACTED&page=2&sessionId=7 - - -", log.Body);
        Assert.AreEqual("?token=REDACTED&page=2", log.Attributes["QueryString"]);
        Assert.AreEqual("https://api.test/v1?api_key=REDACTED&q=1", log.Attributes["Uri"]);
        Assert.AreEqual("/orders", log.Attributes["Path"]);

        var stripped = Records.Log("GET https://x.test/a?token=abc");
        stripped.Attributes.Set("QueryString", "?token=abc");
        Create(o => o.StripQueryString = true).Apply(stripped);
        Assert.AreEqual("GET https://x.test/a", stripped.Body);
        Assert.IsFalse(stripped.Attributes.Contains("QueryString"));
    }

    [TestMethod]
    public void CleansALogBodyInOnePass_KeepingTheHostOfItsUrls()
    {
        // A URL in a body keeps its host, as a URL attribute does; the text around it is scrubbed. Matches the script.
        var privacy = Create();
        var log = Records.Log("GET http://10.0.0.5:5000/api/10.1.2.3?token=x&email=a@b.io from 10.0.0.9, then http://10.0.0.6/health");

        privacy.Apply(log);

        Assert.AreEqual("GET http://10.0.0.5:5000/api/[ip]?token=REDACTED&email=REDACTED from [ip], then http://10.0.0.6/health", log.Body);

        const string clean = "Request finished in 3 ms - https://x.test/a";
        Assert.AreSame(clean, privacy.CleanBody(clean), "Nothing changed: the same instance.");
    }

    [TestMethod]
    public void CleansEachUrlOfALogBody_CommaSeparated_WithApostrophes_OrRelative()
    {
        // The same cases as the script's tests.
        var privacy = Create();

        Assert.AreEqual("GET https://a.test/x?page=1,https://b.test/y?token=REDACTED", privacy.CleanBody("GET https://a.test/x?page=1,https://b.test/y?token=2"),
                        "A comma before another URL ends the first: the second's query is redacted on its own.");
        Assert.AreEqual("ids https://a.test/x?ids=1,2&token=REDACTED", privacy.CleanBody("ids https://a.test/x?ids=1,2&token=3"), "A comma in a query is part of it.");

        Assert.AreEqual("Fetched https://x.test/books/O'Reilly?token=REDACTED&page=2", privacy.CleanBody("Fetched https://x.test/books/O'Reilly?token=abc&page=2"),
                        "An apostrophe inside a URL does not end it.");
        Assert.AreEqual("Fetched https://x.test/books/O'Reilly", Create(o => o.StripQueryString = true).CleanBody("Fetched https://x.test/books/O'Reilly?token=abc"));
        Assert.AreEqual("url 'https://x.test/a?token=REDACTED' and 'https://x.test/b?code=REDACTED'", privacy.CleanBody("url 'https://x.test/a?token=1' and 'https://x.test/b?code=2'"),
                        "An apostrophe that opened a URL ends it.");

        Assert.AreEqual("Redirecting to /callback?code=REDACTED&state=1", privacy.CleanBody("Redirecting to /callback?code=abc&state=1"));
        Assert.AreEqual("GET https://x.test/a?token=REDACTED then /b?api_key=REDACTED&page=2 path=/c?secret=REDACTED",
                        privacy.CleanBody("GET https://x.test/a?token=1 then /b?api_key=k&page=2 path=/c?secret=s"));

        var word = new string('a', 50);
        Assert.AreEqual($"{word}https://x.test/a?token=REDACTED 7https://x.test/a?token=REDACTED", privacy.CleanBody($"{word}https://x.test/a?token=1 7https://x.test/a?token=2"), "Right after a word or a digit.");

        const string question = "Are you sure? and/or?x=1 1/2?";
        Assert.AreSame(question, privacy.CleanBody(question), "No path: a question mark alone, or a slash inside a word.");
    }

    [TestMethod]
    public void RedactsTheUrlsInAnExceptionsTextAndASpansStatus_AFrameKeepingItsLineAndColumn()
    {
        // The same cases as the script's tests.
        const string stack = "Error: no answer from /b?code=REDACTED\n"
                             + "    at HTMLButtonElement.onclick (https://x.test/confirm?token=REDACTED:12:34)\n"
                             + "    at eval (eval at run (https://x.test/confirm?page=2&token=REDACTED:5:6), <anonymous>:1:1)\n"
                             + "run@http://10.0.0.5:5000/app.js?v=2:7:8\n"
                             + "    at https://x.test/app.js:9:10\n"
                             + "    at old (https://x.test/confirm?token=REDACTED:12)";
        var privacy = Create();
        var log = Records.Log("failed");
        log.Attributes.Set("exception.message", "GET https://x.test/a?token=abc from 10.0.0.9 failed")
            .Set("exception.stacktrace", stack.Replace("code=REDACTED", "code=1", StringComparison.Ordinal).Replace("token=REDACTED", "token=abc", StringComparison.Ordinal));

        privacy.Apply(log);

        Assert.AreEqual("GET https://x.test/a?token=REDACTED from [ip] failed", log.Attributes["exception.message"]);
        Assert.AreEqual(stack, log.Attributes["exception.stacktrace"]);

        privacy.Apply(log);
        Assert.AreEqual(stack, log.Attributes["exception.stacktrace"], "A relayed browser record goes through the rules twice.");

        var span = Records.Span();
        span.StatusMessage = "GET https://x.test/a?token=abc:12:34";
        span.Events.Add(new BelemetrySpanEvent { Name = "exception", Attributes = new BelemetryAttributes().Set("exception.message", "/b?code=1") });
        Create(o => o.ScrubPatterns = false).Apply(span);
        Assert.AreEqual("GET https://x.test/a?token=REDACTED", span.StatusMessage);
        Assert.AreEqual("/b?code=REDACTED", span.Events[0].Attributes["exception.message"]);
    }

    [TestMethod]
    public void RedactsABearerTokenAfterASpaceInAUrl()
    {
        // The same cases as the script's tests.
        var privacy = Create();

        Assert.AreEqual("GET https://x.test/a?note=Bearer [token] failed", privacy.CleanBody("GET https://x.test/a?note=Bearer abc.DEF-123 failed"));
        Assert.AreEqual("GET https://x.test/a?token=REDACTED [token]", privacy.CleanBody("GET https://x.test/a?token=Bearer abc.DEF-123"));
        Assert.AreEqual("Bearer https://x.test/a?token=REDACTED", privacy.CleanBody("Bearer https://x.test/a?token=abc"), "A URL after the word is still redacted as one.");

        // So is a relative one: its path is no token, and without it the rest is no URL to redact.
        Assert.AreEqual("Bearer /callback?code=REDACTED", privacy.CleanBody("Bearer /callback?code=abc"));
        Assert.AreEqual("Bearer [token]/cb?code=REDACTED", privacy.CleanBody("Bearer redirect=/cb?code=abc"));
        Assert.AreEqual("token_type=Bearer\n/cb?code=REDACTED", privacy.CleanBody("token_type=Bearer\n/cb?code=abc"));
        Assert.AreEqual("/a?type=Bearer [token]/cb?code=REDACTED", privacy.CleanBody("/a?type=Bearer redirect=/cb?code=abc"));
        Assert.AreEqual("/a?type=Bearer\n    at f (https://x.test/a.js:1:2)", privacy.CleanBody("/a?type=Bearer\n    at f (https://x.test/a.js:1:2)"), "The next line holds no token.");
        Assert.AreEqual("/a?type=Bearer abc", Create(o => o.ScrubPatterns = false).CleanBody("/a?type=Bearer abc"));
    }

    [TestMethod]
    [DataRow("next=https://y.test/a?token=abc&page=2", "next=https://y.test/a?token=REDACTED&page=2")]
    [DataRow("next=https://y.test/a?x=1?token=abc", "next=https://y.test/a?x=1?token=REDACTED")]
    [DataRow("returnUrl=%2Fcallback%3Fcode%3Dabc%26state%3D1&page=2", "returnUrl=%2Fcallback%3Fcode%3DREDACTED%26state%3D1&page=2")]
    [DataRow("returnUrl=%2fcallback%3fstate%3d1%26code%3dabc", "returnUrl=%2fcallback%3fstate%3d1%26code%3dREDACTED")]
    [DataRow("a=%2Fb%3Fnext%3D%252Fc%253Ftoken%253Dabc%2526x%253D1%26y%3D2", "a=%2Fb%3Fnext%3D%252Fc%253Ftoken%253DREDACTED%2526x%253D1%26y%3D2")]
    [DataRow("next=%2Fcb%23access%255Ftoken%3Dabc", "next=%2Fcb%23access%255Ftoken%3DREDACTED")]
    [DataRow("token=a?b=1%26c%3D2&page=2", "token=REDACTED&page=2")]
    [DataRow("q=what%3F&r=50%25&s=a%3Db", "q=what%3F&r=50%25&s=a%3Db")]
    [DataRow("returnUrl=%2Fcb%3Fcode%3Dab%23cd%26state%3D1&page=2", "returnUrl=%2Fcb%3Fcode%3DREDACTED%26state%3D1&page=2")]
    public void RedactsTheUrlsThatParametersHold(string query, string expected)
    {
        // The same cases as the script's tests.
        var privacy = Create();

        Assert.AreEqual("https://x.test/p?" + expected, privacy.RedactUrl("https://x.test/p?" + query));
        Assert.AreEqual("GET /p?" + expected + " failed", privacy.CleanBody("GET /p?" + query + " failed"));
        var log = Records.Log();
        log.Attributes.Set("url.query", query);
        privacy.Apply(log);
        privacy.Apply(log);
        Assert.AreEqual(expected, log.Attributes["url.query"], "A relayed browser record goes through the rules twice.");
    }

    [TestMethod]
    [DataRow("/login/%2Fcb%3Fcode%3Dabc%26state%3D1", "/login/%2Fcb%3Fcode%3DREDACTED%26state%3D1")]
    [DataRow("/go/https%3a%2f%2fy.test%2fa%3ftoken%3dabc", "/go/https%3a%2f%2fy.test%2fa%3ftoken%3dREDACTED")]
    [DataRow("/a/%252Fcb%253Fcode%253Dabc", "/a/%252Fcb%253Fcode%253DREDACTED")]
    [DataRow("/a/%2Fcb%23access_token%3Dabc", "/a/%2Fcb%23access_token%3DREDACTED")]
    [DataRow("/token%3Dabc/50%25/caf%C3%A9%20x", "/token%3Dabc/50%25/caf%C3%A9%20x")]
    public void RedactsTheUrlsThatAPathHolds(string path, string expected)
    {
        // The same cases as the script's tests.
        var privacy = Create();
        var log = Records.Log($"GET https://x.test{path} then {path} failed");
        log.Attributes.Set("url.full", $"https://x.test{path}?token=abc").Set("url.path", path).Set("url.template", path).Set("RequestPath", path)
            .Set("Path", Uri.UnescapeDataString(path)).Set("http.target", path);
        var span = Records.Span(name: "GET " + path);

        for (var i = 0; i < 2; i++)
        {
            privacy.Apply(log);
            privacy.Apply(span);
            Assert.AreEqual($"GET https://x.test{expected} then {expected} failed", log.Body);
            Assert.AreEqual($"https://x.test{expected}?token=REDACTED", log.Attributes["url.full"]);
            Assert.AreEqual(expected, log.Attributes["url.path"]);
            Assert.AreEqual(expected, log.Attributes["url.template"]);
            Assert.AreEqual(expected, log.Attributes["RequestPath"]);
            Assert.AreEqual(Uri.UnescapeDataString(expected), log.Attributes["Path"], "Decoded, as ASP.NET Core logs it.");
            Assert.AreEqual(expected, log.Attributes["http.target"]);
            Assert.AreEqual("GET " + expected, span.Name);
        }
    }

    [TestMethod]
    [DataRow("next=https://jane:pw@10.0.0.5/a&x=1@2", "next=https://10.0.0.5/a&x=1@2")]
    [DataRow("next=https%3A%2F%2Fjane%3Apw%4010.0.0.5%2Fa%26x%3D1%402", "next=https%3A%2F%2F10.0.0.5%2Fa%26x%3D1%402")]
    [DataRow("next=https%253a%252f%252fjane%253apw%2540y.test", "next=https%253a%252f%252fy.test")]
    [DataRow("next=https:%2F%2Fjane:pw%40y.test%2Fa", "next=https:%2F%2Fy.test%2Fa")]
    [DataRow("next=https%3A//jane%3Apw%40y.test/a", "next=https%3A//y.test/a")]
    [DataRow("next=https://jane:p%2Fw@y.test/a", "next=https://y.test/a")]
    [DataRow("next=https%3A%2F%2Fjane%3Ap%252Fw%40y.test%2Fa", "next=https%3A%2F%2Fy.test%2Fa")]
    [DataRow("next=https%3A%2F%2Fjane%3Ap%2526w%40y.test%2Fa", "next=https%3A%2F%2Fy.test%2Fa")]
    [DataRow("next=https%3A%2F%2Fjane%3Ap%26w%40y.test%2Fa", "next=https%3A%2F%2Fy.test%2Fa")]
    [DataRow("next=https%253A%252F%252Fjane%253Ap%252523w%2540y.test", "next=https%253A%252F%252Fy.test")]
    [DataRow("next=https%3A%2F%2Fjane%3Ap%253Ftoken%253Dw%40y.test%2Fa", "next=https%3A%2F%2Fy.test%2Fa")]
    [DataRow("text=https%3A%2F%2Fy.test%20via%20%40jane", "text=https%3A%2F%2Fy.test%20via%20%40jane")]
    [DataRow("text=https%3A%2F%2Fy.test+via+%40jane", "text=https%3A%2F%2Fy.test+via+%40jane")]
    [DataRow("next=https%3A%2F%2Fy.test%2Fusers%2F@jane", "next=https%3A%2F%2Fy.test%2Fusers%2F@jane")]
    [DataRow("next=https%3A%2F%2Fy.test&by=@jane", "next=https%3A%2F%2Fy.test&by=@jane")]
    public void DropsTheCredentialsOfTheUrlsThatAUrlHolds(string query, string expected)
    {
        // The same cases as the script's tests.
        var privacy = Create(o => o.ScrubPatterns = false);
        var log = Records.Log($"GET /p?{query} failed");
        log.Attributes.Set("url.full", "https://x.test/p?" + query).Set("url.query", query).Set("url.path", "/p/" + query);

        privacy.Apply(log);

        Assert.AreEqual($"GET /p?{expected} failed", log.Body);
        Assert.AreEqual("https://x.test/p?" + expected, log.Attributes["url.full"]);
        Assert.AreEqual(expected, log.Attributes["url.query"]);
        Assert.AreEqual("/p/" + expected, log.Attributes["url.path"]);
    }

    [TestMethod]
    public void RedactsAValueWithANumberSignInIt_Whole()
    {
        // The same cases as the script's tests.
        var log = Records.Log();
        log.Attributes.Set("url.query", "password=pa#ss&x=1").Set("QueryString", "?password=pa#ss&x=1").Set("url.full", "https://x.test/a#access_token=abc#def&x=1");

        Create(o => o.StripFragment = false).Apply(log);

        Assert.AreEqual("password=REDACTED&x=1", log.Attributes["url.query"]);
        Assert.AreEqual("?password=REDACTED&x=1", log.Attributes["QueryString"]);
        Assert.AreEqual("https://x.test/a#access_token=REDACTED&x=1", log.Attributes["url.full"]);
    }

    [TestMethod]
    [DataRow("Process order #42", "Process order #42")]
    [DataRow("OrderService#Process", "OrderService#Process")]
    [DataRow("C# script 1.2.3.4", "C# script 1.2.3.4")]
    [DataRow("#general post", "#general post")]
    [DataRow("50% of #7", "50% of #7")]
    [DataRow("GET /cb#access_token=abc&x=1", "GET /cb#access_token=REDACTED&x=1")]
    [DataRow("GET https://x.test/a#access_token=abc", "GET https://x.test/a")]
    public void ANumberSignMakesNoUrlOfASpansName(string name, string expected)
    {
        var span = Records.Span(name: name);

        Create().Apply(span);

        Assert.AreEqual(expected, span.Name);
    }

    [TestMethod]
    public void ScrubsARelativeUrlWhoseParameterHoldsAnAbsoluteOne()
    {
        // The same case as the script's tests: the "://" is not this URL's, which has no host to keep.
        Assert.AreEqual("GET /u/[email]?next=https://y.test/a", Create().CleanBody("GET /u/jane@example.com?next=https://y.test/a"));
    }

    [TestMethod]
    [DataRow("é")]
    [DataRow("آدرس")]
    [DataRow("地址")]
    public void ScrubsAValueRightNextToANonAsciiLetter(string word)
    {
        // The same cases as the script's tests: such a letter ends a word there.
        var privacy = Create();

        Assert.AreEqual($"{word}[ip]{word}", privacy.Scrub($"{word}10.1.2.3{word}"));
        Assert.AreEqual($"{word}[card]{word}", privacy.Scrub($"{word}4111 1111 1111 1111{word}"));
        Assert.AreEqual($"{word}Bearer [token]{word}", privacy.Scrub($"{word}Bearer abc.DEF{word}"));
        Assert.AreEqual($"{word}[jwt]{word}", privacy.Scrub($"{word}eyJhbGci.eyJzdWIi.c2ln{word}"));
        Assert.AreEqual($"/a?q={word}Bearer [token]", privacy.CleanBody($"/a?q={word}Bearer abc.DEF"));
        Assert.AreEqual("v10.1.2.3 _10.1.2.3 10.1.2.3x", privacy.Scrub("v10.1.2.3 _10.1.2.3 10.1.2.3x"), "An ASCII one does not.");
    }

    [TestMethod]
    public void KeepsAPositionInAStackFrameOnly()
    {
        // The same cases as the script's tests.
        var privacy = Create();

        Assert.AreEqual("Error: GET https://x.test/a?token=REDACTED\n    at f (https://x.test/a?token=REDACTED:1:2)",
                        privacy.CleanBody("Error: GET https://x.test/a?token=abc:123456\n    at f (https://x.test/a?token=abc:1:2)"), "In the message, the digits are the token's.");
        Assert.AreEqual("f@https://x.test/a?token=REDACTED:1:2\n@blob:https://x.test/b?token=REDACTED:3:4", privacy.CleanBody("f@https://x.test/a?token=abc:1:2\n@blob:https://x.test/b?token=abc:3:4"));
        Assert.AreEqual("    at f (https://x.test/card:[card])", privacy.CleanBody("    at f (https://x.test/card:4111111111111111)"), "Too long for a line.");
    }

    [TestMethod]
    [DataRow("at checkout received https://x.test/a?token=abc:12:34", "at checkout received https://x.test/a?token=REDACTED")]
    [DataRow("at checkout received (https://x.test/a?token=abc:12:34)", "at checkout received (https://x.test/a?token=REDACTED")]
    [DataRow("at https://x.test/a?token=abc:123456", "at https://x.test/a?token=REDACTED")]
    [DataRow("    at async https://x.test/a?token=abc:1:2", "    at async https://x.test/a?token=REDACTED:1:2")]
    [DataRow("    at async Object.f [as g] (https://x.test/a?token=abc:1:2)", "    at async Object.f [as g] (https://x.test/a?token=REDACTED:1:2)")]
    [DataRow("    at new Foo (https://x.test/a?token=abc:1:2)", "    at new Foo (https://x.test/a?token=REDACTED:1:2)")]
    [DataRow("    at eval (eval at f (https://x.test/a?token=abc:1:2), <anonymous>:3:4)", "    at eval (eval at f (https://x.test/a?token=REDACTED:1:2), <anonymous>:3:4)")]
    public void ALineThatStartsWithAt_IsAFrameByItsShape(string text, string expected)
    {
        // The same cases as the script's tests.
        Assert.AreEqual(expected, Create().CleanBody(text));
    }

    [TestMethod]
    [DataRow("GET /p?note=Bearer\nabc.DEF-123 failed", "GET /p?note=Bearer [token] failed")]
    [DataRow("GET /p?note=Bearer\r\n  abc.DEF-123", "GET /p?note=Bearer [token]")]
    [DataRow("/a?type=Bearer\r\n   at Foo.Bar()", "/a?type=Bearer\r\n   at Foo.Bar()")]
    [DataRow("/a?type=Bearer\r\n ---> System.Exception: x", "/a?type=Bearer\r\n ---> System.Exception: x")]
    [DataRow("/a?type=Bearer\nf@https://x.test/a.js:1:2", "/a?type=Bearer\nf@https://x.test/a.js:1:2")]
    [DataRow("/a?type=Bearer\nsetTimeout handler*@blob:https://x.test/a.js:1:2", "/a?type=Bearer\nsetTimeout handler*@blob:https://x.test/a.js:1:2")]
    public void ABearerTokenOnTheLineAfterAUrl_IsScrubbed_AFrameIsNot(string text, string expected)
    {
        // The same cases as the script's tests.
        Assert.AreEqual(expected, Create().CleanBody(text));
        Assert.AreSame(text, Create(o => o.ScrubPatterns = false).CleanBody(text));
    }

    [TestMethod]
    [DataRow("a%26b=secret&x=1", "a%26b=REDACTED&x=1")]
    [DataRow("x=1&api%3Dkey=secret%26y&z=2", "x=1&api%3Dkey=REDACTED&z=2")]
    [DataRow("what%3f=secret", "what%3f=REDACTED")]
    [DataRow("next=%2Fcb%3Fx%3D1%26a%2526b%3Dsecret%26y%3D2", "next=%2Fcb%3Fx%3D1%26a%2526b%3DREDACTED%26y%3D2")]
    [DataRow("a%26c=1&b=2&%26=3", "a%26c=1&b=2&%26=3")]
    public void AConfiguredNameCanHoldADelimiter(string query, string expected)
    {
        // The same cases as the script's tests.
        var privacy = Create(o => o.RedactQueryParameters.AddRange(["a&b", "api=key", "what?"]));

        Assert.AreEqual("https://x.test/p?" + expected, privacy.RedactUrl("https://x.test/p?" + query));
        Assert.AreEqual("GET /p?" + expected + " failed", privacy.CleanBody("GET /p?" + query + " failed"));
    }

    [TestMethod]
    public void KeepsAUrlInATextAsGiven_WithoutItsCredentials()
    {
        // The same cases as the script's tests.
        var privacy = Create(o => o.ScrubPatterns = false);

        Assert.AreEqual("at webpack-internal:///./a.js?q=é&token=REDACTED:1:2", privacy.CleanBody("at webpack-internal:///./a.js?q=é&token=abc:1:2"));
        Assert.AreEqual("GET https://x.test:port/a?token=REDACTED", privacy.CleanBody("GET https://x.test:port/a?token=abc"), "One no parser accepts.");
        Assert.AreEqual("GET https://x.test/a", privacy.CleanBody("GET https://jane:pw@x.test/a"));
    }

    [TestMethod]
    public void RedactsAnArrayOfExceptionTexts()
    {
        var log = Records.Log("failed");
        log.Attributes.Set("exception.message", new[] { "GET https://x.test/a?token=abc", "plain" });

        Create().Apply(log);

        CollectionAssert.AreEqual(new[] { "GET https://x.test/a?token=REDACTED", "plain" }, (string[])log.Attributes["exception.message"]!);
    }

    [TestMethod]
    public void AnAbsoluteUrlAfterAPathWithoutAQuery_IsStillOne()
    {
        // The same cases as the script's tests.
        var privacy = Create();

        Assert.AreEqual("50% /a=/b=http://10.0.0.5/c", privacy.CleanBody("50% /a=/b=http://10.0.0.5/c"));
        Assert.AreEqual("why? '/a' /b,/c?token=REDACTED", privacy.CleanBody("why? '/a' /b,/c?token=abc"));
        Assert.AreEqual("why? '/a/b'/c?token=REDACTED", privacy.CleanBody("why? '/a/b'/c?token=abc"));
        Assert.AreEqual("50% /u/[email] [ip]", privacy.CleanBody("50% /u/jane@example.com 10.0.0.9"), "The path itself is text.");
    }

    [TestMethod]
    [Timeout(10_000)]
    [DataRow("=/")]
    [DataRow("(/")]
    [DataRow("=/%25")]
    public void ALongRunOfPaths_IsReadInLinearTime(string path)
    {
        var text = string.Concat(Enumerable.Repeat(path, 200_000)) + " 50%";

        Assert.AreSame(text, Create().CleanBody(text));
    }

    [TestMethod]
    [Timeout(10_000)]
    public void ALongLineAfterABearerWord_IsReadInLinearTime()
    {
        var text = "/a?type=Bearer\n" + new string('*', 1_000_000);

        Assert.AreSame(text, Create().CleanBody(text));
    }

    [TestMethod]
    [Timeout(10_000)]
    public void ALongRunOfDottedText_IsReadInLinearTime()
    {
        var text = string.Concat(Enumerable.Repeat("a.", 2_000_000)) + "?";

        Assert.AreSame(text, Create().CleanBody(text));
    }

    [TestMethod]
    public void AppliesToSpansAndLogs()
    {
        var privacy = Create(o => o.BlockedAttributes.Add("secret.attr"));

        var span = Records.Span(name: "GET https://x.test/a?password=p");
        span.Attributes.Set("url.full", "https://x.test/a?code=1#frag").Set("page.referrer", "https://r.test/?email=a").Set("secret.attr", "x")
            .Set("exception.message", "user jane@example.com failed").Set("other", "jane@example.com");
        span.StatusMessage = "from 10.0.0.1";
        span.Events.Add(new BelemetrySpanEvent { Name = "e", Attributes = new BelemetryAttributes().Set("http.url", "https://x.test/?sig=abc") });

        privacy.Apply(span);

        Assert.AreEqual("GET https://x.test/a?password=REDACTED", span.Name);
        Assert.AreEqual("https://x.test/a?code=REDACTED", span.Attributes["url.full"]);
        Assert.AreEqual("https://r.test/?email=REDACTED", span.Attributes["page.referrer"]);
        Assert.IsFalse(span.Attributes.Contains("secret.attr"));
        Assert.AreEqual("user [email] failed", span.Attributes["exception.message"]);
        Assert.AreEqual("[email]", span.Attributes["other"], "Every string attribute is scrubbed, as the script scrubs them.");
        Assert.AreEqual("from [ip]", span.StatusMessage);
        Assert.AreEqual("https://x.test/?sig=REDACTED", span.Events[0].Attributes["http.url"]);

        var log = Records.Log("login by jane@example.com from 10.1.2.3");
        log.Attributes.Set("exception.stacktrace", "at X() Bearer abcdef");
        privacy.Apply(log);
        Assert.AreEqual("login by [email] from [ip]", log.Body);
        Assert.AreEqual("at X() Bearer [token]", log.Attributes["exception.stacktrace"]);
    }

    [TestMethod]
    public void ScrubsEveryStringAttribute_ButNotTheIdsOrTheCalledServer()
    {
        var log = Records.Log();
        log.Attributes.Set("Email", "jane@example.com")
            .Set("url.path", "/users/jane@example.com/orders")
            .Set("tags", new[] { "a@b.io", "plain" })
            .Set("count", 3)
            .Set("client.address", "10.1.2.3")
            .Set("server.address", "10.0.0.5")
            .Set("user_agent.original", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0.0.0 Safari/537.36")
            .Set("session.id", "4111111111111111")
            .Set("user.id", "jane@example.com")
            .Set("enduser.pseudo.id", "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc");

        Create().Apply(log);

        Assert.AreEqual("[email]", log.Attributes["Email"]);
        Assert.AreEqual("/users/[email]/orders", log.Attributes["url.path"]);
        CollectionAssert.AreEqual(new[] { "[email]", "plain" }, (string[])log.Attributes["tags"]!);
        Assert.AreEqual(3L, log.Attributes["count"]);
        Assert.AreEqual("[ip]", log.Attributes["client.address"], "The user's address is personal data.");
        Assert.AreEqual("10.0.0.5", log.Attributes["server.address"], "The server that was called is not.");
        Assert.AreEqual("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0.0.0 Safari/537.36", log.Attributes["user_agent.original"], "Its four-part versions are not addresses.");
        Assert.AreEqual("4111111111111111", log.Attributes["session.id"]);
        Assert.AreEqual("jane@example.com", log.Attributes["user.id"], "An id the app set with UserTracking consent is kept as set.");
        Assert.AreEqual("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc", log.Attributes["enduser.pseudo.id"]);
    }

    [TestMethod]
    public void RedactsTheValuesOfSensitiveNames_WholeKeyOrLastSegment()
    {
        // The same expectations as privacy.test.js.
        var log = Records.Log();
        log.Attributes.Set("Password", "hunter2").Set("user.password", "x").Set("http.request.header.authorization", new[] { "Basic abc" })
            .Set("http.response.header.set-cookie", "a=b").Set("auth.token", 42).Set("password_policy", "strict").Set("author.name", "Jane")
            .Set("session.id", "kept");

        Create().Apply(log);

        foreach (var key in new[] { "Password", "user.password", "http.request.header.authorization", "http.response.header.set-cookie", "auth.token" })
        {
            Assert.AreEqual("REDACTED", log.Attributes[key], key);
        }
        Assert.AreEqual("strict", log.Attributes["password_policy"], "Only a whole name or segment matches.");
        Assert.AreEqual("Jane", log.Attributes["author.name"]);
        Assert.AreEqual("kept", log.Attributes["session.id"]);

        var prefixed = Records.Log();
        prefixed.Attributes.Set("http.request.header.x-tenant", "t").Set("other.header", "h");
        Create(o => o.RedactedAttributes.Add("http.request.header.*")).Apply(prefixed);
        Assert.AreEqual("REDACTED", prefixed.Attributes["http.request.header.x-tenant"]);
        Assert.AreEqual("h", prefixed.Attributes["other.header"]);
    }

    [TestMethod]
    public void VersionNamedKeys_KeepTheirFourPartValues_ButNothingElse()
    {
        // The same expectations as privacy.test.js.
        var log = Records.Log();
        log.Attributes.Set("AppVersion", "1.2.0.0").Set("app.version", "10.0.0.1").Set("build_version", "2.0.0.5").Set("Versions", new[] { "1.0.0.0" })
            .Set("conversion", "1.2.3.4").Set("api.version", "jane@example.com 1.2.3.4");

        Create().Apply(log);

        Assert.AreEqual("1.2.0.0", log.Attributes["AppVersion"]);
        Assert.AreEqual("10.0.0.1", log.Attributes["app.version"]);
        Assert.AreEqual("2.0.0.5", log.Attributes["build_version"]);
        CollectionAssert.AreEqual(new[] { "[ip]" }, (string[])log.Attributes["Versions"]!, "Only a key ending in the word.");
        Assert.AreEqual("[ip]", log.Attributes["conversion"]);
        Assert.AreEqual("[email] 1.2.3.4", log.Attributes["api.version"], "The other patterns still apply.");
        Assert.IsTrue(BelemetryPrivacy.IsVersionKey("os.Version"));
        Assert.IsFalse(BelemetryPrivacy.IsVersionKey("aversion"));
    }

    [TestMethod]
    public void ARedactedName_WinsOverTheHostExemption_AndTheIdsAreOnlyEverBlocked()
    {
        // The script's order: blocked keys go, then the ids are left alone by every other rule, then redaction, then
        // the scrubbing exemptions.
        var log = Records.Log();
        log.Attributes.Set("user_agent.original", "Mozilla/5.0").Set("server.address", "10.0.0.5").Set("session.id", "s1").Set("user.id", "u1");

        Create(o =>
        {
            o.RedactedAttributes.Add("user_agent.original");
            o.RedactedAttributes.Add("session.id");
            o.BlockedAttributes.Add("user.id");
        }).Apply(log);

        Assert.AreEqual("REDACTED", log.Attributes["user_agent.original"]);
        Assert.AreEqual("10.0.0.5", log.Attributes["server.address"]);
        Assert.AreEqual("s1", log.Attributes["session.id"], "Consent governs the ids, not the redaction rules.");
        Assert.IsFalse(log.Attributes.TryGetValue("user.id", out _), "Blocking one is the operator's explicit choice, and wins.");
    }

    [TestMethod]
    public async Task AStructuredLogPassword_IsRedacted()
    {
        await using var host = TestHost.Create();
        var logger = host.StartLogging().CreateLogger("MyApp.Accounts");

        logger.LogInformation("Sign-in for {User} with {Password}", "jane", "hunter2");
        await host.FlushAsync();

        var log = host.Memory.Logs.Single();
        Assert.AreEqual("REDACTED", log.Attributes["Password"]);
        Assert.AreEqual("jane", log.Attributes["User"]);
        Assert.AreEqual("Sign-in for {User} with {Password}", log.Body, "The rendered message would carry the password.");
    }

    [TestMethod]
    public void AppliesToSpanLinks()
    {
        var privacy = Create(o => o.BlockedAttributes.Add("secret.attr"));
        var span = Records.Span();
        var link = new BelemetrySpanLink { TraceId = Records.LinkTraceId, SpanId = Records.LinkSpanId };
        link.Attributes.Set("password", "hunter2").Set("note", "jane@example.com").Set("secret.attr", "x");
        span.Links.Add(link);

        privacy.Apply(span);

        Assert.AreEqual("REDACTED", link.Attributes["password"]);
        Assert.AreEqual("[email]", link.Attributes["note"]);
        Assert.IsFalse(link.Attributes.Contains("secret.attr"));
    }

    [TestMethod]
    public void RedactsEveryUrlOfAnArray()
    {
        var attributes = new BelemetryAttributes()
            .Set("url.full", new[] { "https://x.test/a?token=abc", "https://x.test/b" })
            .Set("url.query", new[] { "code=1&page=2" });

        Create().ApplyToAttributes(attributes);

        CollectionAssert.AreEqual(new[] { "https://x.test/a?token=REDACTED", "https://x.test/b" }, (string[])attributes["url.full"]!);
        CollectionAssert.AreEqual(new[] { "code=REDACTED&page=2" }, (string[])attributes["url.query"]!);
    }

    [TestMethod]
    public void RedactsTheSignaturesOfPreSignedStorageUrls()
    {
        var privacy = Create();
        Assert.AreEqual("https://b.s3.test/o?X-Amz-Credential=REDACTED&X-Amz-Signature=REDACTED&X-Amz-Expires=60",
            privacy.RedactUrl("https://b.s3.test/o?X-Amz-Credential=AKIA&X-Amz-Signature=abc&X-Amz-Expires=60"));
        Assert.AreEqual("https://storage.test/o?X-Goog-Signature=REDACTED", privacy.RedactUrl("https://storage.test/o?X-Goog-Signature=abc"));
    }

    [TestMethod]
    public void ScrubsInTheScriptsOrder_AndCatchesUnsignedTokens()
    {
        var privacy = Create();
        Assert.AreEqual("Authorization: Bearer [token]", privacy.Scrub("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc"), "A bearer JWT is a bearer token, as in the script.");
        Assert.AreEqual("unsigned [jwt] end", privacy.Scrub("unsigned eyJhbGciOiJub25lIn0.eyJzdWIiOiIxIn0. end"));

        var plain = "GET /api/orders";
        Assert.AreSame(plain, privacy.Scrub(plain), "A value no pattern matches comes back as is.");

        // The pre-checks' boundaries: the shortest address (4 digits, 3 dots) and a 13-digit card are still found.
        Assert.AreEqual("from [ip]", privacy.Scrub("from 1.2.3.4"));
        Assert.AreEqual("card [card]", privacy.Scrub("card 4222222222222"));
        Assert.AreEqual("/orders/42?page=2", privacy.Scrub("/orders/42?page=2"));

        var url = "https://api.example.com/orders/42";
        Assert.AreSame(url, privacy.RedactUrl(url), "A URL with nothing to redact is not rebuilt.");
        Assert.AreEqual("https://api.example.com/users/[email]", privacy.RedactUrl("https://api.example.com/users/jane@example.com"));
        Assert.AreEqual("https://api.example.com/hosts/[ip]", privacy.RedactUrl("https://api.example.com/hosts/10.1.2.3"));
    }

    [TestMethod]
    public void RedactsTheUrlQueryAttribute_AndDropsItWithTheQueryString()
    {
        var log = Records.Log();
        log.Attributes.Set("url.query", "token=abc&page=2&mail=jane@example.com");
        Create().Apply(log);
        Assert.AreEqual("token=REDACTED&page=2&mail=[email]", log.Attributes["url.query"]);

        var prefixed = Records.Log();
        prefixed.Attributes.Set("url.query", "?code=1");
        Create().Apply(prefixed);
        Assert.AreEqual("?code=REDACTED", prefixed.Attributes["url.query"]);

        var stripped = Records.Log();
        stripped.Attributes.Set("url.query", "a=1");
        Create(o => o.StripQueryString = true).Apply(stripped);
        Assert.IsFalse(stripped.Attributes.Contains("url.query"));
    }

    [TestMethod]
    public void RedactsTheQueryOfAFragmentRoute()
    {
        Assert.AreEqual("https://x.test/#/cb?access_token=REDACTED&state=1",
            Create(o => o.StripFragment = false).RedactUrl("https://x.test/#/cb?access_token=abc&state=1"));
    }

    [TestMethod]
    public async Task StructuredLogValues_AreScrubbedLikeTheMessage()
    {
        await using var host = TestHost.Create();
        var logger = host.StartLogging().CreateLogger("MyApp.Accounts");

        logger.LogInformation("User {Email} signed in from {Address}", "jane@example.com", "10.1.2.3");
        await host.FlushAsync();

        var log = host.Memory.Logs.Single();
        Assert.AreEqual("User [email] signed in from [ip]", log.Body);
        Assert.AreEqual("[email]", log.Attributes["Email"]);
        Assert.AreEqual("[ip]", log.Attributes["Address"]);
    }

    [TestMethod]
    public void Urls_KeepTheirHost_AndLoseTheirCredentials()
    {
        var privacy = Create();

        Assert.AreEqual("http://10.0.0.5:5000/orders/[ip]?email=REDACTED", privacy.RedactUrl("http://10.0.0.5:5000/orders/10.1.2.3?email=a@b.io"));
        Assert.AreEqual("https://x.test/a/[email]", privacy.RedactUrl("https://user:p%40ss@x.test/a/jane@example.com"));
        Assert.AreEqual("http://192.168.1.1", privacy.RedactUrl("http://192.168.1.1"));
        Assert.AreEqual("from [ip]?a=1", privacy.RedactUrl("from 10.0.0.1?a=1"), "Not a URL: scrubbed whole.");

        var span = Records.Span();
        span.Attributes.Set("url.full", "http://10.0.0.5:8080/api").Set("server.address", "10.0.0.5");
        privacy.Apply(span);
        Assert.AreEqual("http://10.0.0.5:8080/api", span.Attributes["url.full"]);
        Assert.AreEqual("10.0.0.5", span.Attributes["server.address"]);
    }
}
