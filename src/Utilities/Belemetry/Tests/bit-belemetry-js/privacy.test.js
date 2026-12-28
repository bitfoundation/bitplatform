import { describe, expect, it } from 'vitest';
import { resolveConfig } from '../../Bit.Belemetry/Scripts/config.ts';
import { applyPrivacy, cleanBody, isVersionKey,luhn, redactQuery, redactUrl, scrub, scrubUrl } from '../../Bit.Belemetry/Scripts/privacy.ts';
import { log, span } from './helpers.js';

const privacy = (overrides = {}) => ({ ...resolveConfig().privacy, ...overrides });

describe('redactUrl', () => {
    it('redacts configured query parameters case-insensitively and strips the fragment', () => {
        expect(redactUrl('https://x.test/cb?Token=abc&page=2&access_token=z#frag', privacy()))
            .toBe('https://x.test/cb?Token=REDACTED&page=2&access_token=REDACTED');
    });

    it('keeps the fragment when configured, redacting parameters in it', () => {
        expect(redactUrl('https://x.test/#access_token=abc&state=1', privacy({ stripFragment: false })))
            .toBe('https://x.test/#access_token=REDACTED&state=1');
    });

    it('strips the whole query string when configured', () => {
        expect(redactUrl('https://x.test/a?b=1#c', privacy({ stripQueryString: true }))).toBe('https://x.test/a');
    });

    it('resolves relative URLs and removes credentials', () => {
        expect(redactUrl('/p?q=1', privacy())).toBe(location.origin + '/p?q=1');
        expect(redactUrl('https://user:pw@x.test/', privacy())).toBe('https://x.test/');
    });

    it('matches encoded parameter names', () => {
        expect(redactUrl('https://x.test/?api%5Fkey=1', privacy())).toBe('https://x.test/?api%5Fkey=REDACTED');
    });

    it('redacts the query of a fragment route (as the C# side does)', () => {
        expect(redactUrl('https://x.test/#/cb?access_token=abc&state=1', privacy({ stripFragment: false })))
            .toBe('https://x.test/#/cb?access_token=REDACTED&state=1');
    });
});

describe('redactQuery', () => {
    it('redacts a bare query string, a prefixed one and a fragment', () => {
        const names = { token: true, code: true };
        expect(redactQuery('token=abc&page=2', names)).toBe('token=REDACTED&page=2');
        expect(redactQuery('?code=1&x=2', names)).toBe('?code=REDACTED&x=2');
        expect(redactQuery('#token=a', names)).toBe('#token=REDACTED');
        expect(redactQuery('page=2', names)).toBe('page=2');
    });
});

describe('scrub', () => {
    it('replaces emails, JWTs and bearer tokens', () => {
        expect(scrub('mail john.doe+x@example.co.uk now')).toBe('mail [email] now');
        expect(scrub('t=eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig-_x')).toBe('t=[jwt]');
        expect(scrub('Authorization: Bearer abc.def-123=')).toBe('Authorization: Bearer [token]');
    });

    it('replaces Luhn-valid card numbers only', () => {
        expect(luhn('4111111111111111')).toBe(true);
        expect(luhn('4111111111111112')).toBe(false);
        expect(scrub('card 4111 1111 1111 1111 ok')).toBe('card [card] ok');
        expect(scrub('card 4111-1111-1111-1111')).toBe('card [card]');
        expect(scrub('order 4111111111111112')).toBe('order 4111111111111112');
        expect(scrub('short 4242424242')).toBe('short 4242424242');
    });

    it('keeps an all-zero id, a repeated digit and a leading 0, which pass the checksum but are no card (as the C# side does)', () => {
        expect(luhn('0000000000000000') && luhn('8888888888888888') && luhn('0412345678901233')).toBe(true);
        expect(scrub('ParentId 0000000000000000')).toBe('ParentId 0000000000000000');
        expect(scrub('8888888888888888 0412345678901233')).toBe('8888888888888888 0412345678901233');
        expect(scrub('4111111111111111')).toBe('[card]');
    });

    it('replaces IPv4 addresses', () => {
        expect(scrub('from 192.168.0.12:443')).toBe('from [ip]:443');
        expect(scrub('not 999.1.1.1')).toBe('not 999.1.1.1');
    });

    it('keeps .NET assembly versions', () => {
        expect(scrub('System.Private.CoreLib, Version=10.0.0.0, Culture=neutral')).toBe('System.Private.CoreLib, Version=10.0.0.0, Culture=neutral');
        expect(scrub('Version=8.0.0.0 at 10.0.0.1')).toBe('Version=8.0.0.0 at [ip]');
    });
});

