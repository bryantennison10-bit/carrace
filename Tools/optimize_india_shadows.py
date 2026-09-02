#!/usr/bin/env python3
"""
India.unity shadow optimizer (Balanced).
- Disables realtime shadow CASTING on MeshRenderers belonging to STATIC GameObjects
  (buildings/props/foliage). Leaves dynamic objects (car, traffic, player) casting.
- Leaves the directional Light's shadows ON but switches Soft (2) -> Hard (1).
- Terrains are untouched (their shadow casting is a separate field) so the ground
  still receives shadows.
Fully reversible via: git checkout Assets/ACC_Multiplayer/Scenes/India.unity
"""
import re, sys

SCENE = "Assets/ACC_Multiplayer/Scenes/India.unity"

with open(SCENE, "r") as f:
    lines = f.readlines()

# ---- Pass 1: map every Unity document: fileID -> (class_id, start_idx, end_idx) ----
docs = []  # (class_id, fileid, start, end)
hdr_re = re.compile(r"^--- !u!(\d+) &(\d+)")
starts = []
for i, ln in enumerate(lines):
    m = hdr_re.match(ln)
    if m:
        starts.append((i, int(m.group(1)), int(m.group(2))))
for k, (i, cid, fid) in enumerate(starts):
    end = starts[k + 1][0] if k + 1 < len(starts) else len(lines)
    docs.append((cid, fid, i, end))

# ---- Pass 2: GameObject (class 1) -> static editor flags ----
go_static = {}  # gameobject fileID -> flags int
for cid, fid, s, e in docs:
    if cid != 1:
        continue
    flags = 0
    for j in range(s, e):
        m = re.match(r"\s*m_StaticEditorFlags:\s*(-?\d+)", lines[j])
        if m:
            flags = int(m.group(1))
            break
    go_static[fid] = flags

# ---- Pass 3: MeshRenderer (class 23) -> flip cast shadows if owner is static ----
changed_renderers = 0
for cid, fid, s, e in docs:
    if cid != 23:
        continue
    owner = None
    cast_line = None
    for j in range(s, e):
        if owner is None:
            m = re.match(r"\s*m_GameObject:\s*\{fileID:\s*(-?\d+)\}", lines[j])
            if m:
                owner = int(m.group(1))
        m2 = re.match(r"(\s*m_CastShadows:\s*)1\s*$", lines[j])
        if m2:
            cast_line = (j, m2.group(1))
    if cast_line is None:
        continue  # already 0 or absent
    flags = go_static.get(owner, 0)
    if flags != 0:  # static object -> stop casting
        j, prefix = cast_line
        lines[j] = prefix + "0\n"
        changed_renderers += 1

# ---- Pass 4: Light (class 108) Soft(2) -> Hard(1) shadows ----
lights_changed = 0
for cid, fid, s, e in docs:
    if cid != 108:
        continue
    in_shadows = False
    for j in range(s, e):
        if re.match(r"\s*m_Shadows:\s*$", lines[j]):
            in_shadows = True
            continue
        if in_shadows:
            m = re.match(r"(\s*m_Type:\s*)2\s*$", lines[j])
            if m:
                lines[j] = m.group(1) + "1\n"
                lights_changed += 1
            in_shadows = False  # m_Type is first field under m_Shadows

with open(SCENE, "w") as f:
    f.writelines(lines)

print(f"Static-prop renderers shadow-casting disabled: {changed_renderers}")
print(f"Lights Soft->Hard shadows: {lights_changed}")
