# Quick Setup Guide - Shunt (Red) Powerup

## ✅ What's Been Done

1. **PowerUpType Enum Updated**
   - Added `ShuntRed` to [PowerUpPickup.cs](PowerUpPickup.cs)

2. **New Scripts Created**
   - [ShuntRedPowerUp.cs](ShuntRedPowerUp.cs) - Main powerup controller
   - [HomingMissile.cs](HomingMissile.cs) - Homing projectile behavior

3. **PowerUpSystem Updated**
   - Auto-initializes ShuntRedPowerUp component
   - Handles ShuntRed activation
   - Integrated into activation switch

4. **UI System Updated**
   - [PowerUpUIController.cs](PowerUpUIController.cs) now supports ShuntRed sprite

## 🎮 Quick Start (3 Steps)

### Step 1: Test in Scene
1. Open your racing scene in Unity
2. Find or create a PowerUpPickup GameObject
3. Set `PowerUpType` dropdown to **ShuntRed**
4. Play and collect the powerup!

### Step 2: Add Visual Assets (Optional)
The system works with defaults, but for better visuals:

**For Powerup Pickup:**
- Create a red glowing sphere or energy ball
- Attach to the PowerUpPickup GameObject

**For UI:**
1. Import a red missile icon sprite
2. Select your UI Canvas → PowerUpUIController
3. Drag sprite to `Shunt Red Sprite` field

**For Missile (Optional):**
- If you want a custom missile model instead of the default sphere
- Create prefab with mesh, trail, particles
- Assign to car's `ShuntRedPowerUp → Missile Prefab`

### Step 3: Configure Settings (Optional)
Select your car in the hierarchy and adjust:

**ShuntRedPowerUp Component:**
- `Target Detection Range`: 150 (how far it can lock on)
- `Impact Force`: 8000 (push strength)
- `Upward Force`: 3000 (flip height)

## 🎯 Default Behavior

**Without any setup, the Shunt Red powerup will:**
- ✅ Auto-detect nearest target
- ✅ Fire a red glowing sphere missile
- ✅ Home in on the target
- ✅ Create explosions on impact
- ✅ Flip cars dramatically into the air
- ✅ Stun hit cars for 2 seconds

## 🔍 How to Test

1. **Place two cars in scene** (or use AI/multiplayer)
2. **Add PowerUpPickup** with type = ShuntRed
3. **Drive into pickup** with Car 1
4. **Press SPACE** to activate
5. **Watch Car 2 get flipped!** 🚗💥

## ⚙️ Key Settings to Tweak

| Want to... | Adjust this setting | Where |
|-----------|-------------------|-------|
| Flip cars higher | Upward Force ↑ | HomingMissile |
| Push cars farther | Impact Force ↑ | HomingMissile |
| Lock from farther away | Target Detection Range ↑ | ShuntRedPowerUp |
| Make missile faster | Speed ↑ | HomingMissile |
| Better tracking | Turn Speed ↑ | HomingMissile |
| Affect more cars | Impact Radius ↑ | HomingMissile |

## 🎨 Visual Customization

### Change Missile Color
In Inspector → HomingMissile → Missile Color:
- Red (default): (255, 51, 51)
- Blue: (51, 51, 255)
- Green: (51, 255, 51)
- Purple: (200, 51, 255)

### Add Particle Effects
Assign these optional fields:
- `Launch Particles` - Effects when firing
- `Trail Effect` - Auto-created, but you can customize
- `Explosion Prefab` - Custom explosion on impact

## 🐛 Troubleshooting

**"No valid target found" message:**
- Make sure there are other cars nearby (within 150m)
- Check that cars have `CarController` component
- Verify Car Layer Mask is set correctly

**Missile doesn't flip cars:**
- Cars need Rigidbody (not kinematic)
- Try increasing Upward Force to 5000+
- Check car mass isn't too heavy

**Can't see the powerup:**
- Check PowerUpPickup → Visual Object is active
- Ensure powerup isn't underground
- Try adjusting Bob Height for visibility

## 📝 Notes

- **Default missile**: Red glowing sphere (created automatically)
- **Networking**: Ready for Photon multiplayer
- **Performance**: Optimized with layer masks and efficient targeting
- **Physics**: Uses ForceMode.Impulse for instant impact
- **Smart targeting**: Prefers targets in front of player

## 🚀 Next Steps

After testing, you might want to:
1. Create multiple ShuntRed pickups around your track
2. Add a unique red icon for the UI
3. Create a custom missile model/prefab
4. Add explosion sounds and effects
5. Balance the force values for your game feel
6. Test in multiplayer with Photon

---

**Need Help?** Check [SHUNT_RED_README.md](SHUNT_RED_README.md) for detailed documentation.

**Status:** ✅ Ready to use immediately with defaults!
