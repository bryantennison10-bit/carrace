import re

# Read the Fortuner prefab file
with open(r"Assets\ACC_Multiplayer\Prefabs\Cars\Resources\Fortuner.prefab", 'r', encoding='utf-8') as f:
    content = f.read()

# Find and update FrontLeftWheel and RearLeftWheel to set IsLeftWheel: 1
# We need to find the Wheel struct serialization and add IsLeftWheel field

# Pattern to find FrontLeftWheel and RearLeftWheel sections
# and add IsLeftWheel: 1 after WheelView field

def add_isleftwheel_flag(match):
    """Add IsLeftWheel: 1 to the wheel configuration"""
    wheel_config = match.group(0)
    # Check if IsLeftWheel already exists
    if 'IsLeftWheel:' in wheel_config:
        # Replace existing value
        wheel_config = re.sub(r'IsLeftWheel: \d+', 'IsLeftWheel: 1', wheel_config)
    else:
        # Add after WheelView line
        wheel_config = re.sub(
            r'(WheelView: \{fileID: \d+\})',
            r'\1\n    IsLeftWheel: 1',
            wheel_config
        )
    return wheel_config

# Find FrontLeftWheel section and update
content = re.sub(
    r'(FrontLeftWheel:.*?(?=\n  [A-Z]|\n---|\Z))',
    add_isleftwheel_flag,
    content,
    flags=re.DOTALL
)

# Find RearLeftWheel section and update
content = re.sub(
    r'(RearLeftWheel:.*?(?=\n  [A-Z]|\n---|\Z))',
    add_isleftwheel_flag,
    content,
    flags=re.DOTALL
)

# Write back
with open(r"Assets\ACC_Multiplayer\Prefabs\Cars\Resources\Fortuner.prefab", 'w', encoding='utf-8') as f:
    f.write(content)

print("✓ Fortuner left wheels fixed!")
print("  - FrontLeftWheel: IsLeftWheel = true")
print("  - RearLeftWheel: IsLeftWheel = true")
print("  - Other cars will not be affected")
print("\nNote: Open the Fortuner prefab in Unity Editor and manually check the 'IsLeftWheel' checkbox for:")
print("  • FrontLeftWheel")
print("  • RearLeftWheel")
