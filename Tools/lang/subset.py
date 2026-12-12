#!/usr/bin/env python3
"""HORDE.EXE fonts for the translations: rerun after the string tables change.

    python Tools/lang/subset.py <folder with the downloaded fonts>

The folder holds the original Google Fonts files (SIL Open Font License), each from github.com/google/fonts:
    ofl/oswald/Oswald[wght].ttf
    ofl/firasansextracondensed/FiraSansExtraCondensed-Black.ttf
    ofl/notosanssc/NotoSansSC[wght].ttf
    ofl/notosansjp/NotoSansJP[wght].ttf
    ofl/notosanskr/NotoSansKR[wght].ttf
(found anywhere under the folder by name). It writes, into Assets/Fonts (Oswald) or Assets/Resources/Fonts (loaded at
run time as fallbacks, Assets/Scripts/LangFonts.cs) and the same files into Tools/web/page for the page:

    Oswald-Bold.ttf            the shipped Latin Oswald Bold with the Cyrillic of Oswald 700 merged in, in place (its
                               Unity GUID and so Hud.uss keep pointing at it; Latin widths unchanged).
    HordeHeadCyr.ttf           Fira Sans Extra Condensed Black, Cyrillic and the letters Anton lacks (ẞ, №): the
                               heavy condensed headline face where Anton has no glyph.
    HordeCJK-SC/JP/KR.ttf      Noto Sans SC/JP/KR at weight 700, cut to the characters the tables use (zh, ja, ko
                               game and page tables, plus each language's own name), ASCII and CJK punctuation.
"""
import glob
import json
import os
import shutil
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools.ttLib.scaleUpem import scale_upem
from fontTools.merge import Merger

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
RES = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts')
PAGE = os.path.join(ROOT, 'Tools', 'web', 'page')

LATIN = list(range(0x20, 0x7F)) + list(range(0xA0, 0x250)) + [0x1E9E] + list(range(0x2010, 0x2028)) + \
    list(range(0x2030, 0x203B)) + [0x20AC, 0x2116, 0x2122, 0x2190, 0x2191, 0x2192, 0x2193, 0x2212, 0x00D7]
CYRILLIC = list(range(0x400, 0x530))
NAMES = {'zh': '简体中文', 'ja': '日本語', 'ko': '한국어'}
PUNCT = '　、。，．：；？！「」『』（）〔〕【】《》〈〉・…ー～％＋－／'


def find(folder, name):
    hits = glob.glob(os.path.join(folder, '**', name), recursive=True)
    if not hits:
        sys.exit('not found under %s: %s' % (folder, name))
    return hits[0]


def chars(code):
    s = set(NAMES[code]) | set(PUNCT)
    for p in (os.path.join(ROOT, 'Assets', 'Resources', 'Lang', code + '.json'), os.path.join(ROOT, 'Tools', 'lang', 'page', code + '.json')):
        if not os.path.exists(p):
            print('  (no %s yet)' % os.path.relpath(p, ROOT))
            continue
        for v in json.load(open(p, encoding='utf-8')).values():
            for x in (v if isinstance(v, list) else [v]):
                s |= set(x)
    return sorted(ord(c) for c in s if ord(c) > 0x7E) + list(range(0x20, 0x7F))


def cut(src, dst, unicodes, weight=None, name=None):
    f = TTFont(src)
    opts = subset.Options()
    opts.name_IDs = ['*']
    opts.name_languages = ['*']
    opts.notdef_outline = True
    opts.glyph_names = False
    opts.hinting = False          # drawn as signed distance fields and by the browser at size: hints do nothing
    opts.desubroutinize = True
    s = subset.Subsetter(opts)
    s.populate(unicodes=unicodes)
    s.subset(f)
    if weight is not None and 'fvar' in f:
        f = instancer.instantiateVariableFont(f, {'wght': weight}, updateFontNames=False)
        for rec in f['name'].names:
            if rec.nameID in (2, 17):
                rec.string = 'Bold'
        f['OS/2'].usWeightClass = weight
    f.save(dst)
    print('  %-28s %4d glyphs %8d bytes' % (os.path.basename(dst), len(f.getGlyphOrder()), os.path.getsize(dst)))


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    src = sys.argv[1]
    os.makedirs(RES, exist_ok=True)

    # Oswald: the Latin glyphs stay those of the shipped file (widths the layouts were made with); the letters it
    # lacks (Cyrillic, capital sharp s, numero) come from Oswald 700, scaled to its em, and are merged in. Rerunning
    # adds nothing twice: only code points the file lacks are taken.
    osw = os.path.join(ROOT, 'Assets', 'Fonts', 'Oswald-Bold.ttf')
    have = TTFont(osw).getBestCmap()
    tmp = os.path.join(RES, '_oswald_extra.ttf')
    cut(find(src, 'Oswald[[]wght[]].ttf'), tmp, [u for u in LATIN + CYRILLIC if u not in have], weight=700)
    extra = TTFont(tmp)
    if extra.getBestCmap():
        scale_upem(extra, TTFont(osw)['head'].unitsPerEm)
        extra.save(tmp)
        merged = Merger().merge([osw, tmp])
        # The shipped Oswald (2011-12) reserves the name "Oswald": a modified file must not carry it.
        for rec in merged['name'].names:
            if rec.nameID in (1, 16):
                rec.string = 'Horde Cond'
            elif rec.nameID in (3, 4):
                rec.string = 'Horde Cond Bold'
            elif rec.nameID == 6:
                rec.string = 'HordeCond-Bold'
        merged.save(osw)
    os.remove(tmp)
    print('  Oswald-Bold.ttf now %d code points, %d bytes' % (len(TTFont(osw).getBestCmap()), os.path.getsize(osw)))

    cut(find(src, 'FiraSansExtraCondensed-Black.ttf'), os.path.join(RES, 'HordeHeadCyr.ttf'), CYRILLIC + [0x20, 0xA0, 0x1E9E, 0x2116])

    for code, file in (('zh', 'NotoSansSC[[]wght[]].ttf'), ('ja', 'NotoSansJP[[]wght[]].ttf'), ('ko', 'NotoSansKR[[]wght[]].ttf')):
        tag = {'zh': 'SC', 'ja': 'JP', 'ko': 'KR'}[code]
        cut(find(src, file), os.path.join(RES, 'HordeCJK-%s.ttf' % tag), chars(code), weight=700)

    for n in ('HordeHeadCyr.ttf', 'HordeCJK-SC.ttf', 'HordeCJK-JP.ttf', 'HordeCJK-KR.ttf'):
        shutil.copyfile(os.path.join(RES, n), os.path.join(PAGE, n))
    shutil.copyfile(osw, os.path.join(PAGE, 'Oswald-Bold.ttf'))
    print('copied to', os.path.relpath(PAGE, ROOT))


if __name__ == '__main__':
    main()
