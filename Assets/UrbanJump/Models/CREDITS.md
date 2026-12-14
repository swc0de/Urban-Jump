# Building model credits

The three tower-block styles in the street-level city are built from these models, all licensed
**CC BY 4.0** (<https://creativecommons.org/licenses/by/4.0/>): free to use, change and
redistribute, **as long as the authors are credited**. Keep this file with the models, and
credit them in the game's credits if you ship it.

| Folder | Model | Author | Source |
|---|---|---|---|
| `Panel` | "Panel" | Máté Varga | <https://sketchfab.com/3d-models/panel-d12f998ee04646179153bb8ca6fbb981> |
| `Tower` | "Block of Flats 1" | rhcreations | <https://sketchfab.com/3d-models/block-of-flats-1-fc5a4c3fdfc942b9a728cef5b4ccb362> |
| `Slab` | "Hutchesontown Council Flats" | novusod | <https://sketchfab.com/3d-models/hutchesontown-council-flats-d13475c04e964d3d9dfb09cb54337e37> |

## Changes made

The original GLB files were downloaded from Sketchfab and modified:

- **Rescaled** to real size, with 2.85 m per storey.
- **Rotated** where needed, so the long side runs along X.
- **Converted** to Unity's coordinate system.
- **Cut** into a 3 x 3 grid of pieces: ground, middle and roof storeys, by start, middle and end bays.
  The cuts sit exactly on each facade's repeat, so stacking copies of the middle pieces makes
  taller and longer buildings with the windows, doors and balconies kept at their real size.
  Triangles crossing a cut were split exactly.
- **Re-saved** in a small binary format (`<Name>.bytes`, described in
  `Scripts/Editor/ImportedBuildings.cs`).
- **Textures** resized to at most 1024 px and saved as JPEG.

`Urban Jump > Build Everything` stacks the pieces into nine building variants, from 11 up to
27 storeys.
