# Model credits

The tower blocks and street props in the city are built from these models, all licensed
**CC BY 4.0** (<https://creativecommons.org/licenses/by/4.0/>): free to use, change and
redistribute, **as long as the authors are credited**. Keep this file with the models, and
credit them in the game's credits if you ship it.

| Folder | Model | Author | Source |
|---|---|---|---|
| `Panel` | "Panel" | Máté Varga | <https://sketchfab.com/3d-models/panel-d12f998ee04646179153bb8ca6fbb981> |
| `Tower` | "Block of Flats 1" | rhcreations | <https://sketchfab.com/3d-models/block-of-flats-1-fc5a4c3fdfc942b9a728cef5b4ccb362> |
| `Slab` | "Hutchesontown Council Flats" | novusod | <https://sketchfab.com/3d-models/hutchesontown-council-flats-d13475c04e964d3d9dfb09cb54337e37> |
| `Poles` | "Abandoned street lights pack" | sergeilihandristov | <https://sketchfab.com/3d-models/abandoned-street-lights-pack-c853eca300e8435d8fe9206bcb524eda> |
| `Sidewalk` | "Sidewalks" | Caboose3d | <https://sketchfab.com/3d-models/sidewalks-367535935e694b84a539216b5b474074> |
| `Barriers` | "Concrete Barriers" | Arsen Ismailov | <https://sketchfab.com/3d-models/concrete-barriers-96f1e7a248a44137b5943c0fb57c36a8> |
| `Dwellings` | "Urban Concrete Dwellings" | Nicolai Kilstrup | <https://sketchfab.com/3d-models/urban-concrete-dwellings-0aa7f8a6e8d6453c9112124662471216> |
| `Cracked` | "Cracked Concrete Old 3D Scan" | grafi | <https://sketchfab.com/3d-models/cracked-concrete-old-3d-scan-2d01ca3fd8fb4e96bf591110389a128c> |

## Changes made

The original GLB files were downloaded from Sketchfab and modified:

- **Rescaled** to real size, with 2.85 m per storey.
- **Rotated** where needed, so the long side runs along X.
- **Converted** to Unity's coordinate system.
- **Cut** into a 3 x 3 grid of pieces: ground, middle and roof storeys, by start, middle and end bays.
  The cuts sit exactly on each facade's repeat, so stacking copies of the middle pieces makes
  taller and longer buildings with the windows, doors and balconies kept at their real size.
  Triangles crossing a cut were split exactly.
- **Re-saved** in a small gzip-compressed binary format (`<Name>.bytes`, described in
  `Scripts/Editor/ImportedBuildings.cs`).
- **Textures** resized to at most 1024 px (512 px for textures with transparency) and saved as
  JPEG, or PNG where they need transparency. Very bright textures were toned down to sit with
  the rest of the scene.

`Urban Jump > Build Everything` stacks the pieces into nine building variants, from 11 up to
27 storeys.

The street props were changed too:

- **Poles**: split into eight separate poles, each pivoted on its mast at ground level, with
  the points where its wires attach recorded so new wires can be strung between poles.
- **Sidewalk**: split into single paving slabs (four plain, one cracked, one broken) and four
  large pads, each pivoted on its top surface.
- **Barriers**: split into seven separate barriers, each standing on its base.
- **Dwellings**: small clutter (bottles, cans, labels, cigarettes, leaves) was removed to keep
  the file size down.
- **Cracked**: the scan's mesh is not used. Its colour and surface detail were baked into a
  flat decal texture with a soft transparent edge and a matching normal map, levelled to the
  brightness of the rest of the concrete.
