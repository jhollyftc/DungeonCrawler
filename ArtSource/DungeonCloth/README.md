# Goblin cloth

The Goblin prefab uses Goblin_Expressions_Cloth.asset. The original Goblin_Expressions.asset remains untouched. The Skeleton Mage uses its original mesh and movement.

## Rebuild from project root

1. Run ReadGarments.py with Python, NumPy, SciPy and Pillow. It reads Unity text meshes and the original texture maps into Logs. Vertex selections depend on the current topology and UVs.
2. Run Blender 5.1 in background with --python ArtSource/DungeonCloth/Bake.py. The pinned panels model the belt seam through a recurring stride. Three settled cycles are averaged and filtered for a continuous loop. Goblin.bin stores sparse displacements in the mesh bind space.
3. Run DungeonClothBake.Bake in the Unity editor to regenerate the Goblin mesh copy. Existing .meta GUIDs must be preserved. Verify internal mesh names after creating any new assets.
4. Use -depthReview -storyReview -clothFilm in a development player to exercise the clips with controlled velocity inputs. Check Balance/Garments and the player log.

The Goblin uses its procedural stride angle. It has 12 samples per full stride. Slow movement attenuates the bake. There is no runtime cloth solver or live environment collision. Casting and attack-specific secondary motion are outside the locomotion bake.

