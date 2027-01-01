// The members of the core library's scripts (bit.blazorui.js) the scripts of this package call. Both bundles
// add to the one global BitBlazorUI namespace, and the core one is loaded by every app this package runs in -
// its components are built out of core ones, which cannot run without it - so they are called rather than
// copied, and a fix made to them reaches this package as well. Only what is used here is declared;
// BitFocusablesContractTests fails on a member declared here that the core Utils no longer exports. The publish-time
// trimming reads these too: each one this package's scripts use is kept in the core bundle along with them.
declare namespace BitBlazorUI.Utils {
    function isComposingKey(e: KeyboardEvent | InputEvent): boolean;
    function getFocusables(container: ParentNode): HTMLElement[];
    function isRtl(element: HTMLElement): boolean;
    function invokeDotNet<T = any>(dotnetObj: DotNetObject, method: string, ...args: any[]): Promise<T>;
    function notifyDotNet(dotnetObj: DotNetObject, method: string, ...args: any[]): Promise<void>;
}

// BitSortable's browser layer (Components/Lists/Sortable/BitSortable.ts of the core), which BitBlockEditor drags its
// blocks on: the lists of a document are registered with it as a BitSortable's are, and it calls the editor back through
// the bridge it is handed. The options are the layer's ListOptions, field for field.
declare namespace BitBlazorUI.Sortable {
    interface ListOptions {
        id: string;
        handle: string | null;
        swapThreshold: number;
        invertSwap: boolean;
        invertedSwapThreshold: number;
        direction: 'auto' | 'horizontal' | 'vertical';
        animation: number;
        swap: boolean;
        multiDrag: boolean;
        keyboard: boolean;
        delay: number;
        touchDelay: number;
        delayTolerance: number;
        forceFallback: boolean;
        dragClass: string;
        dragStyle: string | null;
        scroll: boolean;
        scrollSensitivity: number;
        scrollSpeed: number;
    }

    function register(listEl: HTMLElement | null, ref: DotNetObject, opts: ListOptions): void;
    function configure(listEl: HTMLElement | null, opts: ListOptions): void;
    function unregister(listEl: HTMLElement | null): void;
}
