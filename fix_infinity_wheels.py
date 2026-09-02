import re

# Read the file
with open(r"Assets\ACC_Multiplayer\Prefabs\Cars\Resources\Infinity.prefab", 'r', encoding='utf-8') as f:
    content = f.read()

# Replace center values (only for WheelCollider, not for other colliders)
content = re.sub(
    r'(WheelCollider:.*?)m_Center: \{x: 0, y: 0, z: 0\}',
    r'\1m_Center: {x: 0, y: 0.25, z: 0}',
    content,
    flags=re.DOTALL
)

# Replace radius values
content = re.sub(r'm_Radius: 0\.35\n', 'm_Radius: 0.32\n', content)

# Write back
with open(r"Assets\ACC_Multiplayer\Prefabs\Cars\Resources\Infinity.prefab", 'w', encoding='utf-8') as f:
    f.write(content)

print("✓ Infinity car wheel settings updated!")
print("  - Center Y: 0 → 0.25")
print("  - Radius: 0.35 → 0.32")
print("  - Suspension Distance: 0.2 (already set)")
