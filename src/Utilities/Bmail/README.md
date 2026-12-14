# bit Bmail

Checks an email address before your app takes it for an account:

- **Throwaway addresses.** `BmailAddress.IsDisposable` tells whether the address belongs to a disposable email service,
  so a sign up can ask for an address the person keeps. A subdomain of a listed domain counts too:
  `someone@inbox.mailinator.com` is disposable because `mailinator.com` is listed.
- **One inbox, one account.** `BmailAddress.GetCanonicalForm` gives the address of the inbox an address reaches, so
  `ysmoradi+1@gmail.com` and `y.smoradi@googlemail.com` are both `ysmoradi@gmail.com` and make no second account. A
  `+tag` before the @ is dropped on every domain, as Gmail, Outlook, iCloud, Proton and Fastmail deliver it to the
  address without it; a domain that gives `sales+eu` to someone other than `sales` would see the two as one. Gmail's
  dots and its googlemail.com alias count only on gmail.com, since a company's own domain on Google Workspace counts
  its dots.

The list is the newest
[disposable-email-domains](https://github.com/disposable-email-domains/disposable-email-domains) blocklist (CC0, about
12,000 domains) of the day the package was packed, so every bit platform release ships a fresh one, and moving to a newer
bit platform version refreshes it. A release whose list names a domain people keep their mail at, like gmail.com or
outlook.com, stops before it is published.

## Install

```shell
dotnet add package Bit.Bmail
```

## Use it with ASP.NET Core Identity

Refuse a throwaway address wherever Identity creates or changes a user - a sign up, an external sign in, an email change,
an invitation - with a user validator:

```csharp
using Bit.Bmail;

public class DisposableEmailValidator : IUserValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user)
    {
        return Task.FromResult(BmailAddress.IsDisposable(user.Email)
            ? IdentityResult.Failed(new IdentityError { Code = "DisposableEmail", Description = "Use an email address you keep." })
            : IdentityResult.Success);
    }
}

services.AddIdentityCore<User>()
    .AddUserValidator<DisposableEmailValidator>();
```

Key accounts by their inbox with a lookup normalizer, so every lookup by email uses the canonical form, while `Email`
keeps what the person typed. With `RequireUniqueEmail`, Identity refuses a second account for the same canonical form;
a unique index on `NormalizedEmail`, which Identity's own index isn't, keeps it so in the database too:

```csharp
using Bit.Bmail;

public sealed class AppLookupNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name?.Normalize().ToUpperInvariant();

    public string? NormalizeEmail(string? email) => BmailAddress.GetCanonicalForm(email)?.ToUpperInvariant();
}

services.AddIdentityCore<User>(options => options.User.RequireUniqueEmail = true);
services.Replace(ServiceDescriptor.Singleton<ILookupNormalizer, AppLookupNormalizer>());
```

Accounts that exist keep the `NormalizedEmail` they were saved with until they are saved again.
