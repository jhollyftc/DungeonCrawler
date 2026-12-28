# Forgotten · Restored armoury

The four GLBs are fresh Blender exports. Their paired .blend files contain the editable meshes and packed source textures. Units are metres and each root sits at the grip. The GLBs use Y up. The Blender files use Z up. Keep vertex colours enabled for the added metalwork.

| Model | Blender controls and geometry |
|---|---|
| Crossbow_Siege | Forward along +X. Select the left limb, right limb and string and set **Draw** to the same value from 0 to 1 on all three. The front crown, rail saddle and shoes are fixed. The latch and trigger remain part of the stock. |
| Rapier_Exile | Point along +Z. One joined basket and grip, a gilt collar and a new tapering diamond blade. The tip sits 0.99 m along +Z from the grip. |
| Flail_Chapel | Extended along +Z. Pose from Grip swivel through Link 01 to Link 11, Head swivel and Crown. The local origins sit at the preceding joints. These are parented meshes for animation, without baked motion or physics constraints. |
| Axe_Bearded | Head along +Z and edge toward −X. The haft and head retain the continuous Tripo finish. |

## Rebuild and verify

Use Blender 5.1 in background mode. The scripts in the parent directory expect the four original GLBs in Documents/Forgotten/GLB Models under the user's home. FORGOTTEN_GLB can point to another directory with the same originals. The mesh cuts are specific to this batch. Rebuilding writes new copies of the .blend and .glb files in this directory, so save manual revisions separately.

From the project root, with Blender on the path, run

```
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Armoury/RestoreTripo.py --
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Armoury/CheckTripo.py
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Armoury/RenderTripo.py
```

The checks reload the GLBs, weld coincident export seams in memory, test topology and dimensions, check the crossbow's sightline and five draw poses, and check the flail linkage at rest. The renders are under AssetReview/Armoury/Tripo.

Run [ImportHeavyArms.py](../ImportHeavyArms.py) in Blender from the project root, then **Tools → Forgotten → Rebuild campaign arms** in Unity. This imports the four restored GLBs for the campaign, with the original texture maps, metal repairs, rigid flail links and a shared Draw blend shape. World pickups and the forge use the resting meshes.
