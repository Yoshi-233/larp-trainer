# SPDX-License-Identifier: GPL-3.0-or-later
"""LARP integration for the unmodified Save Garage v1.56.0 collectibles module."""
import json
import math
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent / "garage" / "engine"))
import checklist
import collectibles2
import featurelib
import xboxsave


def edit(source, category, character):
    if category not in ("all", "cards", "magazines", "watches") or character not in ("lucia", "jason"):
        raise ValueError("Unsupported selection")
    choice = {"categories": "all" if category == "all" else [category],
              "card_items": "give", "card_character": character, "watch_items": "skip"}
    edited, log = collectibles2.apply(source, choice)
    # A second pass must find no missing entries, pocket rows or stat updates.
    repeated, _ = collectibles2.apply(edited, choice)
    if repeated != edited:
        raise ValueError("Collectible readback failed")
    stats = featurelib.Stats(featurelib.Save(edited).text(featurelib.STATS))
    percent = stats.value(*checklist.OVERALL)
    if percent is None or not math.isfinite(percent) or not 0 <= percent <= 100:
        raise ValueError("Invalid completion percentage")
    counts = {key: 0 for key in ("cards", "magazines", "watches", "items", "heldBack")}
    for row in log:
        key = row["what"]
        if key in ("cards", "magazines", "watches"):
            counts[key] = row["marked"]
        elif key == "card_items":
            counts["items"] = row["items"]
        elif key == "hideout_watches_left_out":
            counts["heldBack"] = len(row["watches"])
    return edited, dict(counts, edits=int(source != edited), percent=percent)


def xbox_document(raw):
    # The upstream editor preserves console padding. StorySave exports aligned plaintext.
    # Trim only trailing NULs after the complete indexed JSON document.
    if len(raw) < 16 or raw[:8] != b"JSAV\x03\x00\x00\x00":
        raise ValueError("Unsupported JSAV version")
    end = len(raw.rstrip(b"\0"))
    root = json.loads(raw[((16 + 20 * sum(struct.unpack_from("<II", raw, 8)) + 15) // 16) * 16:end])
    counts = tuple(len(root[key]) for key in ("CodeSaveBlocks", "ScriptSaveBlocks"))
    if counts != struct.unpack_from("<II", raw, 8):
        raise ValueError("Unexpected JSAV block counts")
    return raw[:end] + bytes(-end % 16)


def update_header(header, percent):
    parsed = xboxsave.parse_header(header)
    if len(header) != xboxsave.HDR or not parsed.checksum_ok or parsed.slot != xboxsave.AUTOSAVE_SLOT:
        raise ValueError("Invalid original autosave header")
    result = bytearray(header)
    struct.pack_into("<f", result, xboxsave.OFF_PERCENT, percent)
    struct.pack_into("<I", result, xboxsave.OFF_CHECKSUM, xboxsave.header_checksum(result))
    return result


def main(source, destination, header_file, category, character):
    original = Path(source).read_bytes()
    xbox_document(original)
    modified, summary = edit(original, category, character)
    if summary["edits"]:
        header = Path(header_file)
        result = update_header(header.read_bytes(), summary["percent"])
        with open(destination, "xb") as out:
            out.write(xbox_document(modified))
        header.write_bytes(result)  # Private scratch copy only.
    print(json.dumps(summary))


if __name__ == "__main__":
    try:
        main(*sys.argv[1:])
    except Exception as error:
        print(json.dumps({"error": str(error)}))
        sys.exit(1)
