using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI;

/// <summary>
/// The URL matching that the automatic mode of the navigation components (<see cref="BitNav&lt;TItem&gt;"/>,
/// <see cref="BitNavBar&lt;TItem&gt;"/>) picks their selected item with.
/// <br />
/// Both sides of a comparison are reduced to the same shape first: an app-relative URL that starts with a
/// slash. The path is kept apart from the query and the fragment, so an item URL that carries neither still
/// matches a page that was reached with one.
/// </summary>
internal static class BitNavUrlMatcher
{
    private static readonly char[] _UrlSeparators = ['?', '#'];

    private const string DOUBLE_STAR_PLACEHOLDER = "___BIT_NAV_DOUBLESTAR_PLACEHOLDER___";

    // The expression of each pattern asked about, or null for a malformed one. Regex keeps the last fifteen of its static
    // calls, so a nav of more patterns than that would build every one of them again at each navigation. The patterns
    // are the ones the app's items carry; past MaxPatterns (patterns put together from data) the table starts over.
    private const int MaxPatterns = 500;

    private static readonly ConcurrentDictionary<(string Pattern, bool Wildcard), Regex?> _patterns = new();



    /// <summary>
    /// Reduces the URL the app currently sits on to the app-relative form the item URLs are compared
    /// against, and splits the path off the query and the fragment.
    /// </summary>
    internal static (string Url, string Path) GetCurrentUrl(NavigationManager navigationManager)
    {
        var url = ToRelativeUrl(navigationManager.BaseUri, navigationManager.Uri);
        var separatorIndex = url.IndexOfAny(_UrlSeparators);

        return (url, separatorIndex < 0 ? url : url[..separatorIndex]);
    }

    /// <summary>
    /// The URL without the fragment it ends with, if any.
    /// </summary>
    internal static string RemoveFragment(string url)
    {
        var fragmentIndex = url.IndexOf('#');

        return fragmentIndex < 0 ? url : url[..fragmentIndex];
    }

    /// <summary>
    /// The current URL once a link to a place in the page it names (<c>#section</c>, or the address of the page with a
    /// fragment) is followed, or null for any other link.
    /// </summary>
    internal static string? GetInPageUrl(string? href, string currentUrl, string baseUri)
    {
        if (href.HasNoValue()) return null;

        var page = RemoveFragment(currentUrl);
        var url = BitInPageHref.IsInPage(href) ? $"{page}{href!.TrimEnd()}" : ToRelativeUrl(baseUri, href!);

        // A bare "#" names no place.
        return url.Length > page.Length + 1 && url[page.Length] is '#' && url.StartsWith(page, StringComparison.Ordinal) ? url : null;
    }

    /// <summary>
    /// Whether a link leads to a place in the page the app currently sits on.
    /// </summary>
    internal static bool LeadsInPage(string? href, NavigationManager navigationManager)
    {
        return href.HasValue() && navigationManager.TryGetUri() is not null
            && GetInPageUrl(href, GetCurrentUrl(navigationManager).Url, navigationManager.BaseUri) is not null;
    }

    /// <summary>
    /// Whether the URL of an item points at the page the app currently sits on, in the given matching mode.
    /// </summary>
    internal static bool IsMatch(string? itemUrl, BitNavMatch match, string currentUrl, string currentPath, string baseUri)
    {
        if (itemUrl.HasNoValue()) return false;

        // A pattern is matched as it was written: normalizing it (adding a leading slash, trimming a
        // trailing one) would corrupt the anchors and the quantifiers it is made of.
        if (match is BitNavMatch.Regex)
        {
            return IsPatternMatch(itemUrl!, wildcard: false, currentUrl, currentPath);
        }

        if (match is BitNavMatch.Wildcard)
        {
            // A wildcard is not a regex the caller writes options into, so it matches the way the plain
            // modes do: the case of the path does not distinguish two pages.
            return IsPatternMatch(itemUrl!, wildcard: true, currentUrl, currentPath);
        }

        // A fragment alone is a place in the page the app sits on, which is what its link is rendered as (BitInPageHref).
        var inPage = BitInPageHref.IsInPage(itemUrl);
        if (inPage)
        {
            // A bare "#" names no place: it is what a placeholder item carries, which must not take the page over.
            if (itemUrl!.TrimEnd().Length is 1) return false;

            // The address of the browser is percent-encoded, while an item may carry its fragment as it is read.
            var page = RemoveFragment(currentUrl);
            itemUrl = $"{page}{Uri.UnescapeDataString(itemUrl!.TrimEnd())}";
            currentUrl = $"{page}{Uri.UnescapeDataString(currentUrl[page.Length..])}";
        }

        var url = inPage ? itemUrl! : ToRelativeUrl(baseUri, itemUrl!);
        var target = url.IndexOfAny(_UrlSeparators) < 0 ? currentPath : currentUrl;

        if (UrlEquals(target, url)) return true;

        return match is BitNavMatch.Prefix && IsStrictlyPrefixWithSeparator(target, url);
    }



