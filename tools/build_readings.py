"""Build the embedded reading table from a local checkout of taku910/mecab."""
import csv
import gzip
from pathlib import Path
import re
import sys

# See docs/languages.md for revision and license.
source = Path(sys.argv[1])
output = Path(__file__).resolve().parents[1] / "IL2CPP" / "readings.tsv.gz"
entries = {}
for name in ("Noun", "Noun.verbal", "Noun.adjv", "Noun.adverbal", "Noun.others",
             "Adj", "Verb", "Adverb", "Prefix", "Suffix"):
    with (source / (name + ".csv")).open(encoding="euc-jp", newline="") as f:
        for row in csv.reader(f):
            if not row:
                continue
            word, cost, kana = row[0], int(row[3]), row[11]
            if re.search("[一-龯]", word) and re.fullmatch("[ァ-ヺー]+", kana):
                # Match the runtime's hiragana-to-katakana folding, including okurigana.
                word = "".join(chr(ord(c) + 96) if "ぁ" <= c <= "ゖ" else c for c in word)
                entries[word] = min(entries.get(word, (cost, kana)), (cost, kana))

data = "".join(f"{word}\t{entries[word][1]}\n" for word in sorted(entries))
with output.open("wb") as file, gzip.GzipFile(filename="", fileobj=file, mode="wb", mtime=0) as gz:
    gz.write(data.encode("utf-8"))
print(len(entries), "readings,", max(map(len, entries)), "characters max")
