# Shunt (Red) Powerup - Implementation Guide

## Overview
The Shunt (Red) powerup is a homing missile system that fires a massive ball of red energy that tracks and flips target cars into the air.

## Files Created

### 1. ShuntRedPowerUp.cs
**Location:** `Assets/ACC_Multiplayer/Scripts/Game/GamePlay/ShuntRedPowerUp.cs`

**Features:**
- Automatic target detection and acquisition
- Smart targeting (prioritizes targets in front)
- Visual targeting line during lock-on
- Charging effects before launch
- Camera shake on launch
- Configurable detection range (default: 150m)

**Inspector Settings:**
- `Target Detection Range`: How far the missile can lock onto targets
- `Missile Launch Height`: Height above car to spawn missile
- `Missile Launch Forward Offset`: Distance in front of car to spawn
- `Car Layer Mask`: Which layers contain cars
- `Missile Prefab`: Custom missile prefab (optional)
- Various visual effects and audio clips

### 2. HomingMissile.cs
**Location:** `Assets/ACC_Multiplayer/Scripts/Game/GamePlay/HomingMissile.cs`

**Features:**
- Smart homing behavior with turn speed
- Accelerates over time
- Applies massive impact force
- Flips cars into the air with upward force
- Adds spin/torque for dramatic effect
- Stuns hit cars temporarily
- Explosion effects on impact
- Red trail effect

**Inspector Settings:**
- `Speed`: Initial missile speed (default: 30)
- `Turn Speed`: How fast missile can turn (default: 180°/s)
- `Acceleration`: Speed increase over time
- `Impact Force`: Horizontal push force (default: 8000)
- `Upward Force`: Vertical flip force (default: 3000)
- `Impact Radius`: Explosion radius affecting nearby cars
- `Stun Duration`: How long cars are disabled after hit

### 3. Updated Files

#### PowerUpPickup.cs
- Added `ShuntRed` to the `PowerUpType` enum

#### PowerUpSystem.cs
- Added `ShuntRedPowerUp` component reference
- Automatic component initialization in `Awake()`
- Added `ActivateShuntRed()` method
- Integrated into powerup activation switch

#### PowerUpUIController.cs
- Added `shuntRedSprite` field
- Integrated ShuntRed into sprite selection system

## How to Use in Unity

### Setup on Car
1. The `ShuntRedPowerUp` component will be automatically added to cars with `PowerUpSystem`
2. Optionally customize settings in Inspector:
   - Assign a custom missile prefab (or leave empty for default red sphere)
   - Configure detection range and launch parameters
   - Assign particle effects and audio clips

### Create Powerup Pickups
1. Create a PowerUpPickup GameObject in your scene
2. Set the `Power Up Type` to `ShuntRed`
3. Configure respawn settings
4. Add visual elements (glowing red sphere recommended)

### Create Custom Missile Prefab (Optional)
If you want a custom missile instead of the default red sphere:

1. Create a GameObject with:
   - MeshRenderer (red material with emission)
   - Rigidbody (disable gravity)
   - Collider (SphereCollider or other)
   - TrailRenderer (for trail effect)
   - ParticleSystem (for rocket flames)

2. Add the `HomingMissile` component

3. Assign to `ShuntRedPowerUp → Missile Prefab` field

### Add UI Sprite
1. Import a red missile/shunt icon sprite
2. Assign to `PowerUpUIController → Shunt Red Sprite` field

## Testing

### In Editor
1. Add a PowerUpPickup with type `ShuntRed`
2. Drive your car into the pickup
3. Press Space (or configured powerup key) to activate
4. Watch the missile lock onto and flip the nearest target!

### Debug Information
- The scripts log detailed information to console:
  - Target detection and locking
  - Missile launch events
  - Impact events

### Gizmos
- **ShuntRedPowerUp**: Shows detection range sphere and launch position
- **HomingMissile**: Shows impact radius when selected

## Customization Tips

### Make it Faster
- Increase `HomingMissile → Speed`
- Increase `HomingMissile → Acceleration`

### More Dramatic Flips
- Increase `HomingMissile → Upward Force`
- Increase `HomingMissile → Impact Force`

### Longer Range
- Increase `ShuntRedPowerUp → Target Detection Range`

### Smarter Tracking
- Increase `HomingMissile → Turn Speed`

### Multiple Explosions
- Set `HomingMissile → Impact Radius` larger
- Adjust `Impact Force` accordingly

## Technical Details

### Networking (Photon)
- Both scripts inherit from `MonoBehaviourPunCallbacks`
- Ready for multiplayer synchronization
- Owner car detection prevents self-damage

### Physics
- Uses ForceMode.Impulse for instant force application
- Adds torque for realistic spinning
- Rigidbody-based movement for proper physics interaction

### Target Selection Algorithm
1. Find all cars within detection range
2. Filter out cars behind the player (prefer forward targets)
3. Weight distance by direction (closer + more forward = priority)
4. Return nearest weighted target

## Troubleshooting

### Missile doesn't lock on
- Check `Car Layer Mask` is set correctly
- Ensure target cars have `CarController` component
- Verify detection range is large enough

### Missile doesn't flip cars
- Increase `Upward Force` value
- Check target cars have Rigidbody with reasonable mass
- Ensure target cars aren't kinematic

### No visual effects
- Assign particle systems in Inspector
- Create default missile will have trail renderer
- Check materials have emission enabled for glow

### Missile goes straight through target
- Check collider sizes on missile and cars
- Verify collision matrix in Physics settings
- Increase `Min Distance To Hit` if needed

## Future Enhancements

Potential improvements you could add:
- Multiple missile salvo (fire 3 missiles)
- Warning indicator for targeted players
- Different colored variants (blue, green)
- Lock-on sound for target awareness
- Evasion cooldowns or countermeasures
- Damage system integration
- Score/points for successful hits

---

**Created:** January 2026
**Version:** 1.0
**Status:** Ready for testing and customization
