#!/usr/bin/env python3
"""
India.unity terrain optimizer (Balanced) — operates only inside Terrain (class 218) docs.
  m_HeightmapPixelError 1 -> 5   (much lower terrain triangle count; ~unnoticeable)
  m_TreeBillboardDistance 200 -> 100  (trees become cheap billboards sooner)
  m_DetailObjectDistance  200 -> 120  (grass/detail draw distance)
  m_ShadowCastingMode 2 -> 0      (terrain stops casting realtime shadows, like the other 32)
Tree render distance (m_TreeDistance) left at 200 to avoid visible tree pop-in.
Reversible via: git checkout Assets/ACC_Multiplayer/Scenes/India.unity
"""
import re

SCENE = "Assets/ACC_Multiplayer/Scenes/India.unity"
with open(SCENE) as f:
    lines = f.readlines()

hdr_re = re.compile(r"^--- !u!(\d+) &(\d+)")
starts = [(i, int(m.group(1))) for i, ln in enumerate(lines) for m in [hdr_re.match(ln)] if m]

REPL = {
    "m_HeightmapPixelError": ("1", "5"),
    "m_TreeBillboardDistance": ("200", "100"),
    "m_DetailObjectDistance": ("200", "120"),
    "m_ShadowCastingMode": ("2", "0"),
}
counts = {k: 0 for k in REPL}

for k, (idx, cid) in enumerate(starts):
    if cid != 218:  # Terrain component
        continue
    end = starts[k + 1][0] if k + 1 < len(starts) else len(lines)
    for j in range(idx, end):
        for field, (old, new) in REPL.items():
            m = re.match(rf"(\s*{field}:\s*){re.escape(old)}\s*$", lines[j])
            if m:
                lines[j] = m.group(1) + new + "\n"
                counts[field] += 1
                break

with open(SCENE, "w") as f:
    f.writelines(lines)

for k, v in counts.items():
    print(f"{k}: {v} terrains updated")
