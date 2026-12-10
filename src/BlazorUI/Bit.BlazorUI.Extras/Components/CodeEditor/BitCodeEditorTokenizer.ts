namespace BitBlazorUI {
    // The tokenizer of BitCodeEditor (BL-50 §4): lexical, line by line, and total. A line is tokenized from the state the
    // line before it ended in (inside a block comment, a multi-line string, a markup tag, a fenced code block) and hands
    // on the state it ends in, so an edit re-tokenizes from its first line only until a line ends as it did before.
    //
    // A language is data (CodeEditorLanguageData): the built-ins are below, and an app's come from .NET as JSON
    // (BitCodeEditorLanguage). Nothing here runs as the script loads: the word lists are compiled on first use.
    //
    // A token is three numbers in a flat array: its start, its end, and its kind as an index of KINDS, which names the
    // class it is drawn with (bit-cde-<kind>). The gaps between tokens are plain text.

    export interface CodeEditorLanguageData {
        name: string;
        aliases?: string[] | null;
        // general (the default), markup, markdown, diff or plain.
        mode?: string | null;
        keywords?: string[] | null;
        types?: string[] | null;
        constants?: string[] | null;
        lineComments?: string[] | null;
        blockCommentStart?: string | null;
        blockCommentEnd?: string | null;
        // Each character a delimiter of a string.
        stringDelimiters?: string | null;
        escapeCharacter?: string | null;
        multilineStrings?: boolean | null;
        ignoreCase?: boolean | null;
        colonProperties?: boolean | null;
        hyphenatedWords?: boolean | null;
        variablePrefix?: string | null;
        annotationPrefix?: string | null;
        // The bracket pairs, opening and closing in turn ("()[]{}" when unset), which are matched, closed and indented.
        brackets?: string | null;
        // Whether Enter after a colon adds a level, as YAML indents.
        indentOnColon?: boolean | null;
        // The switches of the built-ins only.
        preprocessor?: boolean;
        stringPrefixes?: string;
        rawStrings?: boolean;
        hyphenatedCommands?: boolean;
        urlFunctions?: boolean;
    }

    export interface CodeEditorLanguage {
        name: string;
        mode: string;
        kw: Set<string>;
        ty: Set<string>;
        co: Set<string>;
        lc: string[];
        bs: string;
        be: string;
        sd: string;
        esc: string;
        ml: boolean;
        ic: boolean;
        colon: boolean;
        hw: boolean;
        vp: string;
        ap: string;
        pre: boolean;
        sp: string;
        raw: boolean;
        hc: boolean;
        url: boolean;
        br: string;
        colonIndent: boolean;
        word: RegExp;
    }

    export class CodeEditorTokenizer {
        public static readonly KINDS = ['kwd', 'typ', 'str', 'num', 'cmt', 'fnc', 'opr', 'pnc', 'prp', 'tag', 'atr', 'cst', 'ins', 'del', 'met', 'lab', 'vrb'];

        private static readonly KWD = 0;
        private static readonly TYP = 1;
        private static readonly STR = 2;
        private static readonly NUM = 3;
        private static readonly CMT = 4;
        private static readonly FNC = 5;
        private static readonly OPR = 6;
        private static readonly PNC = 7;
        private static readonly PRP = 8;
        private static readonly TAG = 9;
        private static readonly ATR = 10;
        private static readonly CST = 11;
        private static readonly INS = 12;
        private static readonly DEL = 13;
        private static readonly MET = 14;
        private static readonly VRB = 16;

        private static readonly NUMBER = /(?:0[xX][\da-fA-F_]+|0[bB][01_]+|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d+)?|\.\d[\d_]*(?:[eE][+-]?\d+)?)[A-Za-z%]*/y;
        private static readonly OPERATOR = /[+\-*/%=&|^!<>?~:]+/y;
        private static readonly PUNCTUATION = '()[]{},;.';

        // The built-in languages (BL-50 §4, §14.4), as plain data. Their word lists are the AI highlighter's.
        public static readonly BUILT_IN: CodeEditorLanguageData[] = [
            { name: 'plaintext', aliases: ['text', 'txt', 'plain'], mode: 'plain' },
            {
                name: 'csharp', aliases: ['cs', 'c#', 'dotnet'],
                keywords: ['abstract', 'as', 'async', 'await', 'base', 'break', 'case', 'catch', 'checked', 'class', 'const', 'continue', 'default', 'delegate', 'do', 'else', 'enum', 'event', 'explicit', 'extern', 'file', 'finally', 'fixed', 'for', 'foreach', 'get', 'goto', 'if', 'implicit', 'in', 'init', 'interface', 'internal', 'is', 'lock', 'namespace', 'new', 'operator', 'out', 'override', 'params', 'partial', 'private', 'protected', 'public', 'readonly', 'record', 'ref', 'required', 'return', 'sealed', 'set', 'sizeof', 'stackalloc', 'static', 'struct', 'switch', 'this', 'throw', 'try', 'typeof', 'unchecked', 'unsafe', 'using', 'virtual', 'volatile', 'when', 'where', 'while', 'with', 'yield'],
                types: ['bool', 'byte', 'char', 'decimal', 'double', 'dynamic', 'float', 'int', 'long', 'nint', 'nuint', 'object', 'sbyte', 'short', 'string', 'uint', 'ulong', 'ushort', 'var', 'void', 'Task', 'ValueTask', 'List', 'Dictionary', 'IEnumerable', 'IAsyncEnumerable', 'Span'],
                constants: ['true', 'false', 'null'],
                lineComments: ['//'], blockCommentStart: '/*', blockCommentEnd: '*/', stringDelimiters: '"\'',
                annotationPrefix: '[', preprocessor: true, stringPrefixes: '@$', rawStrings: true
            },
            {
                name: 'javascript', aliases: ['js', 'jsx', 'typescript', 'ts', 'tsx', 'mjs', 'cjs'],
                keywords: ['as', 'async', 'await', 'break', 'case', 'catch', 'class', 'const', 'continue', 'debugger', 'declare', 'default', 'delete', 'do', 'else', 'enum', 'export', 'extends', 'finally', 'for', 'from', 'function', 'get', 'if', 'implements', 'import', 'in', 'instanceof', 'interface', 'let', 'new', 'of', 'private', 'protected', 'public', 'readonly', 'return', 'satisfies', 'set', 'static', 'super', 'switch', 'this', 'throw', 'try', 'type', 'typeof', 'var', 'void', 'while', 'yield'],
                types: ['any', 'bigint', 'boolean', 'never', 'number', 'object', 'string', 'symbol', 'unknown', 'Array', 'Map', 'Promise', 'Record', 'Set', 'Date', 'RegExp', 'Error'],
                constants: ['true', 'false', 'null', 'undefined', 'NaN', 'Infinity'],
                lineComments: ['//'], blockCommentStart: '/*', blockCommentEnd: '*/', stringDelimiters: '"\'`', annotationPrefix: '@'
            },
            {
                name: 'json', aliases: ['jsonc', 'json5'], constants: ['true', 'false', 'null'],
                lineComments: ['//'], blockCommentStart: '/*', blockCommentEnd: '*/', stringDelimiters: '"', colonProperties: true
            },
            { name: 'html', aliases: ['xml', 'svg', 'xhtml', 'razor', 'cshtml', 'vue'], mode: 'markup', blockCommentStart: '<!--', blockCommentEnd: '-->' },
            {
                name: 'css', aliases: ['scss', 'sass', 'less'],
                keywords: ['important', 'media', 'import', 'use', 'forward', 'include', 'mixin', 'extend', 'keyframes', 'supports', 'layer', 'container', 'font-face', 'if', 'else', 'each', 'for', 'function', 'return'],
                constants: ['inherit', 'initial', 'unset', 'revert', 'none', 'auto', 'currentColor', 'transparent'],
                lineComments: ['//'], blockCommentStart: '/*', blockCommentEnd: '*/', stringDelimiters: '"\'',
                colonProperties: true, hyphenatedWords: true, variablePrefix: '$', annotationPrefix: '@', urlFunctions: true
            },
            {
                name: 'sql', aliases: ['postgresql', 'mysql', 'tsql', 'sqlite', 'plsql'],
                keywords: ['select', 'from', 'where', 'insert', 'into', 'values', 'update', 'set', 'delete', 'create', 'alter', 'drop', 'table', 'index', 'view', 'join', 'inner', 'left', 'right', 'full', 'outer', 'on', 'group', 'by', 'order', 'having', 'limit', 'offset', 'union', 'all', 'distinct', 'as', 'and', 'or', 'not', 'in', 'exists', 'between', 'like', 'case', 'when', 'then', 'else', 'end', 'with', 'returning', 'primary', 'foreign', 'key', 'references', 'constraint', 'default', 'cascade', 'begin', 'commit', 'rollback', 'is'],
                types: ['int', 'integer', 'bigint', 'text', 'varchar', 'nvarchar', 'boolean', 'bit', 'timestamp', 'date', 'datetime', 'numeric', 'decimal', 'uuid', 'jsonb'],
                constants: ['null', 'true', 'false'],
                lineComments: ['--'], blockCommentStart: '/*', blockCommentEnd: '*/', stringDelimiters: '\'"', ignoreCase: true
            },
            {
                name: 'bash', aliases: ['sh', 'shell', 'zsh', 'console'],
                keywords: ['if', 'then', 'else', 'elif', 'fi', 'for', 'while', 'until', 'do', 'done', 'case', 'esac', 'function', 'return', 'export', 'local', 'source', 'alias', 'set', 'unset', 'echo', 'cd', 'exit', 'trap', 'shift', 'read', 'declare', 'readonly', 'in'],
                constants: ['true', 'false'],
                lineComments: ['#'], stringDelimiters: '"\'', variablePrefix: '$', multilineStrings: true
            },
            {
                name: 'powershell', aliases: ['ps1', 'pwsh', 'ps', 'posh'],
                keywords: ['begin', 'break', 'catch', 'class', 'continue', 'data', 'define', 'do', 'dynamicparam', 'else', 'elseif', 'end', 'enum', 'exit', 'filter', 'finally', 'for', 'foreach', 'from', 'function', 'hidden', 'if', 'in', 'inlinescript', 'param', 'process', 'return', 'static', 'switch', 'throw', 'trap', 'try', 'until', 'using', 'var', 'while', 'workflow', '-eq', '-ne', '-gt', '-ge', '-lt', '-le', '-like', '-notlike', '-match', '-notmatch', '-contains', '-notcontains', '-in', '-notin', '-replace', '-split', '-join', '-and', '-or', '-not', '-xor', '-is', '-isnot', '-as', '-band', '-bor', '-bxor', '-bnot', '-shl', '-shr', '-f', '-ceq', '-ieq', '-cne', '-ine', '-clike', '-ilike', '-cmatch', '-imatch'],
                types: ['string', 'int', 'long', 'bool', 'double', 'decimal', 'char', 'byte', 'array', 'hashtable', 'pscustomobject', 'psobject', 'datetime', 'timespan', 'guid', 'switch', 'object', 'void', 'scriptblock', 'regex', 'xml', 'uri', 'version', 'ordered'],
                constants: ['$true', '$false', '$null', 'true', 'false', 'null'],
                lineComments: ['#'], blockCommentStart: '<#', blockCommentEnd: '#>', stringDelimiters: '"\'', escapeCharacter: '`',
                multilineStrings: true, ignoreCase: true, annotationPrefix: '[', variablePrefix: '$', hyphenatedCommands: true
            },
            {
                name: 'yaml', aliases: ['yml'], constants: ['true', 'false', 'null', 'yes', 'no', 'on', 'off', '~'],
                lineComments: ['#'], stringDelimiters: '"\'', colonProperties: true, hyphenatedWords: true, indentOnColon: true
            },
            { name: 'markdown', aliases: ['md'], mode: 'markdown', blockCommentStart: '<!--', blockCommentEnd: '-->' },
            { name: 'diff', aliases: ['patch'], mode: 'diff' }
        ];

        private static _builtIn: Map<string, CodeEditorLanguage> | null = null;

        // The language a name or an alias stands for, among an editor's own languages first and then the built-ins; plain
        // text for a name nobody knows.
        public static find(name: string | null | undefined, own?: Map<string, CodeEditorLanguage> | null): CodeEditorLanguage {
            const key = (name || '').trim().toLowerCase();
            const builtIn = CodeEditorTokenizer.builtIns();
            return own?.get(key) ?? builtIn.get(key) ?? builtIn.get('plaintext')!;
        }

        // An editor's own languages (BitCodeEditor.Languages), by every name and alias.
        public static register(languages: CodeEditorLanguageData[] | null | undefined): Map<string, CodeEditorLanguage> | null {
            if (!languages || !languages.length) return null;

            const map = new Map<string, CodeEditorLanguage>();
            for (const data of languages) {
                if (!data || !data.name) continue;
                const language = CodeEditorTokenizer.compile(data);
                for (const n of [data.name, ...(data.aliases || [])]) {
                    if (n) map.set(n.trim().toLowerCase(), language);
                }
            }
            return map;
        }

        private static builtIns() {
            if (CodeEditorTokenizer._builtIn) return CodeEditorTokenizer._builtIn;

            const map = new Map<string, CodeEditorLanguage>();
            for (const data of CodeEditorTokenizer.BUILT_IN) {
                const language = CodeEditorTokenizer.compile(data);
                for (const n of [data.name, ...(data.aliases || [])]) map.set(n, language);
            }
            return CodeEditorTokenizer._builtIn = map;
        }

        public static compile(data: CodeEditorLanguageData): CodeEditorLanguage {
            const ic = !!data.ignoreCase;
            const set = (words?: string[] | null) => new Set((words || []).map(w => ic ? w.toLowerCase() : w));
            const hw = !!data.hyphenatedWords;
            const vp = (data.variablePrefix || '').charAt(0);
            const sp = data.stringPrefixes || '';
            // A dollar sign is a letter of a name unless it starts a variable or a string.
            const dollar = vp !== '$' && sp.indexOf('$') < 0 ? '$' : '';
            const word = hw
                ? new RegExp(`-{0,2}[A-Za-z_${dollar}\\u00C0-\\uFFFF][\\w${dollar}\\u00C0-\\uFFFF-]*`, 'y')
                : new RegExp(`[A-Za-z_${dollar}\\u00C0-\\uFFFF][\\w${dollar}\\u00C0-\\uFFFF]*`, 'y');

            return {
                name: data.name,
                mode: (data.mode || 'general').toLowerCase(),
                kw: set(data.keywords),
                ty: set(data.types),
                co: set(data.constants),
                lc: (data.lineComments || []).filter(c => !!c),
                bs: data.blockCommentStart || '',
                be: data.blockCommentEnd || '',
                sd: data.stringDelimiters || '',
                esc: (data.escapeCharacter ?? '\\').charAt(0),
                ml: !!data.multilineStrings,
                ic,
                colon: !!data.colonProperties,
                hw,
                vp,
                ap: (data.annotationPrefix || '').charAt(0),
                pre: !!data.preprocessor,
                sp,
                raw: !!data.rawStrings,
                hc: !!data.hyphenatedCommands,
                url: !!data.urlFunctions,
                br: CodeEditorTokenizer.pairs(data.brackets),
                colonIndent: !!data.indentOnColon,
                word
            };
        }

        // The bracket pairs of a language: whole pairs only, "()[]{}" when it names none, none for an empty string.
        private static pairs(brackets: string | null | undefined) {
            if (brackets === null || brackets === undefined) return '()[]{}';
            return brackets.length % 2 === 0 ? brackets : brackets.slice(0, -1);
        }

        // Tokenizes one line from the state the line before it ended in: the tokens go into out, and the state the line
        // ends in is returned.
        public static line(language: CodeEditorLanguage, text: string, state: string, out: number[]): string {
            switch (language.mode) {
                case 'plain': return '';
                case 'markup': return CodeEditorTokenizer.markup(text, state, out);
                case 'markdown': return CodeEditorTokenizer.markdown(text, state, out);
                case 'diff': return CodeEditorTokenizer.diff(text, out);
                default: return CodeEditorTokenizer.general(language, text, state, out);
            }
        }

        private static push(out: number[], start: number, end: number, kind: number) {
            if (end > start) out.push(start, end, kind);
        }

        // Where a string that started before from ends: past its closing delimiter, or -1 when the line does not close it.
        // An escaped string skips a character after its escape, a verbatim one (C#'s @"") reads a doubled delimiter as
        // one, and a raw one ends at the first run of its delimiter as long as the one that opened it.
        private static closeString(s: string, from: number, flag: string, delimiter: string, escape: string): number {
            if (flag === 'r') {
                const at = s.indexOf(delimiter, from);
                return at < 0 ? -1 : at + delimiter.length;
            }

            for (let j = from; j < s.length; j++) {
                if (flag === 'e' && escape && s[j] === escape) { j++; continue; }
                if (s.startsWith(delimiter, j)) {
                    if (flag === 'v' && s.startsWith(delimiter, j + 1)) { j++; continue; }
                    return j + delimiter.length;
                }
            }
            return -1;
        }

        private static nextNonSpace(s: string, from: number) {
            let j = from;
            while (j < s.length && (s[j] === ' ' || s[j] === '\t')) j++;
            return j;
        }

        private static general(L: CodeEditorLanguage, s: string, state: string, out: number[]): string {
            const T = CodeEditorTokenizer;
            const n = s.length;
            let i = 0;

            if (state === 'c') {
                const at = L.be ? s.indexOf(L.be) : -1;
                if (at < 0) { T.push(out, 0, n, T.CMT); return 'c'; }
                i = at + L.be.length;
                T.push(out, 0, i, T.CMT);
            } else if (state.charAt(0) === 's') {
                const close = T.closeString(s, 0, state.charAt(1), state.slice(2), L.esc);
                if (close < 0) { T.push(out, 0, n, T.STR); return state; }
                T.push(out, 0, close, T.STR);
                i = close;
            }

            const lineStart = T.nextNonSpace(s, 0);
            if (i === 0 && L.pre && s.charAt(lineStart) === '#') {
                T.push(out, lineStart, n, T.MET);
                return '';
            }

            while (i < n) {
                const c = s[i];

                if (c === ' ' || c === '\t') { i++; continue; }

                // Before the comments: the // of url(https://example.com) is not one.
                if (L.url && (c === 'u' || c === 'U') && s.substr(i, 4).toLowerCase() === 'url(') {
                    const close = s.indexOf(')', i + 4);
                    const end = close < 0 ? n : close;
                    T.push(out, i, i + 3, T.FNC);
                    T.push(out, i + 3, i + 4, T.PNC);
                    T.push(out, i + 4, end, T.STR);
                    if (close >= 0) T.push(out, close, close + 1, T.PNC);
                    i = close < 0 ? n : close + 1;
                    continue;
                }

                if (L.lc.some(p => s.startsWith(p, i))) {
                    // A # inside a word (a URL's fragment, $# in a shell) starts no comment.
                    if (!(c === '#' && i > 0 && /[\w$]/.test(s[i - 1]))) {
                        T.push(out, i, n, T.CMT);
                        return '';
                    }
                }

                if (L.bs && s.startsWith(L.bs, i)) {
                    const at = s.indexOf(L.be, i + L.bs.length);
                    if (at < 0) { T.push(out, i, n, T.CMT); return 'c'; }
                    T.push(out, i, at + L.be.length, T.CMT);
                    i = at + L.be.length;
                    continue;
                }

                // A string, after any prefixes of its language (C#'s @ and $).
                let p = i;
                let verbatim = false;
                while (p < n && L.sp.indexOf(s[p]) >= 0) { if (s[p] === '@') verbatim = true; p++; }
                if (p < n && L.sd.indexOf(s[p]) >= 0) {
                    const d = s[p];
                    let delimiter = d;
                    let flag = verbatim ? 'v' : 'e';
                    if (L.raw && s.startsWith(d + d + d, p)) {
                        let q = p;
                        while (s[q] === d) q++;
                        delimiter = s.slice(p, q);
                        flag = 'r';
                    }

                    const close = T.closeString(s, p + delimiter.length, flag, delimiter, L.esc);
                    if (close < 0) {
                        T.push(out, i, n, T.STR);
                        return L.ml || d === '`' || flag !== 'e' ? 's' + flag + delimiter : '';
                    }

                    const property = L.colon && s.charAt(T.nextNonSpace(s, close)) === ':' && s.charAt(T.nextNonSpace(s, close) + 1) !== ':';
                    T.push(out, i, close, property ? T.PRP : T.STR);
                    i = close;
                    continue;
                }

                if ((c >= '0' && c <= '9') || (c === '.' && s[i + 1] >= '0' && s[i + 1] <= '9')) {
                    T.NUMBER.lastIndex = i;
                    const m = T.NUMBER.exec(s);
                    if (m) {
                        T.push(out, i, i + m[0].length, T.NUM);
                        i += m[0].length;
                        continue;
                    }
                }

                if (L.vp && c === L.vp) {
                    let end = i + 1;
                    if (s[end] === '{') {
                        const close = s.indexOf('}', end);
                        end = close < 0 ? n : close + 1;
                    } else {
                        // A scope is part of the name ($env:Path), a colon after it is not ($gap: 4px).
                        const m = /\w+(?::\w+)?|[@#?$!*\-0-9]/y;
                        m.lastIndex = end;
                        const r = m.exec(s);
                        if (r) end += r[0].length;
                    }
                    if (end > i + 1) {
                        const name = s.slice(i, end);
                        T.push(out, i, end, L.co.has(L.ic ? name.toLowerCase() : name) ? T.CST : T.VRB);
                        i = end;
                        continue;
                    }
                }

                if (L.ap && c === L.ap) {
                    if (c === '[') {
                        // A bracket opens an attribute only at the start of a line, as C# and PowerShell write them.
                        if (i === lineStart) {
                            T.push(out, i, i + 1, T.PNC);
                            L.word.lastIndex = i + 1;
                            const m = L.word.exec(s);
                            if (m) T.push(out, i + 1, i + 1 + m[0].length, T.ATR);
                            i += 1 + (m ? m[0].length : 0);
                            continue;
                        }
                    } else {
                        L.word.lastIndex = i + 1;
                        const m = L.word.exec(s);
                        if (m) {
                            const name = s.slice(i + 1, i + 1 + m[0].length);
                            T.push(out, i, i + 1 + m[0].length, L.kw.has(L.ic ? name.toLowerCase() : name) ? T.KWD : T.ATR);
                            i += 1 + m[0].length;
                            continue;
                        }
                    }
                }

                // PowerShell's -Parameter and its -eq operators, after a space or an opening bracket.
                if (L.hc && c === '-' && /[A-Za-z]/.test(s[i + 1] || '') && (i === 0 || /[\s(]/.test(s[i - 1]))) {
                    const m = /-[A-Za-z]\w*/y;
                    m.lastIndex = i;
                    const r = m.exec(s)!;
                    T.push(out, i, i + r[0].length, L.kw.has(r[0].toLowerCase()) ? T.KWD : T.ATR);
                    i += r[0].length;
                    continue;
                }

                if (L.hc) {
                    const m = /[A-Za-z]\w*(?:-[A-Za-z]\w*)+/y;
                    m.lastIndex = i;
                    const r = m.exec(s);
                    if (r) {
                        T.push(out, i, i + r[0].length, T.FNC);
                        i += r[0].length;
                        continue;
                    }
                }

                L.word.lastIndex = i;
                const w = L.word.exec(s);
                if (w && w[0].length && (L.hw || c !== '-')) {
                    const word = w[0];
                    const key = L.ic ? word.toLowerCase() : word;
                    const end = i + word.length;
                    const next = T.nextNonSpace(s, end);
                    let kind = -1;
                    if (L.kw.has(key)) kind = T.KWD;
                    else if (L.ty.has(key)) kind = T.TYP;
                    else if (L.co.has(key)) kind = T.CST;
                    else if (L.colon && s[next] === ':' && s[next + 1] !== ':') kind = T.PRP;
                    else if (s[end] === '(' || (s[next] === '(' && !L.colon)) kind = T.FNC;
                    if (kind >= 0) T.push(out, i, end, kind);
                    i = end;
                    continue;
                }

                if (T.PUNCTUATION.indexOf(c) >= 0) {
                    T.push(out, i, i + 1, T.PNC);
                    i++;
                    continue;
                }

                T.OPERATOR.lastIndex = i;
                const o = T.OPERATOR.exec(s);
                if (o) {
                    T.push(out, i, i + o[0].length, T.OPR);
                    i += o[0].length;
                    continue;
                }

                i++;
            }

            return '';
        }

        // HTML and XML. The states: '' text, 'mc' inside a comment, 'mt' inside a tag, 'mq"' / "mq'" inside an attribute's
        // quoted value that runs on to the next line.
        private static markup(s: string, state: string, out: number[]): string {
            const T = CodeEditorTokenizer;
            const n = s.length;
            let i = 0;

            if (state === 'mc') {
                const at = s.indexOf('-->');
                if (at < 0) { T.push(out, 0, n, T.CMT); return 'mc'; }
                T.push(out, 0, at + 3, T.CMT);
                i = at + 3;
                state = '';
            } else if (state.startsWith('mq')) {
                const at = s.indexOf(state.charAt(2));
                if (at < 0) { T.push(out, 0, n, T.STR); return state; }
                T.push(out, 0, at + 1, T.STR);
                i = at + 1;
                state = 'mt';
            }

            while (i < n) {
                if (state === 'mt') {
                    const c = s[i];
                    if (c === ' ' || c === '\t') { i++; continue; }
                    if (s.startsWith('/>', i) || s.startsWith('?>', i)) { T.push(out, i, i + 2, T.PNC); i += 2; state = ''; continue; }
                    if (c === '>') { T.push(out, i, i + 1, T.PNC); i++; state = ''; continue; }
                    if (c === '=') { T.push(out, i, i + 1, T.OPR); i++; continue; }
                    if (c === '"' || c === '\'') {
                        const at = s.indexOf(c, i + 1);
                        if (at < 0) { T.push(out, i, n, T.STR); return 'mq' + c; }
                        T.push(out, i, at + 1, T.STR);
                        i = at + 1;
                        continue;
                    }
                    const m = /[^\s"'>\/=]+/y;
                    m.lastIndex = i;
                    const r = m.exec(s);
                    if (r) { T.push(out, i, i + r[0].length, T.ATR); i += r[0].length; continue; }
                    i++;
                    continue;
                }

                if (s.startsWith('<!--', i)) {
                    const at = s.indexOf('-->', i + 4);
                    if (at < 0) { T.push(out, i, n, T.CMT); return 'mc'; }
                    T.push(out, i, at + 3, T.CMT);
                    i = at + 3;
                    continue;
                }

                if (s[i] === '<' && /[A-Za-z\/!?]/.test(s[i + 1] || '')) {
                    const open = /[\/!?]/.test(s[i + 1]) ? 2 : 1;
                    T.push(out, i, i + open, T.PNC);
                    const m = /[A-Za-z_][\w:.\-]*/y;
                    m.lastIndex = i + open;
                    const r = m.exec(s);
                    if (r) T.push(out, i + open, i + open + r[0].length, T.TAG);
                    i += open + (r ? r[0].length : 0);
                    state = 'mt';
                    continue;
                }

                if (s[i] === '&') {
                    const m = /&(?:#\d+|#[xX][\da-fA-F]+|\w+);/y;
                    m.lastIndex = i;
                    const r = m.exec(s);
                    if (r) { T.push(out, i, i + r[0].length, T.CST); i += r[0].length; continue; }
                }

                i++;
            }

            return state;
        }

        // Markdown, a line at a time. The state is 'f' and the fence (``` or ~~~, as long as it was written) inside a
        // fenced code block.
        private static markdown(s: string, state: string, out: number[]): string {
            const T = CodeEditorTokenizer;
            const n = s.length;
            const at = T.nextNonSpace(s, 0);
            const rest = s.slice(at);

            if (state.charAt(0) === 'f') {
                const fence = state.slice(1);
                if (at <= 3 && rest.startsWith(fence) && rest.slice(fence.length).trim() === '') {
                    T.push(out, at, n, T.MET);
                    return '';
                }
                T.push(out, 0, n, T.STR);
                return state;
            }

            if (at <= 3) {
                const fence = /^(`{3,}|~{3,})/.exec(rest);
                if (fence) { T.push(out, at, n, T.MET); return 'f' + fence[1]; }
                if (/^#{1,6}(\s|$)/.test(rest)) { T.push(out, at, n, T.KWD); return ''; }
                if (/^([-*_])(\s*\1){2,}\s*$/.test(rest)) { T.push(out, at, n, T.MET); return ''; }
            }

            let i = at;
            while (s[i] === '>') {
                T.push(out, i, i + 1, T.PNC);
                i = T.nextNonSpace(s, i + 1);
            }

            const marker = /(?:[-*+]|\d{1,9}[.)])(?=\s|$)/y;
            marker.lastIndex = i;
            const m = marker.exec(s);
            if (m) {
                T.push(out, i, i + m[0].length, T.PNC);
                i = T.nextNonSpace(s, i + m[0].length);
                const task = /\[[ xX]\]/y;
                task.lastIndex = i;
                if (task.exec(s)) { T.push(out, i, i + 3, T.CST); i += 3; }
            }

            while (i < n) {
                const c = s[i];
                if (c === '`') {
                    let q = i;
                    while (s[q] === '`') q++;
                    const run = s.slice(i, q);
                    const close = s.indexOf(run, q);
                    if (close >= 0) { T.push(out, i, close + run.length, T.STR); i = close + run.length; continue; }
                    i = q;
                    continue;
                }
                if (c === ']' && s[i + 1] === '(') {
                    const close = s.indexOf(')', i + 2);
                    if (close >= 0) {
                        T.push(out, i, i + 2, T.PNC);
                        T.push(out, i + 2, close, T.ATR);
                        T.push(out, close, close + 1, T.PNC);
                        i = close + 1;
                        continue;
                    }
                }
                if ((c === '*' || c === '_') && s[i + 1] === c) {
                    const close = s.indexOf(c + c, i + 2);
                    if (close > i + 2) { T.push(out, i, close + 2, T.KWD); i = close + 2; continue; }
                }
                if (c === '<' && /^<(https?:|mailto:)[^>\s]*>/.test(s.slice(i))) {
                    const close = s.indexOf('>', i);
                    T.push(out, i, close + 1, T.ATR);
                    i = close + 1;
                    continue;
                }
                i++;
            }

            return '';
        }

        private static diff(s: string, out: number[]): string {
            const T = CodeEditorTokenizer;
            const n = s.length;
            if (/^(diff |index |\+\+\+ |--- |@@)/.test(s)) T.push(out, 0, n, T.MET);
            else if (s[0] === '+') T.push(out, 0, n, T.INS);
            else if (s[0] === '-') T.push(out, 0, n, T.DEL);
            return '';
        }
    }
}
