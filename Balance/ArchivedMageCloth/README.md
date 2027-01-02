# Goblin and shrine mage cloth

The two prefabs reference separate _Cloth mesh copies. To switch either character back, restore just its original prefab from Balance/BeforeGoblinMageCloth.zip. TravelCloth ignores meshes without TravelCloth0. The originals are Goblin_Expressions.asset and ShrineSkeleton.asset. Keep the internal name ShrineSkeleton for damage and breakup logic.

## Rebuild from project root

1. Run ReadGarments.py with Python, NumPy, SciPy and Pillow. It reads Unity text meshes and the original texture maps into Logs. Vertex selections depend on the current topology and UVs.
2. Run Blender 5.1 in background with --python ArtSource/DungeonCloth/Bake.py. The pinned panels model the belt and sleeve seams through a recurring stride. Three settled cycles are averaged and filtered for a continuous loop. The two .bin files store sparse displacements in the mesh bind space.
3. Run DungeonClothBake.Bake in the Unity editor to regenerate both mesh copies. Existing .meta GUIDs must be preserved. Verify internal mesh names after creating any new assets.
4. Use -depthReview -storyReview -clothFilm in a development player to exercise the clips with controlled velocity inputs. Check Balance/Garments and the player log.

The Goblin uses its procedural stride angle. The mage follows the relative lead and lag of its animated feet. Each has 12 samples per full stride. Slow movement attenuates the bake. There is no runtime cloth solver or live environment collision. Casting and attack-specific secondary motion are outside the locomotion bake.

