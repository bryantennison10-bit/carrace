# Triple Missile Power-Up - Implementation Summary

## Overview
A new power-up that fires **3 straight-shooting missiles** from the front of the car. Unlike other power-ups that end immediately after use, this power-up **stays active until all 3 missiles are fired**.

## Key Differences from Homing Missile (ShuntRed)
1. ✅ **Multiple Shots**: Can fire 3 missiles (one at a time)
2. ✅ **Tap to Fire**: Press Space or Left Click to shoot each missile
3. ✅ **Non-Homing**: Missiles fly straight forward (no tracking)
4. ✅ **Front Launch**: Fires from front of car, not rear
5. ✅ **Active Until Empty**: Power-up stays active until all 3 missiles used

## Files Created

### 1. TripleMissilePowerUp.cs
**Location**: `Assets/ACC_Multiplayer/Scripts/Game/GamePlay/TripleMissilePowerUp.cs`

**Features**:
- Manages 3-shot missile inventory
- Listens for Space or Left Mouse Button to fire
- Enforces cooldown between shots (0.3s)
- Launches missiles from front of car
- Supports multiplayer (Photon RPC)
- Calls completion callback only after all missiles used

**Inspector Settings**:
```
Missile Settings:
├── Missile Launch Point: Transform (optional, front of car)
├── Missile Prefab: GameObject (custom missile visual)
├── Explosion Prefab: GameObject (hit effect)
├── Max Missiles: 3 (default)
├── Launch Height: 1m
├── Launch Forward Offset: 3m
├── Missile Speed: 80 m/s
├── Missile Lifetime: 8s
└── Fire Cooldown: 0.3s

Visual Effects:
├── Missile Color: Orange (customizable)
└── Launch Particles: ParticleSystem[]

Audio:
├── Launch Sound: AudioClip
└── Audio Source: AudioSource (auto-created)
```

### 2. StraightMissile.cs
**Location**: `Assets/ACC_Multiplayer/Scripts/Game/GamePlay/StraightMissile.cs`

**Features**:
- Flies in a straight line (no homing)
- Explodes on impact with cars or obstacles
- Applies force and stun to hit cars
- Auto-destructs after lifetime expires
- Ignores collision with owner car

**Impact Effects**:
- Forward force: 6000 (pushes car forward)
- Upward force: 2000 (lifts car slightly)
- Stun duration: 1.5 seconds
- Rotation torque for dramatic effect

### 3. PowerUpPickup.cs (Modified)
**Change**: Added `TripleMissile` to `PowerUpType` enum

```csharp
public enum PowerUpType
{
    Nitro,
    Shield,
    Missile,
    Shockwave,
    Barge,
    Repair,
    ShuntRed,
    TripleMissile  // NEW
}
```

### 4. PowerUpSystem.cs (Modified)
**Changes**:
1. Added `private TripleMissilePowerUp tripleMissilePowerUp;`
2. Auto-initializes component in `Awake()`
3. Added activation case in switch statement
4. Added `ActivateTripleMissile()` method

## How It Works

### Power-Up Activation Flow
```
1. Player collects TripleMissile pickup
   ↓
2. Player presses Space to use power-up
   ↓
3. TripleMissilePowerUp.ActivateTripleMissile() called
   ↓
4. Power-up becomes ACTIVE with 3 missiles
   ↓
5. Player taps Space/Click to fire missile #1
   ↓
6. Player taps Space/Click to fire missile #2
   ↓
7. Player taps Space/Click to fire missile #3
   ↓
8. All missiles used → Power-up ends
   ↓
9. Completion callback called → PowerUpSystem ready for next power
```

### Missile Flight
```
Launch → Straight Flight → Impact → Explosion
  ↓           ↓              ↓         ↓
Front     80 m/s speed   Hit car   Force applied
of car    No homing      or wall   + Stun effect
          8s lifetime              + Visual FX
```

## Usage in Game

