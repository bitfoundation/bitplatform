using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.JSInterop;
using static Bit.Butil.LinkerFlags;

namespace Bit.Butil;

/// <summary>
/// Passkeys: create a public-key credential and verify an assertion with the Web Authentication API.
/// <br/>
/// More info: <see href="https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API">https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API</see>
/// </summary>
[ButilService(typeof(WebAuthn))]
public class WebAuthn(IJSRuntime js, LocalStorage localStorage)
{
    private const string STORAGE_KEY = "Butil.WebAuthn.Verify";

    /// <summary>True when the runtime exposes <c>window.PublicKeyCredential</c>.</summary>
    /// <remarks>
    /// The uniform spelling used by every other Butil class, and the same probe as
    /// <see cref="IsAvailable"/>. WebAuthn is secure-context only, so this is <c>false</c> on a
    /// plain <c>http://</c> page even where the engine implements it.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsSupported()
        => await js.Invoke<bool>("BitButil.webAuthn.isSupported");

    /// <summary>
    /// Checks that the WebAuthentication api is available on the client or not.
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsAvailable()
        => await js.Invoke<bool>("BitButil.webAuthn.isAvailable");


    /// <summary>
    /// Creates a new credential, which can then be stored and later retrieved using the GetCredential method. 
    /// The retrieved credential can then be used by a website to authenticate a user.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<JsonElement> CreateCredential(object options)
        => await js.Invoke<JsonElement>("BitButil.webAuthn.createCredential", options);

    /// <summary>
    /// Creates a new credential, which can then be stored and later retrieved using the GetCredential method. 
    /// The retrieved credential can then be used by a website to authenticate a user.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<JsonElement> CreateCredential(JsonElement options)
        => await js.Invoke<JsonElement>("BitButil.webAuthn.createCredential", options);

    /// <summary>
    /// Creates a new credential, which can then be stored and later retrieved using the GetCredential method. 
    /// The retrieved credential can then be used by a website to authenticate a user.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/create</see>
    /// </summary>
    public async Task<TResult> CreateCredential<TValue, [DynamicallyAccessedMembers(JsonSerialized)] TResult>(TValue options)
        => await js.Invoke<TResult>("BitButil.webAuthn.createCredential", options);


    /// <summary>
    /// Retrieves a credential which can then be used to authenticate a user to a website.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<JsonElement> GetCredential(object options)
        => await js.Invoke<JsonElement>("BitButil.webAuthn.getCredential", options);

    /// <summary>
    /// Retrieves a credential which can then be used to authenticate a user to a website.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<JsonElement> GetCredential(JsonElement options)
        => await js.Invoke<JsonElement>("BitButil.webAuthn.getCredential", options);

    /// <summary>
    /// Retrieves a credential which can then be used to authenticate a user to a website.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get">https://developer.mozilla.org/en-US/docs/Web/API/CredentialsContainer/get</see>
    /// </summary>
    public async Task<TResult> GetCredential<TValue, [DynamicallyAccessedMembers(JsonSerialized)] TResult>(TValue options)
        => await js.Invoke<TResult>("BitButil.webAuthn.getCredential", options);


    /// <summary>
    /// Asks a passkey for the 32-byte secret it derives from <paramref name="salt"/> with the PRF extension: the same
    /// passkey and salt always give the same secret, so it can serve as a key that encrypts data on the device. It
    /// needs no server and works offline.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API/WebAuthn_extensions#prf">https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API/WebAuthn_extensions#prf</see>
    /// </summary>
    /// <param name="salt">What the secret is derived from, of any length. It isn't confidential, but it has to stay the same.</param>
    /// <param name="credentialId">
    /// The id of the passkey to ask, base64url-encoded, as it was returned when the passkey was created. Every passkey
    /// derives a different secret, so remember which one was used; <c>null</c> lets the user pick any of the site's.
    /// </param>
    /// <param name="rpId">The <c>rp.id</c> the passkey was created with; <c>null</c> for the current domain.</param>
    /// <returns>
    /// The secret, or <c>null</c> when the passkey or its authenticator doesn't support PRF. Keep it on the device: it is
    /// returned apart from the credential so that it isn't posted to a server with it.
    /// </returns>
    /// <exception cref="JSException">
    /// The request failed: with a <c>NotAllowedError</c> when the user cancelled the prompt, it timed out, or the device
    /// has no such passkey, which browsers don't tell apart.
    /// </exception>
    /// <remarks>
    /// Create the passkey with <c>extensions = new { prf = new { } }</c>: many authenticators derive no secret for one
    /// created without it. The result's <c>clientExtensionResults.prf.enabled</c> then tells whether it is supported,
    /// but some report nothing at creation and still return a secret here, so only <c>null</c> from here is conclusive.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>null</c> rather than throwing.
    /// </remarks>
    public async Task<byte[]?> GetPrfSecret(byte[] salt, string? credentialId = null, string? rpId = null)
    {
        ArgumentNullException.ThrowIfNull(salt);

        // Without a runtime an invocation returns an empty array, which would pass for a secret.
        if (js.IsJsRuntimeInvalid()) return null;

        return await js.Invoke<byte[]?>("BitButil.webAuthn.getPrfSecret", salt, credentialId, rpId);
    }



    /// <summary>
    /// Tries to get a valid credential using the minimum required options to expose a native verification feature.
    /// </summary>
    /// <param name="forceCreate">Forces the verification to be performed using the create credential approach.</param>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyAllowCredential))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyAuthenticatorSelection))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyOptions))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyPubKeyCredParam))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyRp))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WebAuthnVerifyUser))]
    public async Task<bool> Verify(bool forceCreate = false)
    {
        if (js.IsJsRuntimeInvalid()) return false;

        try
        {
            var verifyRawId = await localStorage.GetItem(STORAGE_KEY);
            if (verifyRawId is null || forceCreate)
            {
                var result = await CreateCredential(new WebAuthnVerifyOptions
                {
                    Challenge = "Butil Verify Challenge",
                    Attestation = "direct",
                    Rp = new() { Name = "Butil Verify" },
                    User = new() { Id = "ButilVerifyUserId", Name = "ButilVerifyUser", DisplayName = "ButilVerifyUser" },
                    AuthenticatorSelection = new() { AuthenticatorAttachment = "platform" },
                    PubKeyCredParams = [new() { Alg = -7, Type = "public-key" }, new() { Alg = -8, Type = "public-key" }, new() { Alg = -257, Type = "public-key" }]
                });
                var rawId = result.GetProperty("rawId").ToString();

                if (string.IsNullOrWhiteSpace(rawId)) return false;

                await localStorage.SetItem(STORAGE_KEY, rawId);
            }
            else
            {
                var assertion = await GetCredential(new WebAuthnVerifyOptions
                {
                    Challenge = "Butil Verify Challenge",
                    AllowCredentials = [new WebAuthnVerifyAllowCredential() { Id = verifyRawId, Type = "public-key" }]
                });

                if (string.IsNullOrWhiteSpace(assertion.GetProperty("rawId").ToString())) return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
