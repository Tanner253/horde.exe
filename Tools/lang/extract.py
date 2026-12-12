#!/usr/bin/env python3
"""HORDE.EXE string tables: find every translatable string, check the tables, bundle the page's.

    python Tools/lang/extract.py            list the strings (Tools/lang/strings.json) and check every table
    python Tools/lang/extract.py --bundle   also write Tools/web/page/lang-data.js from Tools/lang/page/*.json

Game strings are the literal arguments of L.T / L.F / L.N / L.P in Assets/Scripts/*.cs (Assets/Scripts/L.cs).
Their tables are Assets/Resources/Lang/<code>.json. Page strings are the literal arguments of HX_L.T / F / P and the
data-t attributes in Tools/web/page (lang.js); their tables are Tools/lang/page/<code>.json.

A table maps the English text to the translation. A count (L.P(n, one, other)) has the key "one|other" and a list of
forms in the order the language needs (Assets/Scripts/L.cs Form()): ru, pl: one, few, many; fr, pt: one, other;
en, es, de: one, other; tr, zh, ja, ko: one string.
"""
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CODES = ['ru', 'es', 'pt', 'de', 'fr', 'tr', 'pl', 'zh', 'ja', 'ko']
FORMS = {'ru': 3, 'pl': 3, 'fr': 2, 'pt': 2, 'es': 2, 'de': 2, 'tr': 1, 'zh': 1, 'ja': 1, 'ko': 1}
SKIP = {'Probe.cs', 'Bench.cs', 'L.cs'}


def cs_literal(src, i):
    """A C# regular string literal starting at src[i] == '"'. Returns (value, end) or None."""
    if src[i] != '"':
        return None
    out, j = [], i + 1
    esc = {'n': '\n', 't': '\t', 'r': '\r', '0': '\0', '\\': '\\', '"': '"', "'": "'"}
    while j < len(src):
        c = src[j]
        if c == '"':
            return ''.join(out), j + 1
        if c == '\\':
            e = src[j + 1]
            if e == 'u':
                out.append(chr(int(src[j + 2:j + 6], 16)))
                j += 6
                continue
            out.append(esc.get(e, e))
            j += 2
            continue
        if c == '\n':
            return None
        out.append(c)
        j += 1
    return None


def js_literal(src, i):
    q = src[i]
    if q not in '\'"':
        return None
    out, j = [], i + 1
    esc = {'n': '\n', 't': '\t', 'r': '\r', '\\': '\\', '"': '"', "'": "'"}
    while j < len(src):
        c = src[j]
        if c == q:
            return ''.join(out), j + 1
        if c == '\\':
            e = src[j + 1]
            if e == 'u':
                out.append(chr(int(src[j + 2:j + 6], 16)))
                j += 6
                continue
            out.append(esc.get(e, e))
            j += 2
            continue
        out.append(c)
        j += 1
    return None


def args_of(src, i, lit):
    """Top-level arguments of a call whose '(' is at src[i]: list of (text, start)."""
    depth, j, start, out = 0, i, i + 1, []
    while j < len(src):
        c = src[j]
        if c in '"\'' or (c == '@' and src[j + 1:j + 2] == '"'):
            if c == "'" and lit is cs_literal:
                j = src.index("'", j + 2 if src[j + 1] == '\\' else j + 1) + 1
                continue
            r = lit(src, j) if c != '@' else None
            if r is None:
                k = src.index('"', j + 2) if c == '@' else j + 1
                j = k + 1
                continue
            j = r[1]
            continue
        if c in '([{':
            depth += 1
        elif c in ')]}':
            depth -= 1
            if depth == 0:
                out.append((src[start:j], start))
                return out
        elif c == ',' and depth == 1:
            out.append((src[start:j], start))
            start = j + 1
        j += 1
    return out


def literal_arg(src, a, lit):
    text, start = a
    k = start + len(text) - len(text.lstrip())
    r = lit(src, k) if k < len(src) else None
    if r is None or src[r[1]:start + len(text)].strip():
        return None
    return r[0]


def line_of(src, i):
    return src.count('\n', 0, i) + 1


def scan(files, call_re, lit, plural_names, single_names):
    found, dynamic = {}, []
    for path in files:
        src = open(path, encoding='utf-8').read()
        name = os.path.relpath(path, ROOT).replace('\\', '/')
        for m in call_re.finditer(src):
            fn = m.group(1)
            args = args_of(src, m.end() - 1, lit)
            where = '%s:%d' % (name, line_of(src, m.start()))
            if fn in plural_names:
                if len(args) < 3:
                    dynamic.append(where)
                    continue
                one, other = literal_arg(src, args[1], lit), literal_arg(src, args[2], lit)
                if one is None or other is None:
                    dynamic.append(where)
                    continue
                key, plural = one + '|' + other, True
            else:
                if not args:
                    continue
                key, plural = literal_arg(src, args[0], lit), False
                if key is None:
                    continue  # a value translated where shown, e.g. L.T(spec.name): its literal is marked with L.N
            e = found.setdefault(key, {'key': key, 'plural': plural, 'where': []})
            e['where'].append(where)
    return found, dynamic


