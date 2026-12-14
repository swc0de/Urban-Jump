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
| `People` | "WIP - Lowpoly People - 2" | Loïc Norgeot | <https://sketchfab.com/3d-models/wip-lowpoly-people-2-4cf6f452719c4363bab5faddbc221391> |
| `Cars` | "Generic passenger car pack" | Comrade1280 | <https://sketchfab.com/3d-models/generic-passenger-car-pack-20f9af9b8a404d5cb022ac6fe87f21f5> |
| `Dumpster` | "Dumpster Bin" | Deva C: | <https://sketchfab.com/3d-models/dumpster-bin-7daac324578348899321e9ea3cea25bb> |
| `Trees` | "Mighty Oak Trees" | Jagobo | <https://sketchfab.com/3d-models/mighty-oak-trees-4f6ab5594a8a415aba3f958682b9ced5> |

One model has a **non-commercial** licence, **CC BY-NC 4.0**
(<https://creativecommons.org/licenses/by-nc/4.0/>): free to use and share, with credit, but
**not in anything sold or otherwise used commercially**. Replace it before selling the game.

| Folder | Model | Author | Source |
|---|---|---|---|
| `Traffic` | "Traffic Light" | Lyskilde | <https://sketchfab.com/3d-models/traffic-light-321e93bc36af4531b350febcfefee621> |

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
- **People**: only the six textured figures are used, each scaled to 1.75 m, standing on the
  ground and facing +Z. The plain untextured copies were left out.
- **Cars**: split into ten separate cars (body plus its own wheels), each turned to face +Z.
  The ground disc was left out.
- **Dumpster**: scaled to 1.85 m wide.
- **Traffic Light**: scaled to 3.4 m tall, turned to face +Z and pivoted on its post; the centres
  of its three lenses are recorded so the game can light one of them.
- **Trees**: scaled to about 8.5-11 m tall, each of the three oaks in two simplified versions
  (about 24-48 thousand and 9-18 thousand triangles, from about 115 thousand): the bark was
  simplified by merging nearby vertices, and some of the leaf clusters were removed and the
  rest enlarged so the crowns stay full. The leaves use cut-out instead of blended transparency.
- **Cracked**: the scan's mesh is not used. Its colour and surface detail were baked into a
  flat decal texture with a soft transparent edge and a matching normal map, levelled to the
  brightness of the rest of the concrete.
