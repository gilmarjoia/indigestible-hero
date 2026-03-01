# 🌽 The Indigestible Hero

> *"Ele é indigestível. Ele é inevitável. Ele é o caroço de milho."*

An endless runner 3D mobile game where you play as an immortal corn kernel racing through the human gastrointestinal tract — surviving bacteria, acid, enzymes and methane to emerge victorious on the other side.

---

## 📁 Project Structure

```
Assets/
├── Scripts/
│   ├── PlayerController.cs       # Touch input, 3-lane movement, jump, slide
│   ├── ChunkManager.cs           # Procedural chunk spawning + object pooling
│   ├── ChunkParser.cs            # XML → ChunkData deserialization
│   ├── VariableManager.cs        # DDA algorithm + stats tracking
│   ├── GameManager.cs            # Game state machine + biome transitions
│   ├── ComicDeathHandler.cs      # Slapstick death animation sequences
│   └── HUDManager.cs             # In-game HUD, game over screen
│
├── Shaders/
│   ├── ToonLit.shader            # URP: outline pass + toon diffuse + Blinn-Phong
│   └── ToonLit.hlsl              # Shared HLSL math utilities
│
└── Resources/
    ├── Chunks/
    │   ├── ChunkSchema.xsd               # XML validation schema
    │   ├── Esofago/          (5 chunks)  # Peristaltic waves, mucus
    │   ├── Estomago/         (5 chunks)  # Acid pools, enzymes, geysers
    │   ├── IntetinoDelgado/  (5 chunks)  # Villi labyrinths, Peyer's patches
    │   └── IntetinoGrosso/   (5 chunks)  # Bacteria colonies, methane bubbles
    └── Prefabs/                          # [Author-supplied in Unity]
```

---

## 🚀 Setup Instructions

### Prerequisites
- Unity **2022.3 LTS** or **2023.x** (URP template)
- Android Build Support module installed
- TextMeshPro package (via Package Manager)

### Steps

1. **Create a new Unity project** using the **Universal Render Pipeline (URP)** template.
2. Copy the entire `Assets/` folder from this repository into your Unity project's `Assets/` folder.
3. In Unity, open **Edit → Project Settings → Player**:
   - Set **Orientation** to `Landscape Left` (or `Auto Rotation`).
   - Set **Company/Product Name** as desired.
4. Open **Edit → Project Settings → Graphics** and ensure the URP asset is assigned.
5. Import **TextMeshPro Essentials** when prompted.

### Create Required Prefabs

Place prefabs under `Assets/Resources/Prefabs/`. The chunk system will look for these names:

| Prefab Name        | Biome          | Role               |
|--------------------|----------------|--------------------|
| `PeristalsisRing`  | Esofago        | Ring obstacle      |
| `MucusBlob`        | Esofago        | Lane blocker       |
| `MucusWall`        | Esofago        | Side wall          |
| `AcidPool`         | Estomago       | Ground hazard      |
| `EnzymeGlob`       | Estomago       | Projectile         |
| `GastricGeyser`    | Estomago       | Timed eruption     |
| `Villus`           | IntetinoDelgado| Tall villi         |
| `VillusLow`        | IntetinoDelgado| Low villi (slide)  |
| `MicroviliWall`    | IntetinoDelgado| Side wall          |
| `PeyerPatch`       | IntetinoDelgado| Immune tissue bump |
| `Bacterium`        | IntetinoGrosso | Small bacteria     |
| `BacteriumLarge`   | IntetinoGrosso | Large bacteria     |
| `GasCloud`         | IntetinoGrosso | Visual hazard      |
| `GasBurst`         | IntetinoGrosso | Ground eruption    |
| `MethaneBubble`    | IntetinoGrosso | Rolling hazard     |
| `Coin`             | All            | Collectible        |

### Apply the ToonLit Shader

1. Select any material in your project.
2. In the Inspector, set **Shader** → `IndigestibleHero/ToonLit`.
3. Tune `Outline Width`, `Shadow Threshold`, and `Specular Threshold` to taste.

### Scene Setup

Attach the following MonoBehaviours to GameObjects in your scene:

| Script             | Suggested GameObject |
|--------------------|----------------------|
| `GameManager`      | `_GameManager` (DontDestroyOnLoad) |
| `VariableManager`  | `_GameManager`       |
| `ChunkManager`     | `_ChunkManager`      |
| `HUDManager`       | `HUD Canvas`         |
| `PlayerController` | Player prefab root   |
| `ComicDeathHandler`| Player prefab root   |

Wire references in the Inspector.

---

## 🎮 Controls

| Action      | Touch            | Keyboard (editor) |
|-------------|------------------|-------------------|
| Lane left   | Swipe left       | `A` / `←`         |
| Lane right  | Swipe right      | `D` / `→`         |
| Jump        | Swipe up         | `Space`           |
| Slide       | Swipe down       | `Ctrl` / `S`      |

---

## 🧠 DDA Algorithm

Every **10 seconds**:

```
performanceScore = (coins × 1.5 + dodges × 1.0) / (missedCoins + 1.0)
```

| Score range | Difficulty Tier | Chunk filter |
|-------------|-----------------|--------------|
| 0 – 2.9     | 1               | Tags 1       |
| 3 – 6.9     | 2               | Tags ≤ 2     |
| 7 – 11.9    | 3               | Tags ≤ 3     |
| 12 – 19.9   | 4               | Tags ≤ 4     |
| 20+         | 5               | Tags ≤ 5     |

Speed increases by `0.5 m/s` per tier, capped at `18 m/s`.

---

## 🎨 Shader Features

- **Outline**: Classic vertex extrusion (inverted culling) — no post-process required, mobile-friendly
- **Diffuse**: 2-step NdotL quantization → hard shadow bands (true cel shading)
- **Specular**: Blinn-Phong with single hard threshold → wet/slimey surface look
- **Ambient**: `unity_AmbientSky` to prevent fully-black shadows

---

## 📜 License

MIT — use freely for commercial or educational purposes.

---

*Built with Unity URP + HLSL. Made with love and gastrointestinal fortitude. 🌽*