describe('applyPrivacy', () => {
    it('cleans log bodies, URL attributes and messages', () => {
        const record = log({
            body: 'failed for a@b.io',
            attributes: { 'url.full': 'https://x.test/?code=1#x', 'page.referrer': 'https://r.test/?email=a@b.io', 'exception.stacktrace': 'at 10.1.2.3', tags: ['a@b.io'], 'session.id': '4111111111111111' },
        });
        applyPrivacy(record, privacy());
        expect(record.body).toBe('failed for [email]');
        expect(record.attributes).toEqual({
            'url.full': 'https://x.test/?code=REDACTED',
            'page.referrer': 'https://r.test/?email=REDACTED',
            'exception.stacktrace': 'at [ip]',
            tags: ['[email]'],
            'session.id': '4111111111111111',
        });
    });

    it('cleans spans and their events', () => {
        const record = span({ status: { code: 2, message: 'Bearer abc' }, events: [{ name: 'e', time: 1, attributes: { 'url.full': 'https://x.test/?secret=1' } }] });
        applyPrivacy(record, privacy());
        expect(record.status.message).toBe('Bearer [token]');
        expect(record.events[0].attributes['url.full']).toBe('https://x.test/?secret=REDACTED');
    });

    it('redacts the URLs in a log body and the QueryString and Uri values, as the C# side does', () => {
        const record = log({
            body: 'Request starting HTTP/1.1 GET https://x.test/orders?token=abc&page=2 - - -',
            attributes: { QueryString: '?token=abc&page=2', Uri: 'https://api.test/v1?api_key=k&q=1', Path: '/orders' },
        });
        applyPrivacy(record, privacy());
        expect(record.body).toBe('Request starting HTTP/1.1 GET https://x.test/orders?token=REDACTED&page=2 - - -');
        expect(record.attributes).toEqual({ QueryString: '?token=REDACTED&page=2', Uri: 'https://api.test/v1?api_key=REDACTED&q=1', Path: '/orders' });

        const stripped = log({ body: 'GET https://x.test/a?token=abc', attributes: { QueryString: '?token=abc' } });
        applyPrivacy(stripped, privacy({ stripQueryString: true }));
        expect(stripped.body).toBe('GET https://x.test/a');
        expect(stripped.attributes).toEqual({});
    });

    it('cleans a log body in one pass: a URL keeps its host, as a URL attribute does, and the text around it is scrubbed', () => {
        const record = log({ body: 'GET http://10.0.0.5:5000/api/10.1.2.3?token=x&email=a@b.io from 10.0.0.9, then http://10.0.0.6/health' });
        applyPrivacy(record, privacy());
        expect(record.body).toBe('GET http://10.0.0.5:5000/api/[ip]?token=REDACTED&email=REDACTED from [ip], then http://10.0.0.6/health');
    });

    it('cleans each URL of a log body: comma separated, with apostrophes, or relative (the C# cases)', () => {
        const body = (text, options) => cleanBody(text, privacy(options));

        // A comma before another URL ends the first: the second's query is redacted on its own.
        expect(body('GET https://a.test/x?page=1,https://b.test/y?token=2')).toBe('GET https://a.test/x?page=1,https://b.test/y?token=REDACTED');
        expect(body('ids https://a.test/x?ids=1,2&token=3')).toBe('ids https://a.test/x?ids=1,2&token=REDACTED');

        // An apostrophe inside a URL does not end it; one that opened it does.
        expect(body("Fetched https://x.test/books/O'Reilly?token=abc&page=2")).toBe("Fetched https://x.test/books/O'Reilly?token=REDACTED&page=2");
        expect(body("Fetched https://x.test/books/O'Reilly?token=abc", { stripQueryString: true })).toBe("Fetched https://x.test/books/O'Reilly");
        expect(body("url 'https://x.test/a?token=1' and 'https://x.test/b?code=2'")).toBe("url 'https://x.test/a?token=REDACTED' and 'https://x.test/b?code=REDACTED'");

        // A relative path with a query, kept relative.
        expect(body('Redirecting to /callback?code=abc&state=1')).toBe('Redirecting to /callback?code=REDACTED&state=1');
        expect(body('GET https://x.test/a?token=1 then /b?api_key=k&page=2 path=/c?secret=s'))
            .toBe('GET https://x.test/a?token=REDACTED then /b?api_key=REDACTED&page=2 path=/c?secret=REDACTED');

        // Right after a word or a digit.
        const word = 'a'.repeat(50);
        expect(body(`${word}https://x.test/a?token=1 7https://x.test/a?token=2`)).toBe(`${word}https://x.test/a?token=REDACTED 7https://x.test/a?token=REDACTED`);

        // No path: a question mark alone, or a slash inside a word.
        expect(body('Are you sure? and/or?x=1 1/2?')).toBe('Are you sure? and/or?x=1 1/2?');
    });

    it("redacts the URLs in an exception's text and a span's status, a frame keeping its line and column (the C# cases)", () => {
        const record = log({
            attributes: {
                'exception.message': 'GET https://x.test/a?token=abc from 10.0.0.9 failed',
                'exception.stacktrace': 'Error: no answer from /b?code=1\n'
                    + '    at HTMLButtonElement.onclick (https://x.test/confirm?token=abc:12:34)\n'
                    + '    at eval (eval at run (https://x.test/confirm?page=2&token=abc:5:6), <anonymous>:1:1)\n'
                    + 'run@http://10.0.0.5:5000/app.js?v=2:7:8\n'
                    + '    at https://x.test/app.js:9:10\n'
                    + '    at old (https://x.test/confirm?token=abc:12)',
            },
        });
        const stack = 'Error: no answer from /b?code=REDACTED\n'
            + '    at HTMLButtonElement.onclick (https://x.test/confirm?token=REDACTED:12:34)\n'
            + '    at eval (eval at run (https://x.test/confirm?page=2&token=REDACTED:5:6), <anonymous>:1:1)\n'
            + 'run@http://10.0.0.5:5000/app.js?v=2:7:8\n'
            + '    at https://x.test/app.js:9:10\n'
            + '    at old (https://x.test/confirm?token=REDACTED:12)';
        applyPrivacy(record, privacy());
        expect(record.attributes).toEqual({ 'exception.message': 'GET https://x.test/a?token=REDACTED from [ip] failed', 'exception.stacktrace': stack });

        // A relayed record goes through the same rules again on the server.
        applyPrivacy(record, privacy());
        expect(record.attributes['exception.stacktrace']).toBe(stack);

        const failed = span({ status: { code: 2, message: 'GET https://x.test/a?token=abc:12:34' }, events: [{ name: 'exception', time: 1, attributes: { 'exception.message': '/b?code=1' } }] });
        applyPrivacy(failed, privacy({ scrubPatterns: false }));
        expect(failed.status.message).toBe('GET https://x.test/a?token=REDACTED');
        expect(failed.events[0].attributes['exception.message']).toBe('/b?code=REDACTED');
    });

    it('redacts a bearer token after a space in a URL (the C# cases)', () => {
        const body = text => {
            const record = log({ body: text });
            applyPrivacy(record, privacy());
            return record.body;
        };
        expect(body('GET https://x.test/a?note=Bearer abc.DEF-123 failed')).toBe('GET https://x.test/a?note=Bearer [token] failed');
        expect(body('GET https://x.test/a?token=Bearer abc.DEF-123')).toBe('GET https://x.test/a?token=REDACTED [token]');
        // A URL after the word is still redacted as one.
        expect(body('Bearer https://x.test/a?token=abc')).toBe('Bearer https://x.test/a?token=REDACTED');

        // So is a relative one: its path is no token, and without it the rest is no URL to redact.
        expect(body('Bearer /callback?code=abc')).toBe('Bearer /callback?code=REDACTED');
        expect(body('Bearer redirect=/cb?code=abc')).toBe('Bearer [token]/cb?code=REDACTED');
        expect(body('token_type=Bearer\n/cb?code=abc')).toBe('token_type=Bearer\n/cb?code=REDACTED');
        expect(body('/a?type=Bearer redirect=/cb?code=abc')).toBe('/a?type=Bearer [token]/cb?code=REDACTED');
        // The next line holds no token.
        expect(body('/a?type=Bearer\n    at f (https://x.test/a.js:1:2)')).toBe('/a?type=Bearer\n    at f (https://x.test/a.js:1:2)');
        expect(cleanBody('/a?type=Bearer abc', privacy({ scrubPatterns: false }))).toBe('/a?type=Bearer abc');
    });

    it.each([
        ['next=https://y.test/a?token=abc&page=2', 'next=https://y.test/a?token=REDACTED&page=2'],
        ['next=https://y.test/a?x=1?token=abc', 'next=https://y.test/a?x=1?token=REDACTED'],
        ['returnUrl=%2Fcallback%3Fcode%3Dabc%26state%3D1&page=2', 'returnUrl=%2Fcallback%3Fcode%3DREDACTED%26state%3D1&page=2'],
        ['returnUrl=%2fcallback%3fstate%3d1%26code%3dabc', 'returnUrl=%2fcallback%3fstate%3d1%26code%3dREDACTED'],
        ['a=%2Fb%3Fnext%3D%252Fc%253Ftoken%253Dabc%2526x%253D1%26y%3D2', 'a=%2Fb%3Fnext%3D%252Fc%253Ftoken%253DREDACTED%2526x%253D1%26y%3D2'],
        ['next=%2Fcb%23access%255Ftoken%3Dabc', 'next=%2Fcb%23access%255Ftoken%3DREDACTED'],
        ['token=a?b=1%26c%3D2&page=2', 'token=REDACTED&page=2'],
        ['q=what%3F&r=50%25&s=a%3Db', 'q=what%3F&r=50%25&s=a%3Db'],
        ['returnUrl=%2Fcb%3Fcode%3Dab%23cd%26state%3D1&page=2', 'returnUrl=%2Fcb%3Fcode%3DREDACTED%26state%3D1&page=2'],
    ])('redacts the URLs that parameters hold: %s (the C# cases)', (query, expected) => {
        const record = log({ body: `GET /p?${query} failed`, attributes: { 'url.full': `https://x.test/p?${query}`, 'url.query': query } });
        // A relayed record goes through the same rules again on the server.
        for (let i = 0; i < 2; i++) {
            applyPrivacy(record, privacy());
            expect(record.body).toBe(`GET /p?${expected} failed`);
            expect(record.attributes).toEqual({ 'url.full': `https://x.test/p?${expected}`, 'url.query': expected });
        }
    });

    it.each([
        ['/login/%2Fcb%3Fcode%3Dabc%26state%3D1', '/login/%2Fcb%3Fcode%3DREDACTED%26state%3D1'],
        ['/go/https%3a%2f%2fy.test%2fa%3ftoken%3dabc', '/go/https%3a%2f%2fy.test%2fa%3ftoken%3dREDACTED'],
        ['/a/%252Fcb%253Fcode%253Dabc', '/a/%252Fcb%253Fcode%253DREDACTED'],
        ['/a/%2Fcb%23access_token%3Dabc', '/a/%2Fcb%23access_token%3DREDACTED'],
        ['/token%3Dabc/50%25/caf%C3%A9%20x', '/token%3Dabc/50%25/caf%C3%A9%20x'],
    ])('redacts the URLs that a path holds: %s (the C# cases)', (path, expected) => {
        const attributes = p => ({ 'url.full': `https://x.test${p}`, 'page.referrer': `https://x.test${p}?token=REDACTED`, 'url.path': p, 'url.template': p, RequestPath: p, 'http.target': p });
        const record = log({ body: `GET https://x.test${path} then ${path} failed`, attributes: { ...attributes(path), Path: decodeURIComponent(path) } });
        for (let i = 0; i < 2; i++) {
            applyPrivacy(record, privacy());
            expect(record.body).toBe(`GET https://x.test${expected} then ${expected} failed`);
            expect(record.attributes).toEqual({ ...attributes(expected), Path: decodeURIComponent(expected) });
        }
    });

    it.each([
        ['next=https://jane:pw@10.0.0.5/a&x=1@2', 'next=https://10.0.0.5/a&x=1@2'],
        ['next=https%3A%2F%2Fjane%3Apw%4010.0.0.5%2Fa%26x%3D1%402', 'next=https%3A%2F%2F10.0.0.5%2Fa%26x%3D1%402'],
        ['next=https%253a%252f%252fjane%253apw%2540y.test', 'next=https%253a%252f%252fy.test'],
        ['next=https:%2F%2Fjane:pw%40y.test%2Fa', 'next=https:%2F%2Fy.test%2Fa'],
        ['next=https%3A//jane%3Apw%40y.test/a', 'next=https%3A//y.test/a'],
        ['next=https://jane:p%2Fw@y.test/a', 'next=https://y.test/a'],
        ['next=https%3A%2F%2Fjane%3Ap%252Fw%40y.test%2Fa', 'next=https%3A%2F%2Fy.test%2Fa'],
        ['next=https%3A%2F%2Fjane%3Ap%2526w%40y.test%2Fa', 'next=https%3A%2F%2Fy.test%2Fa'],
        ['next=https%3A%2F%2Fjane%3Ap%26w%40y.test%2Fa', 'next=https%3A%2F%2Fy.test%2Fa'],
        ['next=https%253A%252F%252Fjane%253Ap%252523w%2540y.test', 'next=https%253A%252F%252Fy.test'],
        ['next=https%3A%2F%2Fjane%3Ap%253Ftoken%253Dw%40y.test%2Fa', 'next=https%3A%2F%2Fy.test%2Fa'],
        ['text=https%3A%2F%2Fy.test%20via%20%40jane', 'text=https%3A%2F%2Fy.test%20via%20%40jane'],
        ['text=https%3A%2F%2Fy.test+via+%40jane', 'text=https%3A%2F%2Fy.test+via+%40jane'],
        ['next=https%3A%2F%2Fy.test%2Fusers%2F@jane', 'next=https%3A%2F%2Fy.test%2Fusers%2F@jane'],
        ['next=https%3A%2F%2Fy.test&by=@jane', 'next=https%3A%2F%2Fy.test&by=@jane'],
    ])('drops the credentials of the URLs that a URL holds: %s (the C# cases)', (query, expected) => {
        const attributes = q => ({ 'url.full': `https://x.test/p?${q}`, 'url.query': q, 'url.path': `/p/${q}` });
        const record = log({ body: `GET /p?${query} failed`, attributes: attributes(query) });
        applyPrivacy(record, privacy({ scrubPatterns: false }));
        expect(record.body).toBe(`GET /p?${expected} failed`);
        expect(record.attributes).toEqual(attributes(expected));
    });

    it('redacts a URL attribute that no parser accepts', () => {
        expect(redactUrl('https://jane:pw@x.test:port/a?token=abc', privacy())).toBe('https://x.test:port/a?token=REDACTED');
    });

    it('redacts a value with a number sign in it whole (the C# cases)', () => {
        const record = log({ attributes: { 'url.query': 'password=pa#ss&x=1', QueryString: '?password=pa#ss&x=1', 'url.full': 'https://x.test/a#access_token=abc#def&x=1' } });
        applyPrivacy(record, privacy({ stripFragment: false }));
        expect(record.attributes).toEqual({
            'url.query': 'password=REDACTED&x=1', QueryString: '?password=REDACTED&x=1', 'url.full': 'https://x.test/a#access_token=REDACTED&x=1',
        });
    });

    it('passes over what is no string in an array of paths', () => {
        const record = log({ attributes: { 'url.path': ['/a/%2Fcb%3Fcode%3Dabc', null, 1] } });
        applyPrivacy(record, privacy());
        expect(record.attributes['url.path']).toEqual(['/a/%2Fcb%3Fcode%3DREDACTED', null, 1]);
    });

    it('still finds an absolute URL after a path without a query (the C# cases)', () => {
        const body = text => cleanBody(text, privacy());
        expect(body('50% /a=/b=http://10.0.0.5/c')).toBe('50% /a=/b=http://10.0.0.5/c');
        expect(body("why? '/a' /b,/c?token=abc")).toBe("why? '/a' /b,/c?token=REDACTED");
        expect(body("why? '/a/b'/c?token=abc")).toBe("why? '/a/b'/c?token=REDACTED");
        // The path itself is text.
        expect(body('50% /u/jane@example.com 10.0.0.9')).toBe('50% /u/[email] [ip]');
    });

    it.each(['=/', '(/', '=/%25'])('reads a long run of paths in linear time: %s', path => {
        const text = path.repeat(200_000) + ' 50%';
        expect(cleanBody(text, privacy())).toBe(text);
    }, 10_000);

    it('scrubs a relative URL whose parameter holds an absolute one (the C# case)', () => {
        // The "://" is not this URL's, which has no host to keep.
        expect(cleanBody('GET /u/jane@example.com?next=https://y.test/a', privacy())).toBe('GET /u/[email]?next=https://y.test/a');
    });

    it.each(['é', 'آدرس', '地址'])('scrubs a value right next to a non-ASCII letter: %s (the C# cases)', word => {
        expect(scrub(`${word}10.1.2.3${word}`)).toBe(`${word}[ip]${word}`);
        expect(scrub(`${word}4111 1111 1111 1111${word}`)).toBe(`${word}[card]${word}`);
        expect(scrub(`${word}Bearer abc.DEF${word}`)).toBe(`${word}Bearer [token]${word}`);
        expect(scrub(`${word}eyJhbGci.eyJzdWIi.c2ln${word}`)).toBe(`${word}[jwt]${word}`);
        expect(cleanBody(`/a?q=${word}Bearer abc.DEF`, privacy())).toBe(`/a?q=${word}Bearer [token]`);
        // An ASCII one does not end a word.
        expect(scrub('v10.1.2.3 _10.1.2.3 10.1.2.3x')).toBe('v10.1.2.3 _10.1.2.3 10.1.2.3x');
    });

    it('keeps a position in a stack frame only (the C# cases)', () => {
        const body = text => cleanBody(text, privacy());
        // In the message, the digits are the token's.
        expect(body('Error: GET https://x.test/a?token=abc:123456\n    at f (https://x.test/a?token=abc:1:2)'))
            .toBe('Error: GET https://x.test/a?token=REDACTED\n    at f (https://x.test/a?token=REDACTED:1:2)');
        expect(body('f@https://x.test/a?token=abc:1:2\n@blob:https://x.test/b?token=abc:3:4'))
            .toBe('f@https://x.test/a?token=REDACTED:1:2\n@blob:https://x.test/b?token=REDACTED:3:4');
        // Too long for a line.
        expect(body('    at f (https://x.test/card:4111111111111111)')).toBe('    at f (https://x.test/card:[card])');
    });

    it.each([
        ['at checkout received https://x.test/a?token=abc:12:34', 'at checkout received https://x.test/a?token=REDACTED'],
        ['at checkout received (https://x.test/a?token=abc:12:34)', 'at checkout received (https://x.test/a?token=REDACTED'],
        ['at https://x.test/a?token=abc:123456', 'at https://x.test/a?token=REDACTED'],
        ['    at async https://x.test/a?token=abc:1:2', '    at async https://x.test/a?token=REDACTED:1:2'],
        ['    at async Object.f [as g] (https://x.test/a?token=abc:1:2)', '    at async Object.f [as g] (https://x.test/a?token=REDACTED:1:2)'],
        ['    at new Foo (https://x.test/a?token=abc:1:2)', '    at new Foo (https://x.test/a?token=REDACTED:1:2)'],
        ['    at eval (eval at f (https://x.test/a?token=abc:1:2), <anonymous>:3:4)', '    at eval (eval at f (https://x.test/a?token=REDACTED:1:2), <anonymous>:3:4)'],
    ])('takes a line that starts with "at" for a frame by its shape: %s (the C# cases)', (text, expected) => {
        expect(cleanBody(text, privacy())).toBe(expected);
    });

    it.each([
        ['GET /p?note=Bearer\nabc.DEF-123 failed', 'GET /p?note=Bearer [token] failed'],
        ['GET /p?note=Bearer\r\n  abc.DEF-123', 'GET /p?note=Bearer [token]'],
        ['/a?type=Bearer\r\n   at Foo.Bar()', '/a?type=Bearer\r\n   at Foo.Bar()'],
        ['/a?type=Bearer\r\n ---> System.Exception: x', '/a?type=Bearer\r\n ---> System.Exception: x'],
        ['/a?type=Bearer\nf@https://x.test/a.js:1:2', '/a?type=Bearer\nf@https://x.test/a.js:1:2'],
        ['/a?type=Bearer\nsetTimeout handler*@blob:https://x.test/a.js:1:2', '/a?type=Bearer\nsetTimeout handler*@blob:https://x.test/a.js:1:2'],
    ])('scrubs a bearer token on the line after a URL, but no frame: %j (the C# cases)', (text, expected) => {
        expect(cleanBody(text, privacy())).toBe(expected);
        expect(cleanBody(text, privacy({ scrubPatterns: false }))).toBe(text);
    });

    it.each([
        ['a%26b=secret&x=1', 'a%26b=REDACTED&x=1'],
        ['x=1&api%3Dkey=secret%26y&z=2', 'x=1&api%3Dkey=REDACTED&z=2'],
        ['what%3f=secret', 'what%3f=REDACTED'],
        ['next=%2Fcb%3Fx%3D1%26a%2526b%3Dsecret%26y%3D2', 'next=%2Fcb%3Fx%3D1%26a%2526b%3DREDACTED%26y%3D2'],
        ['a%26c=1&b=2&%26=3', 'a%26c=1&b=2&%26=3'],
    ])('redacts a configured name that holds a delimiter: %s (the C# cases)', (query, expected) => {
        const p = privacy({ redactQueryParameters: ['a&b', 'api=key', 'what?'] });
        expect(redactUrl(`https://x.test/p?${query}`, p)).toBe(`https://x.test/p?${expected}`);
        expect(cleanBody(`GET /p?${query} failed`, p)).toBe(`GET /p?${expected} failed`);
    });

    it('keeps a URL in a text as given, without its credentials (the C# cases)', () => {
        const body = text => cleanBody(text, privacy({ scrubPatterns: false }));
        expect(body('at webpack-internal:///./a.js?q=é&token=abc:1:2')).toBe('at webpack-internal:///./a.js?q=é&token=REDACTED:1:2');
        // One no parser accepts.
        expect(body('GET https://x.test:port/a?token=abc')).toBe('GET https://x.test:port/a?token=REDACTED');
        expect(body('GET https://jane:pw@x.test/a')).toBe('GET https://x.test/a');
    });

    it('redacts an array of exception texts', () => {
        const record = log({ attributes: { 'exception.message': ['GET https://x.test/a?token=abc', 'plain'] } });
        applyPrivacy(record, privacy());
        expect(record.attributes['exception.message']).toEqual(['GET https://x.test/a?token=REDACTED', 'plain']);
    });

    it('reads a long line after a bearer word in linear time', () => {
        const text = '/a?type=Bearer\n' + '*'.repeat(1_000_000);
        expect(cleanBody(text, privacy())).toBe(text);
    }, 10_000);

    it('reads a long run of dotted text in linear time', () => {
        const text = 'a.'.repeat(500_000) + '?';
        expect(cleanBody(text, privacy())).toBe(text);
    }, 10_000);

    it('redacts http.target as a URL, kept relative (as the C# side does)', () => {
        const record = log({ attributes: { 'http.target': '/orders?token=abc&page=2#access_token=z' } });
        applyPrivacy(record, privacy({ stripFragment: false }));
        expect(record.attributes['http.target']).toBe('/orders?token=REDACTED&page=2#access_token=REDACTED');

        const stripped = log({ attributes: { 'http.target': '/orders?token=abc#f' } });
        applyPrivacy(stripped, privacy({ stripQueryString: true }));
        expect(stripped.attributes['http.target']).toBe('/orders');
    });

    it('does not scrub patterns when disabled', () => {
        const record = log({ body: 'a@b.io' });
        applyPrivacy(record, privacy({ scrubPatterns: false }));
        expect(record.body).toBe('a@b.io');
    });

    it('removes blocked attributes from records and span events (exact, case-sensitive keys)', () => {
        const record = span({
            attributes: { 'url.full': 'https://x.test/', 'tenant.plan': 's', 'Tenant.Plan': 'kept' },
            events: [{ name: 'e', time: 1, attributes: { 'tenant.plan': 's', other: 1 } }],
        });
        applyPrivacy(record, privacy({ blockedAttributes: ['tenant.plan'] }));
        expect(record.attributes).toEqual({ 'url.full': 'https://x.test/', 'Tenant.Plan': 'kept' });
        expect(record.events[0].attributes).toEqual({ other: 1 });

        const entry = log({ attributes: { 'tenant.plan': 's' } });
        applyPrivacy(entry, privacy({ blockedAttributes: ['tenant.plan'] }));
        expect(entry.attributes).toEqual({});
    });

    it('redacts the values of sensitive names, whole key or last segment, case-insensitively', () => {
        const record = log({
            attributes: {
                Password: 'hunter2', 'user.password': 'x', 'http.request.header.authorization': ['Basic abc'], 'http.response.header.set-cookie': 'a=b',
                'auth.token': 42, password_policy: 'strict', 'author.name': 'Jane', 'session.id': 'kept',
            },
        });
        applyPrivacy(record, privacy());
        expect(record.attributes).toEqual({
            Password: 'REDACTED', 'user.password': 'REDACTED', 'http.request.header.authorization': 'REDACTED', 'http.response.header.set-cookie': 'REDACTED',
            'auth.token': 'REDACTED', password_policy: 'strict', 'author.name': 'Jane', 'session.id': 'kept',
        });

        const prefixed = log({ attributes: { 'http.request.header.x-tenant': 't', 'other.header': 'h' } });
        applyPrivacy(prefixed, privacy({ redactedAttributes: ['http.request.header.*'] }));
        expect(prefixed.attributes).toEqual({ 'http.request.header.x-tenant': 'REDACTED', 'other.header': 'h' });
    });

    it('keeps the four-part values of version-named keys, as the C# side does', () => {
        const record = log({
            attributes: {
                AppVersion: '1.2.0.0', 'app.version': '10.0.0.1', build_version: '2.0.0.5', Versions: ['1.0.0.0', '1.0.0.1'],
                conversion: '1.2.3.4', 'api.version': 'jane@example.com 1.2.3.4',
            },
        });
        applyPrivacy(record, privacy());
        expect(record.attributes).toEqual({
            AppVersion: '1.2.0.0', 'app.version': '10.0.0.1', build_version: '2.0.0.5', Versions: ['[ip]', '[ip]'],
            conversion: '[ip]', 'api.version': '[email] 1.2.3.4',
        });
        expect(isVersionKey('os.Version')).toBe(true);
        expect(isVersionKey('aversion')).toBe(false);
    });

    it('lets a redacted name win over the host exemption, and touches the ids only to remove a blocked one', () => {
        const record = log({ attributes: { 'user_agent.original': 'Mozilla/5.0', 'server.address': '10.0.0.5', 'session.id': 's1', 'user.id': 'u1' } });
        applyPrivacy(record, privacy({ redactedAttributes: [...resolveConfig().privacy.redactedAttributes, 'user_agent.original', 'session.id'], blockedAttributes: ['user.id'] }));
        // Consent governs the ids, not the redaction rules; blocking one is the operator's explicit choice.
        expect(record.attributes).toEqual({ 'user_agent.original': 'REDACTED', 'server.address': '10.0.0.5', 'session.id': 's1' });
    });

    it('does not mistake a key named like an Object member for a configured name', () => {
        const record = log({ attributes: { constructor: 'a', toString: 'b', valueOf: 'c', 'url.full': 'https://x.test/?constructor=1&__proto__=2&toString=3' } });
        applyPrivacy(record, privacy());
        expect(record.attributes).toEqual({ constructor: 'a', toString: 'b', valueOf: 'c', 'url.full': 'https://x.test/?constructor=1&__proto__=2&toString=3' });
        expect(redactQuery('constructor=1&token=2', { token: true })).toBe('constructor=1&token=REDACTED');
    });

    it('redacts the signatures of pre-signed storage URLs by default', () => {
        expect(redactUrl('https://b.s3.test/o?X-Amz-Credential=AKIA&X-Amz-Signature=abc&X-Amz-Expires=60', privacy()))
            .toBe('https://b.s3.test/o?X-Amz-Credential=REDACTED&X-Amz-Signature=REDACTED&X-Amz-Expires=60');
        expect(redactUrl('https://storage.test/o?X-Goog-Signature=abc', privacy())).toBe('https://storage.test/o?X-Goog-Signature=REDACTED');
    });

    it('keeps the server host of URLs and server.address, IP literals included', () => {
        const record = span({ attributes: { 'url.full': 'http://10.0.0.5:5000/orders/10.1.2.3?email=a@b.io', 'server.address': '10.0.0.5', 'client.address': '10.9.9.9' } });
        applyPrivacy(record, privacy());
        expect(record.attributes).toEqual({
            'url.full': 'http://10.0.0.5:5000/orders/[ip]?email=REDACTED',
            'server.address': '10.0.0.5',
            'client.address': '[ip]',
        });
        expect(scrubUrl('https://user:pw@x.test/a/jane@example.com')).toBe('https://x.test/a/[email]');
        expect(scrubUrl('from 10.0.0.1')).toBe('from [ip]');
    });

    it('blocks nothing by default', () => {
        expect(resolveConfig().privacy.blockedAttributes).toEqual([]);
    });

    it('redacts url.query like a URL, and drops it with the query string', () => {
        const record = log({ attributes: { 'url.query': 'token=abc&mail=jane@example.com' } });
        applyPrivacy(record, privacy());
        expect(record.attributes['url.query']).toBe('token=REDACTED&mail=[email]');

        const stripped = log({ attributes: { 'url.query': 'a=1', other: 'x' } });
        applyPrivacy(stripped, privacy({ stripQueryString: true }));
        expect(stripped.attributes).toEqual({ other: 'x' });
    });

    it('redacts every URL of an array, as the C# side does', () => {
        const record = log({ attributes: { 'url.full': ['https://x.test/a?token=abc', 'https://x.test/b'], 'url.query': ['code=1&page=2'] } });
        applyPrivacy(record, privacy({ scrubPatterns: false }));
        expect(record.attributes['url.full']).toEqual(['https://x.test/a?token=REDACTED', 'https://x.test/b']);
        expect(record.attributes['url.query']).toEqual(['code=REDACTED&page=2']);
    });

    it('keeps user_agent.original verbatim (its four-part versions are not addresses)', () => {
        const ua = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0.0.0 Safari/537.36';
        const record = log({ attributes: { 'user_agent.original': ua, other: 'Chrome/120.0.0.0' } });
        applyPrivacy(record, privacy());
        expect(record.attributes['user_agent.original']).toBe(ua);
        expect(record.attributes.other).toBe('Chrome/[ip]');
    });

    it('scrubs in the C# order: a bearer JWT is a bearer token, an unsigned JWT is a JWT', () => {
        expect(scrub('Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc')).toBe('Authorization: Bearer [token]');
        expect(scrub('unsigned eyJhbGciOiJub25lIn0.eyJzdWIiOiIxIn0. end')).toBe('unsigned [jwt] end');
        expect(scrub('GET /api/orders')).toBe('GET /api/orders');
        // The pre-checks' boundaries, as in the C# tests.
        expect(scrub('from 1.2.3.4')).toBe('from [ip]');
        expect(scrub('card 4222222222222')).toBe('card [card]');
        expect(scrub('/orders/42?page=2')).toBe('/orders/42?page=2');
    });
});
