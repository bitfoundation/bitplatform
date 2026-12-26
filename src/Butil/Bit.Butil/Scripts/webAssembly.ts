var BitButil = (window as any).BitButil = (window as any).BitButil || {};

(function (butil: any) {
    // '\0asm', version 1: what every module starts with.
    const HEADER = [0, 97, 115, 109, 1, 0, 0, 0];

    // One tiny module per feature, without its header. An engine that lacks the feature finds the module
    // invalid. They are the ones of wasm-feature-detect (Apache-2.0,
    // https://github.com/GoogleChromeLabs/wasm-feature-detect), which the .NET runtime's own startup checks
    // use too, so the answers here are the runtime's. A name is WebAssemblyFeature's in camelCase.
    const FEATURES: { [name: string]: number[] } = {
        // i32.const 0, i8x16.splat, i8x16.popcnt
        simd: [1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15, 253, 98, 11],
        // i8x16.relaxed_swizzle
        relaxedSimd: [1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 15, 1, 13, 0, 65, 1, 253, 15, 65, 2, 253, 15, 253, 128, 2, 11],
        // try, catch_all
        legacyExceptions: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 8, 1, 6, 0, 6, 64, 25, 11, 11],
        // try_table (catch_all_ref) in a block that results in an exnref
        exnref: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 16, 1, 14, 0, 2, 105, 31, 64, 1, 3, 0, 0, 11, 0, 11, 26, 11],
        // a shared memory, i32.atomic.load
        threads: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 5, 4, 1, 3, 1, 1, 10, 11, 1, 9, 0, 65, 0, 254, 16, 2, 0, 26, 11],
        // memory.copy
        bulkMemory: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 5, 3, 1, 0, 1, 10, 14, 1, 12, 0, 65, 0, 65, 0, 65, 0, 252, 10, 0, 0, 11],
        // return_call
        tailCall: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 6, 1, 4, 0, 18, 0, 11],
        // (type (struct (field i8)))
        garbageCollection: [1, 5, 1, 95, 1, 120, 0],
        // ref.func, call_ref
        typedFunctionReferences: [1, 16, 3, 96, 1, 127, 1, 127, 96, 1, 100, 0, 1, 127, 96, 0, 1, 127, 3, 4, 3, 1, 0, 2, 9, 5, 1, 3, 0,
            1, 1, 10, 28, 3, 11, 0, 65, 10, 65, 42, 32, 0, 20, 0, 106, 11, 7, 0, 32, 0, 65, 1, 106, 11, 6, 0, 210, 1, 16, 0, 11],
        // ref.null func
        referenceTypes: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 7, 1, 5, 0, 208, 112, 26, 11],
        // (memory i64 1)
        memory64: [5, 3, 1, 4, 1],
        // two memories
        multiMemory: [5, 5, 2, 0, 0, 0, 0],
        // (result i32 i32)
        multiValue: [1, 6, 1, 96, 0, 2, 127, 127, 3, 2, 1, 0, 10, 8, 1, 6, 0, 65, 0, 65, 0, 11],
        // a mutable global imported, and one exported
        mutableGlobals: [2, 8, 1, 1, 97, 1, 98, 3, 127, 1, 6, 6, 1, 127, 1, 65, 0, 11, 7, 5, 1, 1, 97, 3, 1],
        // i32.trunc_sat_f32_s
        saturatedFloatToInt: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 12, 1, 10, 0, 67, 0, 0, 0, 0, 252, 0, 26, 11],
        // i32.extend8_s
        signExtensions: [1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 8, 1, 6, 0, 65, 0, 192, 26, 11],
        // i32.add in a data segment's offset
        extendedConst: [5, 3, 1, 0, 1, 11, 9, 1, 0, 65, 1, 65, 2, 106, 11, 0],
        // i64.add128
        wideArithmetic: [1, 10, 1, 96, 4, 126, 126, 126, 126, 2, 126, 126, 3, 2, 1, 0, 10, 14, 1, 12, 0, 32, 0, 32, 1, 32, 2, 32, 3, 252, 19, 11]
    };

    // Synchronous, all of them: a page also calls these from a script of its own, to decide where Blazor runs
    // before it starts.
    butil.webAssembly = {
        isSupported,
        isFeatureSupported,
        getSupportedFeatures() { return Object.keys(FEATURES).filter(isFeatureSupported); },
        validate
    };

    function isSupported() { return typeof (window as any).WebAssembly?.validate === 'function'; }

    function isFeatureSupported(feature: string) {
        if (!Object.prototype.hasOwnProperty.call(FEATURES, feature)) return false;
        // The engine finds a shared memory valid in every page, but only a cross-origin isolated one gets the
        // SharedArrayBuffer that carries it to another thread.
        if (feature === 'threads' && typeof (window as any).SharedArrayBuffer !== 'function') return false;
        return validate(new Uint8Array(HEADER.concat(FEATURES[feature])));
    }

    function validate(module: Uint8Array) {
        return isSupported() && WebAssembly.validate(module as BufferSource);
    }
}(BitButil));
