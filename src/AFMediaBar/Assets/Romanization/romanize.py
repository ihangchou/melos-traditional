import sys, json, os, re
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "packages"))
sys.stdin.reconfigure(encoding="utf-8")
sys.stdout.reconfigure(encoding="utf-8")
ja = None
tokenizer = None
ko = None
yue = None
def convert(lang, text):
    global ja, ko, tokenizer, yue
    if lang == "ja":
        if ja is None:
            import pykakasi
            ja = pykakasi.kakasi()
        if tokenizer is None:
            from janome.tokenizer import Tokenizer
            tokenizer = Tokenizer()
        words = []
        for token in tokenizer.tokenize(text):
            reading = token.phonetic if token.phonetic != "*" else token.reading
            if reading == "*":
                reading = token.surface
            if token.part_of_speech.startswith("\u52a9\u8a5e"):
                reading = {"\u306f":"\u30ef", "\u3078":"\u30a8", "\u3092":"\u30aa"}.get(token.surface, reading)
            words.append("".join(p["hepburn"] for p in ja.convert(reading)))
        result = re.sub(r"\s+", " ", " ".join(words)).strip()
        result = re.sub(r"\s+([.,!?;:])", r"\1", result)
    elif lang == "ko":
        if ko is None:
            from korean_romanizer.romanizer import Romanizer
            ko = Romanizer
        result = ko(text).romanize()
    elif lang == "yue":
        if yue is None:
            import ToJyutping
            yue = ToJyutping
        # Segment full phrases in context. Keep Latin phrases and punctuation
        # continuous while spacing the Jyutping syllables as in the Japanese row.
        chunks = []
        plain = []
        for char, reading in yue.get_jyutping_list(text):
            if reading is None:
                plain.append(char)
            else:
                if plain:
                    chunks.append("".join(plain))
                    plain.clear()
                chunks.append(reading)
        if plain:
            chunks.append("".join(plain))
        result = re.sub(r"\s+", " ", " ".join(chunks)).strip()
        result = re.sub(r"\s+([.,!?;:，。！？；：、])", r"\1", result)
        if any("\U00020000" <= ch <= "\U000323af" for ch in result):
            return ""
    else:
        return ""
    # Suppress output when unconverted kana, kanji, or Hangul remain; never invent a reading.
    return "" if re.search(r"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]", result) else result
out = []
for item in json.load(sys.stdin):
    try:
        out.append(convert(item["lang"], item["text"]))
    except Exception:
        out.append("")
json.dump(out, sys.stdout, ensure_ascii=False)