# Photo texture credits

All six sets are from [Poly Haven](https://polyhaven.com) and are **CC0 (public domain)**:
free to use, change and redistribute, no attribution required. They're credited here anyway.

| Folder | Poly Haven asset | Author(s) | Real size of one tile | Used on |
|---|---|---|---|---|
| `Wall_A` | [Concrete](https://polyhaven.com/a/concrete) | Rob Tuytel | 4 m | `Concrete_Wall_A` (board-form walls) |
| `Wall_B` | [Concrete Slab Wall](https://polyhaven.com/a/concrete_slab_wall) | Dimitrios Savva | 2.3 m | `Concrete_Wall_B` |
| `Wall_C` | [Concrete Layers 02](https://polyhaven.com/a/concrete_layers_02) | Rob Tuytel | 2 m | `Concrete_Wall_C` |
| `Dark` | [Concrete Wall 006](https://polyhaven.com/a/concrete_wall_006) | Dario Barresi, Charlotte Baglioni | 2 m | `Concrete_Dark` (tunnel, undersides) |
| `Floor` | [Concrete Floor Worn 001](https://polyhaven.com/a/concrete_floor_worn_001) | Dimitrios Savva, Rico Cilliers | 3 m | `Concrete_Floor` |
| `Rust` | [Rusty Metal 04](https://polyhaven.com/a/rusty_metal_04) | Amal Kumar | 2 m | `Metal_Rust`, `Metal_Fan` |

## How they were processed

Downloaded at 1K. Each set was turned into the three maps HDRP/Lit wants:

- **Albedo.jpg**: the diffuse map. The concrete sets were partly desaturated (to 45% of their
  colour) and levelled to the same average brightness as the procedural concrete (about 0.50
  sRGB for walls, 0.46 for the floor), so swapping textures doesn't change the lighting balance.
  The rust is left at its natural colour.
  Large-scale light/dark patches, and the horizontal bands of `Wall_B` and `Wall_C`, were
  flattened (fine detail kept), because those are what make a repeating tile noticeable.
- **Normal.jpg**: Poly Haven's OpenGL normal map, unchanged (Unity uses the OpenGL convention).
- **Mask.png**: built from Poly Haven's ARM map. R = metallic (only on the rust), G = ambient
  occlusion, B = detail mask (white), A = smoothness (1 − roughness), shifted so the average
  matches the procedural concrete. Ambient occlusion was softened by about half.

The materials tile each set at its real-world size, using world-space triplanar mapping.
Switch back to the generated textures with **Urban Jump > Photo Textures (CC0)**.