def game_strings():
    d = os.path.join(ROOT, 'Assets', 'Scripts')
    files = [os.path.join(d, f) for f in sorted(os.listdir(d)) if f.endswith('.cs') and f not in SKIP]
    return scan(files, re.compile(r'\bL\.([TFNP])\s*\('), cs_literal, {'P'}, {'T', 'F', 'N'})


def page_strings():
    d = os.path.join(ROOT, 'Tools', 'web', 'page')
    files = [os.path.join(d, f) for f in ('overlay.js', 'net.js', 'index.html')]
    found, dynamic = scan(files, re.compile(r'\bHX_L\.([TFP])\s*\('), js_literal, {'P'}, {'T', 'F'})
    for path in files:
        src = open(path, encoding='utf-8').read()
        name = os.path.relpath(path, ROOT).replace('\\', '/')
        for m in re.finditer(r'data-t="([^"]*)"', src):
            key = m.group(1).replace('&amp;', '&').replace('&quot;', '"').replace('&#39;', "'")
            e = found.setdefault(key, {'key': key, 'plural': False, 'where': []})
            e['where'].append('%s:%d' % (name, line_of(src, m.start())))
    return found, dynamic


def holes(s):
    return sorted(set(re.findall(r'\{\d+(?::[^}]*)?\}', s)))


def check(kind, found, table_dir):
    bad = 0
    for code in CODES:
        path = os.path.join(table_dir, code + '.json')
        if not os.path.exists(path):
            print('  %s %s: no table' % (kind, code))
            bad += 1
            continue
        t = json.load(open(path, encoding='utf-8'))
        missing = [k for k in found if k not in t]
        extra = [k for k in t if k not in found]
        problems = []
        for k, e in found.items():
            if k not in t:
                continue
            v = t[k]
            want = holes(k.split('|')[-1]) if e['plural'] else holes(k)
            vals = v if isinstance(v, list) else [v]
            if e['plural'] and isinstance(v, list) and len(v) != FORMS[code]:
                problems.append('%r: %d forms, want %d' % (k, len(v), FORMS[code]))
            if not e['plural'] and isinstance(v, list):
                problems.append('%r: a list for a plain string' % k)
            for x in vals:
                if not isinstance(x, str) or not x.strip() and k.strip():
                    problems.append('%r: empty' % k)
                    continue
                got = holes(x)
                # A plural form may leave out {0} (Russian "one" often reads "одна волна" without the number).
                if e['plural']:
                    if not set(got) <= set(want) and not set(got) <= set(want) | {'{0}'}:
                        problems.append('%r -> %r: placeholders %s vs %s' % (k, x, got, want))
                elif got != want:
                    problems.append('%r -> %r: placeholders %s vs %s' % (k, x, got, want))
                if x.count('<') != (k.split('|')[-1] if e['plural'] else k).count('<'):
                    problems.append('%r -> %r: tags differ' % (k, x))
        n = len(missing) + len(problems)
        bad += n
        print('  %s %s: %d strings, %d missing, %d unused, %d problems' % (kind, code, len(t), len(missing), len(extra), len(problems)))
        for k in missing[:8]:
            print('      missing: %r' % k)
        for p in problems[:12]:
            print('      ' + p)
    return bad


def bundle():
    data = {}
    d = os.path.join(ROOT, 'Tools', 'lang', 'page')
    for code in CODES:
        p = os.path.join(d, code + '.json')
        if os.path.exists(p):
            data[code] = json.load(open(p, encoding='utf-8'))
    out = os.path.join(ROOT, 'Tools', 'web', 'page', 'lang-data.js')
    with open(out, 'w', encoding='utf-8', newline='\n') as f:
        f.write('// lang-data.js - made by Tools/lang/extract.py --bundle from Tools/lang/page/*.json. Do not edit.\n')
        f.write('window.HORDE_LANG_DATA = ')
        json.dump(data, f, ensure_ascii=False, separators=(',', ':'), sort_keys=True)
        f.write(';\n')
    print('wrote', os.path.relpath(out, ROOT), os.path.getsize(out), 'bytes')


def main():
    game, gdyn = game_strings()
    page, pdyn = page_strings()
    out = {
        'game': sorted(game.values(), key=lambda e: e['where'][0]),
        'page': sorted(page.values(), key=lambda e: e['where'][0]),
    }
    path = os.path.join(ROOT, 'Tools', 'lang', 'strings.json')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print('game: %d strings (%d counts); page: %d strings' % (len(game), sum(e['plural'] for e in game.values()), len(page)))
    for w in gdyn + pdyn:
        print('  count with a non-literal form (not in the tables): ' + w)
    bad = check('game', game, os.path.join(ROOT, 'Assets', 'Resources', 'Lang'))
    bad += check('page', page, os.path.join(ROOT, 'Tools', 'lang', 'page'))
    if '--bundle' in sys.argv:
        bundle()
    return 1 if bad and '--strict' in sys.argv else 0


if __name__ == '__main__':
    sys.exit(main())