    /// <summary>
    /// Whether an item points at the page the app currently sits on, through its own URL or one of its additional
    /// ones, matched the way the item asks for.
    /// </summary>
    internal static bool IsMatch(string? itemUrl, IEnumerable<string>? additionalUrls, BitNavMatch match, string currentUrl, string currentPath, string baseUri)
    {
        if (IsMatch(itemUrl, match, currentUrl, currentPath, baseUri)) return true;

        if (additionalUrls is null) return false;

        foreach (var url in additionalUrls)
        {
            if (IsMatch(url, match, currentUrl, currentPath, baseUri)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an item names the very fragment of the current URL, rather than matching its page by the path alone.
    /// </summary>
    internal static bool IsFragmentMatch(string? itemUrl, IEnumerable<string>? additionalUrls, BitNavMatch match, string currentUrl, string currentPath, string baseUri)
    {
        if (match is BitNavMatch.Regex or BitNavMatch.Wildcard) return false;

        return Matches(itemUrl) || (additionalUrls?.Any(Matches) is true);

        bool Matches(string? url) => url?.Contains('#') is true && IsMatch(url, match, currentUrl, currentPath, baseUri);
    }



    private static string WildcardToRegex(string pattern)
    {
        pattern = Regex.Escape(pattern);

        pattern = pattern.Replace(@"\*\*", DOUBLE_STAR_PLACEHOLDER);
        pattern = pattern.Replace(@"\*", "[^/]*");
        pattern = pattern.Replace(@"\?", "[^/]");
        pattern = pattern.Replace(DOUBLE_STAR_PLACEHOLDER, ".*");

        return pattern;
    }

    // Turns anything an item may carry as its URL into the app-relative form the current URL is reduced
    // to: an absolute URL under the base of the app loses that base, and a relative one gains the leading
    // slash it is missing, so "products", "/products" and "https://host/app/products" all compare equal.
    private static string ToRelativeUrl(string baseUri, string url)
    {
        url = url.Trim();

        if (url.StartsWith(baseUri, StringComparison.OrdinalIgnoreCase))
        {
            // The base URI always ends with a slash, which is kept as the leading slash of the result.
            return url[(baseUri.Length - 1)..];
        }

        // An app under a path is also served at its base address without the trailing slash ("https://host/app"), which is
        // the same page as with it.
        var basePath = baseUri.AsSpan().TrimEnd('/');
        if (url.AsSpan().StartsWith(basePath, StringComparison.OrdinalIgnoreCase) &&
            (url.Length == basePath.Length || _UrlSeparators.Contains(url[basePath.Length])))
        {
            return $"/{url[basePath.Length..]}";
        }

        if (url.StartsWith("./", StringComparison.Ordinal)) return url[1..];

        return url.StartsWith('/') ? url : $"/{url}";
    }

    // URLs are compared the way the browser treats them: the case of the path does not distinguish two
    // pages, and a trailing slash of it does not either. This mirrors what Blazor's own NavLink does. A slash that ends a
    // query or a fragment is a part of its value ("#section/" is another place than "#section").
    private static bool UrlEquals(string current, string url)
    {
        if (string.Equals(current, url, StringComparison.OrdinalIgnoreCase)) return true;

        // "/products" is the same page as "/products/", whichever of the two carries the slash.
        if (current.Length == url.Length - 1 && url[^1] == '/' && url.IndexOfAny(_UrlSeparators) < 0)
        {
            return url.StartsWith(current, StringComparison.OrdinalIgnoreCase);
        }

        if (url.Length == current.Length - 1 && current[^1] == '/' && current.IndexOfAny(_UrlSeparators) < 0)
        {
            return current.StartsWith(url, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    // A prefix only matches on a path boundary, so "/product" does not light up on "/products" the way a
    // plain StartsWith would. The separators are the ones that end a path segment: "/", "?" and "#".
    private static bool IsStrictlyPrefixWithSeparator(string current, string prefix)
    {
        var prefixLength = prefix.Length;

        if (current.Length <= prefixLength) return false;

        if (current.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) is false) return false;

        return prefixLength == 0
            || prefix[prefixLength - 1] == '/'
            || current[prefixLength] == '/'
            || current[prefixLength] == '?'
            || current[prefixLength] == '#';
    }

    // The Regex and Wildcard modes run a pattern that comes from the item, so the match is given a
    // timeout to keep a pathological pattern from hanging the render, and a malformed one is simply
    // treated as a non-match instead of tearing the whole nav down.
    private static bool IsPatternMatch(string pattern, bool wildcard, string currentUrl, string currentPath)
    {
        if (_patterns.TryGetValue((pattern, wildcard), out var regex) is false)
        {
            if (_patterns.Count >= MaxPatterns) _patterns.Clear();

            _patterns[(pattern, wildcard)] = regex = CreateRegex(pattern, wildcard);
        }

        if (regex is null) return false;

        return IsRegexMatch(regex, currentUrl) || (currentPath != currentUrl && IsRegexMatch(regex, currentPath));
    }

    private static Regex? CreateRegex(string pattern, bool wildcard)
    {
        try
        {
            return wildcard
                    ? new Regex($"^{WildcardToRegex(pattern)}$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
                    : new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException) { return null; }
    }

    private static bool IsRegexMatch(Regex regex, string input)
    {
        try
        {
            return regex.IsMatch(input);
        }
        catch (RegexMatchTimeoutException) { return false; }
    }
}

/// <summary>
/// Tells the items of a navigation component (<see cref="BitNav&lt;TItem&gt;"/>, <see cref="BitNavBar&lt;TItem&gt;"/>)
/// that point at the page the app currently sits on, the one rule both of them pick their selected item with in the
/// automatic mode. The current URL is read and reduced once per navigation rather than once per item asked about,
/// so the options of a first render, which are asked about one by one as they register, share a single read.
/// </summary>
internal sealed class BitNavCurrentUrlMatcher<TItem>(NavigationManager navigationManager,
                                                     Func<TItem, string?> getUrl,
                                                     Func<TItem, IEnumerable<string>?> getAdditionalUrls,
                                                     Func<TItem, BitNavMatch> getMatch)
{
    private string? _uri;
    private string _currentUrl = string.Empty;
    private string _currentPath = string.Empty;



    /// <summary>
    /// Whether the current URL ends with a fragment, which an item naming it (<see cref="IsCurrentSection"/>) is a closer
    /// match for than one of its page.
    /// </summary>
    internal bool HasSection => Read() && _currentUrl.IndexOf('#') is >= 0 and var index && index < _currentUrl.Length - 1;

    internal bool IsCurrent(TItem item)
    {
        return Read() && BitNavUrlMatcher.IsMatch(getUrl(item), getAdditionalUrls(item), getMatch(item), _currentUrl, _currentPath, navigationManager.BaseUri);
    }

    internal bool IsCurrentSection(TItem item)
    {
        return Read() && BitNavUrlMatcher.IsFragmentMatch(getUrl(item), getAdditionalUrls(item), getMatch(item), _currentUrl, _currentPath, navigationManager.BaseUri);
    }

    /// <summary>
    /// Moves the current URL to the fragment a clicked link leads to, and tells whether it leads to one of this page.
    /// </summary>
    /// <remarks>
    /// Blazor scrolls to such a link without telling .NET: it raises no <see cref="NavigationManager.LocationChanged"/> and
    /// leaves <see cref="NavigationManager.Uri"/> as it was, so the click is all there is to learn the address from.
    /// </remarks>
    internal bool Follow(string? href)
    {
        if (href.HasNoValue() || Read() is false) return false;

        var url = BitNavUrlMatcher.GetInPageUrl(href, _currentUrl, navigationManager.BaseUri);

        if (url is null) return false;

        _currentUrl = url;

        return true;
    }

    /// <summary>
    /// Reads the URL afresh, for a navigation that may lead back to the one <see cref="Follow"/> has moved on from.
    /// </summary>
    internal void Reset() => _uri = null;



    // False where there is no page (see NavigationManagerExtensions), on which nothing is current.
    private bool Read()
    {
        var uri = navigationManager.TryGetUri();

        if (uri is null) return false;

        if (string.Equals(_uri, uri, StringComparison.Ordinal) is false)
        {
            (_currentUrl, _currentPath) = BitNavUrlMatcher.GetCurrentUrl(navigationManager);
            _uri = uri;
        }

        return true;
    }
}
