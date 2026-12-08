#!/usr/bin/env python3
"""Writes Resources/languages/<code>.json, rows of [emoji, short name, word…] from Unicode CLDR.

Only languages typed without an input method (Latin, Cyrillic, Greek, Hebrew and Arabic scripts),
because Colonel sees keys, not text an input method composes. Run again for a newer CLDR.
"""
import json, os, re, subprocess

CLDR = "49.0.0"
LANGUAGES = "ar bg ca cs da de el es fi fr he hr hu id it kk ms nl no pl pt ro ru sk sl sv tr uk vi".split()
BASE = f"https://raw.githubusercontent.com/unicode-org/cldr-json/{CLDR}/cldr-json"
ROOT = os.path.join(os.path.dirname(__file__), "..")
TONES = re.compile("[\U0001F3FB-\U0001F3FF]")

def plain(e): return e.replace("️", "")

emoji = {plain(row[1]) for row in json.load(open(os.path.join(ROOT, "Resources/emoji.json")))}
os.makedirs(os.path.join(ROOT, "Resources/languages"), exist_ok=True)

for lang in LANGUAGES:
    rows = {}
    for kind, key in [("annotations", "annotations"), ("annotations-derived", "annotationsDerived")]:
        url = f"{BASE}/cldr-{kind}-full/{key}/{lang}/annotations.json"
        data = json.loads(subprocess.run(["curl", "-fsSL", url], capture_output=True, check=True).stdout)[key]["annotations"]
        for char, entry in data.items():
            char = plain(char)
            tts = entry.get("tts", [])
            if char not in emoji or TONES.search(char) or not tts: continue
            row = rows.setdefault(char, [char, tts[0].lower()])
            for phrase in tts + entry.get("default", []):
                for w in re.split(r"[^\w]+", phrase.lower()):
                    if len(w) >= 3 and not w.isdigit() and w not in row[2:]:
                        row.append(w)
    path = os.path.join(ROOT, f"Resources/languages/{lang}.json")
    json.dump(list(rows.values()), open(path, "w"), ensure_ascii=False, separators=(",", ":"))
    print(lang, len(rows), os.path.getsize(path))
