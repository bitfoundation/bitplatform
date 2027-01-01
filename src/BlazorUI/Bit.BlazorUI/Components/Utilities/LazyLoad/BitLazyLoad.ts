namespace BitBlazorUI {
    export class LazyLoad {
        // Lets a lazy assembly that failed to download be asked for again. The runtime keeps each request on the asset it is
        // for, a failed one too, and Blazor starts it with its own retries off: every later load of the assembly would be
        // answered with the first failure until the page is reloaded. A debug build downloads the symbols of the assembly with
        // it, as an asset of their own, whose response can be read only once: they are forgotten along with it.
        // Where a runtime keeps it elsewhere nothing is found here, and the load is answered as it always was.
        public static forget(assembly: string) {
            const runtime = (globalThis as any).getDotnetRuntime?.(0);
            const assets = runtime?.getConfig?.()?.resources?.lazyAssembly;
            if (Array.isArray(assets) === false) return;

            for (const asset of assets) {
                const name = String(asset?.virtualPath ?? '').replace(/\.(wasm|dll|pdb)$/i, '');
                if (name.toLowerCase() !== assembly.toLowerCase()) continue;

                asset.pendingDownload = undefined;
                asset.pendingDownloadInternal = undefined;
            }
        }
    }
}