### For Players:
1. **Collect** the Triple Missile power-up (orange color recommended)
2. **Activate** with Space key (like any power-up)
3. **Fire** by tapping Space or Left Click (3 times total)
4. Each missile shoots straight forward from the car
5. Power-up icon stays visible until all 3 are used

### For Level Designers:
Create power-up pickups with `PowerUpType.TripleMissile`:
```csharp
// On PowerUpPickup component
PowerUpType = TripleMissile
Respawn Time = 10s
Auto Respawn = true
```

## Inspector Setup

### On Player Car:
The components auto-initialize, but you can customize:

1. **TripleMissilePowerUp Component**:
   - Assign `Missile Launch Point` (Transform at front bumper)
   - Assign `Missile Prefab` (custom rocket model)
   - Assign `Explosion Prefab` (explosion effect)
   - Adjust `Missile Speed` (default 80 m/s)
   - Set `Missile Color` (default orange)

2. **Optional**: Create a custom launch point
   - Add empty GameObject to car front
   - Position 2-3 meters ahead
   - Assign to "Missile Launch Point"

## Testing

### Quick Test:
1. Play the game
2. Press `M` key (test shortcut in PowerUpSystem.Update)
3. Or collect a TripleMissile pickup
4. Press Space 3 times to fire all missiles
5. Watch them fly straight and explode on impact

### Debug Output:
```
Triple Missile activated! Press Space or Click to fire. Remaining: 3
Fired missile! Remaining: 2
Fired missile! Remaining: 1
Fired missile! Remaining: 0
Triple Missile power-up ended!
```

## Customization Tips

### Change Missile Appearance:
In TripleMissilePowerUp Inspector:
- Assign `Missile Prefab` with custom 3D model (rocket, arrow, etc.)
- Change `Missile Color` for different team colors

### Adjust Balance:
- **More missiles**: Increase `Max Missiles` (try 5)
- **Faster fire rate**: Decrease `Fire Cooldown` (0.1s)
- **Stronger impact**: Edit values in StraightMissile.cs
  - `impactForce = 8000f` (stronger push)
  - `stunDuration = 2f` (longer stun)
- **Longer range**: Increase `Missile Lifetime` (10s)

### Add Sound Effects:
- Assign `Launch Sound` (rocket firing)
- Missiles will play sound on each shot

## Network Sync (Multiplayer)

The power-up is **Photon-ready**:
- Uses `[PunRPC]` for visual effects on other clients
- Only the owner can fire missiles
- Other players see missiles flying
- Impact effects sync automatically

## Comparison with Other Power-Ups

| Feature | Nitro | Shield | Shockwave | ShuntRed | **TripleMissile** |
|---------|-------|--------|-----------|----------|-------------------|
| Duration | 3s | 5s | Instant | Instant | Until 3 used |
| User Control | No | No | No | No | **Yes (tap to fire)** |
| Multi-Use | No | No | No | No | **Yes (3 shots)** |
| Homing | N/A | N/A | N/A | Yes | **No** |
| Launch Point | N/A | N/A | N/A | Rear | **Front** |

## Known Behaviors

### Expected:
- ✅ Missiles fly straight (no curve or homing)
- ✅ Can shoot while driving at any speed
- ✅ Power-up stays active between shots
- ✅ Missiles explode on any collision
- ✅ Owner car is immune to own missiles

### By Design:
- Missiles don't follow terrain (fly straight)
- No target locking required
- Can miss if target moves
- Works best at medium-close range

## Future Enhancements (Optional)

Consider adding:
1. **UI Counter**: Show "2/3" missiles remaining
2. **Charge Bar**: Visual indicator of cooldown
3. **Aim Assist**: Subtle vertical adjustment for hits
4. **Different Patterns**: Spread shot (left/center/right)
5. **Power Variation**: Charged shot (hold to power up)

---

**Status**: ✅ Fully Implemented and Ready to Test
**Files Modified**: 2 (PowerUpPickup.cs, PowerUpSystem.cs)
**Files Created**: 2 (TripleMissilePowerUp.cs, StraightMissile.cs)
