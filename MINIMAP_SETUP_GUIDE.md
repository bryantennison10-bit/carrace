# Minimap Setup Guide

Yeh guide follow karo minimap system setup karne ke liye.

## Files Created:
1. `Assets/ACC_Multiplayer/Scripts/UI/MinimapSystem.cs` - Main minimap controller
2. `Assets/ACC_Multiplayer/Scripts/UI/MinimapWaypointRenderer.cs` - Alternative waypoint renderer (optional)

---

## Setup Steps:

### 1. Create Minimap Layer
1. Unity Editor mein jao: **Edit > Project Settings > Tags and Layers**
2. Ek naya layer banao: **"Minimap"** (Layer 8 ya koi bhi available layer)

### 2. Create Minimap UI Canvas
1. Hierarchy mein right-click: **UI > Canvas**
2. Canvas ko naam do: **"MinimapCanvas"**
3. Canvas Settings:
   - Render Mode: **Screen Space - Overlay**
   - Canvas Scaler ko set karo properly mobile ke liye

### 3. Create Minimap Display Panel
1. MinimapCanvas ke andar right-click: **UI > Panel**
2. Naam do: **"MinimapPanel"**
3. RectTransform settings:
   - Anchors: **Top-Right** (image ke jaise)
   - Position: X = -150, Y = -150 (top-right corner se)
   - Width: 200, Height: 200
   - Scale: 1, 1, 1

### 4. Add Mask (Circular Shape)
1. MinimapPanel mein **UI > Image** add karo
2. Naam do: **"MinimapMask"**
3. Settings:
   - Add Component: **Mask** (check "Show Mask Graphic" = false)
   - Image Type: **Filled** ya circular sprite use karo
   - Color: White (alpha = 1)
   - Stretch to fill parent

### 5. Add RawImage for Minimap Display
1. MinimapMask ke andar right-click: **UI > Raw Image**
2. Naam do: **"MinimapDisplay"**
3. Settings:
   - Stretch to fill parent (anchors = stretch all)
   - Yeh RenderTexture dikhayega

### 6. Add MinimapSystem Script
1. MinimapPanel (ya koi naya empty GameObject) select karo
2. **Add Component > MinimapSystem**
3. Settings configure karo:

```
Minimap Camera Settings:
- Camera Height: 100
- Camera Zoom: 50 (adjust karke dekho)
- Follow Player: ✓ (checked)

UI References:
- Minimap Display: MinimapDisplay (RawImage) drag karo
- Minimap Render Texture: Create New (niche dekho)

Waypoint Rendering:
- Waypoint Circuit: Scene se WaypointCircuit object drag karo
- Waypoint Line Color: Cyan/Blue
- Waypoint Line Width: 2
- Waypoint Line Segments: 200

Car Icons:
- Icon Scale: 1
- Minimap Layer: Minimap (jo layer banaya tha)

Auto-Detection:
- Auto Detect Cars: ✓ (checked)
- Player Tag: "Player" (apne player car ka tag)
- AI Tag: "AIPath" (AI cars ka tag check karo)
```

### 7. Create RenderTexture
1. Project window mein right-click: **Create > Render Texture**
2. Naam do: **"MinimapRT"**
3. Settings:
   - Size: 512 x 512
   - Depth Buffer: 16
   - Anti-aliasing: None
4. Is RenderTexture ko MinimapSystem ke **Minimap Render Texture** field mein drag karo

### 8. Create Car Icons (Simple Method)
MinimapSystem automatically default icons banayega (cubes), lekin custom icons ke liye:

#### For Player Icon:
1. Hierarchy mein empty GameObject banao: **"PlayerIconPrefab"**
2. Settings:
   - Layer: **Minimap**
   - Add child: Cube ya Sprite
   - Color: Green
   - Size: x=2, y=0.5, z=3 (arrow shape ke liye)
3. Prefab banao: Project window mein drag karo
4. Scene se delete karo
5. MinimapSystem me **Player Icon Prefab** mein ye prefab assign karo

#### For AI Icon:
1. Same process, bas color **Red** rakho
2. MinimapSystem me **AI Icon Prefab** mein assign karo

### 9. Check Tags
Player aur AI cars ke tags check karo:
1. Player car select karo, Inspector mein **Tag** = "Player" hona chahiye
2. AI cars select karo, **Tag** = "AIPath" (ya jo bhi use ho raha hai)

---

## Testing:

1. Play mode mein jao
2. Minimap top-right corner mein dikhna chahiye
3. Check karo:
   - ✓ Blue/cyan line waypoints ko follow kar rahi hai (circular track)
   - ✓ Green icon player car ko follow kar raha hai
   - ✓ Red icons AI cars ko follow kar rahe hain
   - ✓ Camera player ke saath move kar raha hai

---

## Troubleshooting:

### Minimap blank hai:
- Check Minimap Layer properly set hai
- Check RenderTexture assigned hai
- Check Camera culling mask = Minimap layer only

### Waypoints nahi dikh rahe:
- Check WaypointCircuit assigned hai MinimapSystem mein
- Check LineRenderer ka layer = Minimap
- Check material assigned hai (ya default use hoga)

### Car icons nahi dikh rahe:
- Check car tags sahi hain ("Player", "AIPath")
- Check Auto Detect Cars enabled hai
- Console mein dekho cars detect ho rahe hain ya nahi

### Icons rotate nahi ho rahe:
- MinimapIcon script automatically rotation handle karti hai
- Check car transform properly assigned hai

---

## Advanced Settings:

### Zoom Control:
Runtime mein zoom change karne ke liye:
```csharp
MinimapSystem minimap = FindObjectOfType<MinimapSystem>();
minimap.SetZoom(30f); // Smaller = More Zoom In
```

### Manual Car Addition:
Agar cars runtime pe spawn ho rahe hain:
```csharp
MinimapSystem minimap = FindObjectOfType<MinimapSystem>();
minimap.AddCarToMinimap(carTransform, isPlayer: false);
```

### Camera Rotation with Player:
Agar minimap player ke saath rotate karna hai:
MinimapSystem.cs mein line 177-178 uncomment karo:
```csharp
minimapCamera.transform.rotation = Quaternion.Euler(90f, playerCar.eulerAngles.y, 0f);
```

---

## Performance Tips:

1. RenderTexture size 512x512 se zyada mat rakho (mobile ke liye)
2. Waypoint segments 200 se kam karo agar lag ho (100-150 theek hai)
3. Icon scale chota rakho (0.5 - 1.5)
4. Camera orthographic size optimize karo scene size ke according

---

## Visual Improvements:

### Border Add karna:
1. MinimapPanel mein **UI > Image** add karo
2. Naam: "MinimapBorder"
3. Circular border sprite use karo
4. Color: White/Gold
5. Order in Layer: High number (top pe dikhe)

### Background:
MinimapPanel ka **Image** component enable karo:
- Color: Dark (0, 0, 0, 0.5) - semi-transparent black

---

## Circular Mask ke liye Sprite:
Agar circular mask ki sprite chahiye:
1. Photoshop/Paint mein white circle banao (512x512 black background pe)
2. PNG save karo
3. Unity mein import karo
4. Texture Type: **Sprite (2D and UI)** set karo
5. MinimapMask ke Image component mein assign karo

---

Yeh complete setup hai! Agar koi problem aaye ya customization chahiye, batao!
