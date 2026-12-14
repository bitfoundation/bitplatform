using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Bit.Bmail;

/// <summary>
/// Checks an email address before an app takes it for an account: whether it belongs to a throwaway email service
/// (<see cref="IsDisposable"/>), and the address of the inbox it reaches (<see cref="GetCanonicalForm"/>), so the
/// addresses of one inbox are one account.
/// </summary>
public static class BmailAddress
{
    /// <summary>
    /// Tells whether the email's domain, or one of its parent domains, is a disposable email service's:
    /// <c>someone@mail.example.com</c> counts when <c>example.com</c> is listed. The list is disposable-email-domains'
    /// (github.com/disposable-email-domains/disposable-email-domains, CC0), as it was on the day this package was packed.
    /// </summary>
    /// <param name="email">The email address, or <see langword="null"/>.</param>
    /// <returns><see langword="false"/> for an address on any other domain, and for a value with no domain after an @.</returns>
    public static bool IsDisposable(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var at = email.LastIndexOf('@');
        if (at < 0)
            return false;

        var domain = email[(at + 1)..].Trim();

        if (Ascii.IsValid(domain) is false)
        {
            try
            {
                // A trailing ideographic or full-width full stop becomes a dot here, trimmed below like an ASCII one
                domain = new IdnMapping().GetAscii(domain);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        domain = domain.TrimEnd('.');
        if (domain.Length == 0)
            return false;

        return BmailDisposableDomains.Contains(domain.ToLowerInvariant());
    }

    /// <summary>
    /// The address of the inbox the email reaches, so two addresses of one inbox compare equal: a <c>+tag</c> before the
    /// @ is dropped on every domain, as Gmail, Outlook, iCloud, Proton and Fastmail deliver it to the address without it,
    /// and on gmail.com and googlemail.com the dots before the @ are dropped too, with googlemail.com as gmail.com. Google
    /// ignores those dots for gmail.com only, not for a company's own domain on Google Workspace, so dots count everywhere
    /// else. <c>Y.S.Moradi+news@GoogleMail.com</c> is <c>YSMoradi@gmail.com</c>.
    /// </summary>
    /// <remarks>
    /// Letters keep their case: compare the result case-insensitively, or upper-case it as ASP.NET Core Identity's lookup
    /// normalizer does. Keep the address the person typed for display and for the mail you send; use this form only to
    /// find an account and to keep it unique.
    /// </remarks>
    /// <param name="email">The email address, or <see langword="null"/>.</param>
    /// <returns>The canonical form, in Unicode normalization form C; a value with no @ comes back only normalized.</returns>
    [return: NotNullIfNotNull(nameof(email))]
    public static string? GetCanonicalForm(string? email)
    {
        if (email is null)
            return null;

        email = email.Normalize();

        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1)
            return email;

        var local = email[..at];
        var domain = email[(at + 1)..];

        var plus = local.IndexOf('+', StringComparison.Ordinal);
        if (plus > 0)
        {
            local = local[..plus];
        }

        if (domain.Equals("gmail.com", StringComparison.OrdinalIgnoreCase) || domain.Equals("googlemail.com", StringComparison.OrdinalIgnoreCase))
        {
            local = local.Replace(".", string.Empty, StringComparison.Ordinal);
            domain = "gmail.com";
        }

        return $"{local}@{domain}";
    }
}
