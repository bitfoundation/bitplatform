// Same envelope as PlatformBlobEncryption: 12-byte nonce | ciphertext | 16-byte GCM tag.
// B12: each envelope is sealed with a subkey derived by HKDF-SHA256 from the key and SHA-256 of the associated data
// (info "Bsync.blob-envelope/2\0" || digest, no salt); opening also accepts envelopes sealed with the key itself (before 0.6.0).
// Keys are imported non-extractable and never persisted. JS/runtime copies cannot be guaranteed to be erased.
const info = new TextEncoder().encode("Bsync.blob-envelope/2\0");

async function envelopeKey(keyBytes: any, additionalData: any, usage: any) {
    const master = await crypto.subtle.importKey("raw", keyBytes, "HKDF", false, ["deriveKey"]);
    const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", additionalData));
    const context = new Uint8Array(info.length + digest.length);
    context.set(info); context.set(digest, info.length);
    return crypto.subtle.deriveKey(
        { name: "HKDF", hash: "SHA-256", salt: new Uint8Array(0), info: context },
        master, { name: "AES-GCM", length: 256 }, false, [usage]);
}

export async function seal(keyBytes: any, plaintext: any, additionalData: any) {
    try {
        if (keyBytes.length !== 32) throw new Error("Expected AES-256 key.");
        const key = await envelopeKey(keyBytes, additionalData, "encrypt");
        const nonce = crypto.getRandomValues(new Uint8Array(12));
        const ciphertext = new Uint8Array(await crypto.subtle.encrypt(
            { name: "AES-GCM", iv: nonce, additionalData, tagLength: 128 }, key, plaintext));
        const result = new Uint8Array(12 + ciphertext.length);
        result.set(nonce); result.set(ciphertext, 12);
        return result;
    } finally { keyBytes.fill(0); plaintext.fill(0); }
}

export async function open(keyBytes: any, envelope: any, additionalData: any) {
    try {
        if (keyBytes.length !== 32 || envelope.length < 28) throw new Error("Invalid encrypted blob envelope.");
        const parameters = { name: "AES-GCM", iv: envelope.subarray(0, 12), additionalData, tagLength: 128 };
        try {
            return new Uint8Array(await crypto.subtle.decrypt(parameters, await envelopeKey(keyBytes, additionalData, "decrypt"), envelope.subarray(12)));
        } catch {
            // An envelope sealed with the key itself (written before 0.6.0).
            const legacy = await crypto.subtle.importKey("raw", keyBytes, "AES-GCM", false, ["decrypt"]);
            return new Uint8Array(await crypto.subtle.decrypt(parameters, legacy, envelope.subarray(12)));
        }
    } finally { keyBytes.fill(0); }
}
