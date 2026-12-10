# SPDX-License-Identifier: GPL-3.0-or-later
"""Exercise exactly the packaged editor on synthetic LARP data, without a game install."""
import gzip
import json
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import zipfile

repo = Path(__file__).resolve().parents[1]
# The fixture wraps Save Garage v1.56.0 tests/test_cards_back_156.py's card_save
# with every card initially uncollected, and two empty player inventories, in a JSAV v3 JSON envelope.
fixture = gzip.decompress((repo / "tests/fixtures/collectibles.jsav.gz").read_bytes())
with tempfile.TemporaryDirectory() as scratch:
    root = Path(scratch)
    with zipfile.ZipFile(repo / "build/garage.zip") as archive:
        archive.extractall(root / "garage")
    script = root / "story_collectibles.py"
    script.write_bytes((repo / "src/story_collectibles.py").read_bytes())
    sys.path.insert(0, str(root))
    import story_collectibles as tool
    import collectibles2
    import xboxsave
    import items

    def run(source, dest, header, mode, who, success=True):
        proc = subprocess.run([sys.executable, "-I", str(script), str(source), str(dest), str(header), mode, who],
                              capture_output=True, text=True)
        if not success:
            assert proc.returncode and not dest.exists()
            return
        assert proc.returncode == 0, proc.stderr
        return json.loads(proc.stdout)

    original = root / "original"
    original.write_bytes(fixture)
    h = bytearray(xboxsave.HDR)
    struct.pack_into("<4s7I", h, 0, b"ASAV", 2, 1, 3, xboxsave.STORY_FLAGS, xboxsave.HDR, 0, 0)
    h[xboxsave.OFF_SLOT:xboxsave.OFF_SLOT+8] = b"SARC0015"
    struct.pack_into("<I", h, xboxsave.OFF_CHECKSUM, xboxsave.header_checksum(h))
    header = root / "header"
    for category, who, totals in (("all", "jason", (480,480,12,26,8)),
                                  ("cards", "lucia", (480,480,0,0,0)),
                                  ("magazines", "jason", (0,0,12,0,0)),
                                  ("watches", "lucia", (0,0,0,26,8))):
        header.write_bytes(h)
        dest = root / category
        result = run(original, dest, header, category, who)
        assert tuple(result[k] for k in ("cards","items","magazines","watches","heldBack")) == totals
        changed = dest.read_bytes()
        assert changed != fixture and tool.xbox_document(changed) == changed
        parsed = xboxsave.parse_header(header.read_bytes())
        assert parsed.checksum_ok and abs(parsed.percent - result["percent"]) < 0.0001
        if totals[1]:
            ids = collectibles2.CARD_ITEM.values()
            assert len(items.held_items(changed, ids)) == 480
            rows = items.pocket_rows(changed, ids)
            assert len(rows) == 480 and all(owners == [(who, True)] for owners in rows.values())
        second = root / (category + ".repeat")
        assert run(dest, second, header, category, who)["edits"] == 0 and not second.exists()

    header.write_bytes(bytes(h))
    run(original, root / "bad-selection", header, "everything", "lucia", False)
    header.write_bytes(bytes(len(h)))
    run(original, root / "bad-header", header, "all", "lucia", False)
    damaged = root / "damaged"
    damaged.write_bytes(fixture[:32])
    run(damaged, root / "bad-save", header, "all", "jason", False)
    assert original.read_bytes() == fixture
print("Collection groups, item ownership, hideout gates, header, duplicate and failure paths passed.")
