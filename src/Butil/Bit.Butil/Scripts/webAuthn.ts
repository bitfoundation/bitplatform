var BitButil = (window as any).BitButil = (window as any).BitButil || {};

(function (butil: any) {
    butil.webAuthn = {
        isSupported() { return !!window.PublicKeyCredential; },
        isAvailable() { return !!window.PublicKeyCredential; },
        createCredential,
        getCredential,
        getPrfSecret
    };

    async function createCredential(options: PublicKeyCredentialCreationOptions) {
        options.challenge = toArrayBuffer(options.challenge, 'challenge');

        options.user.id = toArrayBuffer(options.user.id, 'user.id');

        options.excludeCredentials?.forEach(function (cred) {
            cred.id = toArrayBuffer(cred.id, 'cred.id');
        });

        if (options.authenticatorSelection?.authenticatorAttachment === null) {
            options.authenticatorSelection.authenticatorAttachment = undefined;
        }

        if (options.rp.id === null) {
            options.rp.id = undefined;
        }

        decodePrfInputs(options.extensions);

        const credential = await navigator.credentials.create({ publicKey: options }) as PublicKeyCredential;

        const response = credential.response as AuthenticatorAttestationResponse;

        // Move data into Arrays incase it is super long
        const attestationObject = new Uint8Array(response.attestationObject);
        const clientDataJSON = new Uint8Array(response.clientDataJSON);
        const rawId = new Uint8Array(credential.rawId);

        const result = {
            id: credential.id,
            rawId: toBase64Url(rawId),
            type: credential.type,
            clientExtensionResults: encodeExtensionResults(credential.getClientExtensionResults()),
            response: {
                attestationObject: toBase64Url(attestationObject),
                clientDataJSON: toBase64Url(clientDataJSON),
                transports: response.getTransports ? response.getTransports() : []
            }
        };

        return result;
    }

    async function getCredential(options: PublicKeyCredentialRequestOptions) {
        options.challenge = toArrayBuffer(options.challenge, 'challenge');

        options.allowCredentials?.forEach(function (cred) {
            cred.id = toArrayBuffer(cred.id, 'cred.id');
        });

        decodePrfInputs(options.extensions);

        const credential = await navigator.credentials.get({ publicKey: options }) as PublicKeyCredential;

        const response = credential.response as AuthenticatorAssertionResponse;

        // Move data into Arrays incase it is super long
        let authenticatorData = new Uint8Array(response.authenticatorData);
        let clientDataJSON = new Uint8Array(response.clientDataJSON);
        let rawId = new Uint8Array(credential.rawId);
        let signature = new Uint8Array(response.signature);
        let userHandle = new Uint8Array(response.userHandle || []);

        var result = {
            id: credential.id,
            rawId: toBase64Url(rawId),
            type: credential.type,
            clientExtensionResults: encodeExtensionResults(credential.getClientExtensionResults()),
            response: {
                authenticatorData: toBase64Url(authenticatorData),
                clientDataJSON: toBase64Url(clientDataJSON),
                userHandle: userHandle ? (toBase64Url(userHandle) || null) : null,
                signature: toBase64Url(signature)
            }
        }
        return result;
    }

    async function getPrfSecret(salt: Uint8Array, credentialId: string | null, rpId: string | null) {
        const options: any = {
            // Nobody verifies this assertion - only the PRF output is used - so the challenge needs no server.
            challenge: crypto.getRandomValues(new Uint8Array(32)),
            // An authenticator keeps one secret for verified users and another for the rest, so leaving this to
            // its preference could answer the same salt with two different keys.
            userVerification: 'required',
            extensions: { prf: { eval: { first: salt } } }
        };
        if (rpId) options.rpId = rpId;
        if (credentialId) options.allowCredentials = [{ id: toArrayBuffer(credentialId, 'credentialId'), type: 'public-key' }];

        const credential = await navigator.credentials.get({ publicKey: options }) as PublicKeyCredential;
        const secret = (credential?.getClientExtensionResults() as any)?.prf?.results?.first;

        return secret ? new Uint8Array(secret) : null;
    }


    // The PRF extension takes its salts as buffers. A null comes from a .NET options class that leaves a member
    // unset, and the browser rejects it where it accepts an absent one.
    function decodePrfInputs(extensions: any) {
        const prf = extensions?.prf;
        if (!prf) return;

        if (prf.eval) decodePrfValues(prf.eval, 'prf.eval');
        else delete prf.eval;

        if (prf.evalByCredential) {
            for (const id of Object.keys(prf.evalByCredential)) {
                decodePrfValues(prf.evalByCredential[id], 'prf.evalByCredential');
            }
        }
        else delete prf.evalByCredential;
    }

    function decodePrfValues(values: any, name: string) {
        values.first = toArrayBuffer(values.first, name + '.first');

        // An empty salt is a salt: only an absent one is dropped.
        if (values.second != null) values.second = toArrayBuffer(values.second, name + '.second');
        else delete values.second;
    }

    // The PRF outputs are ArrayBuffers, which JSON writes as {}.
    function encodeExtensionResults(results: any) {
        const values = results?.prf?.results;
        if (!values) return results;

        const encoded: any = {};
        if (values.first) encoded.first = toBase64Url(values.first);
        if (values.second) encoded.second = toBase64Url(values.second);

        return { ...results, prf: { ...results.prf, results: encoded } };
    }

    function toBase64Url(value: any): string {
        // Array or ArrayBuffer to Uint8Array
        if (Array.isArray(value)) {
            value = Uint8Array.from(value);
        }

        if (value instanceof ArrayBuffer) {
            value = new Uint8Array(value);
        }

        // Uint8Array to base64
        if (value instanceof Uint8Array) {
            var str = "";
            var len = value.byteLength;

            for (var i = 0; i < len; i++) {
                str += String.fromCharCode(value[i]);
            }
            value = window.btoa(str);
        }

        if (typeof value !== "string") {
            throw new Error("could not coerce to string");
        }

        // base64 to base64url
        // NOTE: "=" at the end of challenge is optional, strip it off here
        value = value.replace(/\+/g, "-").replace(/\//g, "_").replace(/=*$/g, "");

        return value;
    };

    function toArrayBuffer(value: any, name: string) {
        if (typeof value === "string") {
            // base64url to base64
            value = value.replace(/-/g, "+").replace(/_/g, "/");

            // base64 to Uint8Array
            var str = value;
            try { str = window.atob(value); } catch { } // we can ignore the error here.
            var bytes = new Uint8Array(str.length);
            for (var i = 0; i < str.length; i++) {
                bytes[i] = str.charCodeAt(i);
            }
            value = bytes;
        }

        // Array to Uint8Array
        if (Array.isArray(value)) {
            value = new Uint8Array(value);
        }

        // Uint8Array to ArrayBuffer: a copy, as a byte[] from .NET may be a view into a larger buffer
        if (value instanceof Uint8Array) {
            value = value.slice().buffer;
        }

        // error if none of the above worked
        if (!(value instanceof ArrayBuffer)) {
            throw new TypeError("could not coerce '" + name + "' to ArrayBuffer");
        }

        return value;
    };
}(BitButil));