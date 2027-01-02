# Goblin armor

The dungeon equips one set per Goblin when the population is placed. Existing encounter counts, health, weapons, parries and shields are independent of the plates. Fragile actors keep their original behavior.

| Depth | Set | Physical damage reduction |
| --- | --- | --- |
| 1–3 | Original Goblin | 0% |
| 4–6 | Layered pauldrons, bracers, greaves and knee guards | 15% |
| 7–9 | Add breastplate, cross strap and belt | 25% |
| 10 onward | Add open-ear helmet with cheek plates and nasal guard | 35% |

The armor reduces melee, thrown and projectile damage after ordinary guard resolution. Spells, falls, environmental damage, burning and venom bypass the plates. Passive reduction does not count as a shield block.

## Rebuilding

1. From the project root run Blender with `--background --factory-startup --python-exit-code 1 --python ArtSource/Goblin/Forge.py`. The script models each plate in the rest coordinates of Goblin_New.fbx. It exports the rigid joint groups and three shared 2048�1024 textures for color, normal detail and roughness/metallic response. The right half of each atlas tracks wear on exposed bevels.
2. In Unity choose **Tools → Forgotten → Bake Goblin armor**. The builder converts those groups into one skinned mesh per tier using the original bind poses. Only the selected tier loads. All three use the same Dungeon/ToonLit material.
3. Run the development build with `-depthReview -storyReview -ironReview`. This checks spawned Goblins at 10, 7, 4 and 3, a real thrown hit at each armored depth, bypass types, shared bones and shader. Run in the editor for the four portrait angles and an armored skeleton lighting reference in Logs/IronReview.


## Individual goblins

GoblinProfile uses the dungeon seed, depth and original spawn coordinates. The skin tint uses vertex colors from Profiles.py. Red marks possible skin near garment edges, green includes warm skin highlights, and both are zero on the tunic. ToonLit checks the original olive pigment near borders. The separately equipped plates still multiply the artist's armor tint. IronReview captures LightNeutral and Armor1_0 from the same frame for comparison. The eyes use an independent resting iris color and retain the existing red alert response. The Armature scales by 0.95 to 1.15 around the floor. Compare Original1 and Lineup1 in Logs/IronReview to see the same six appearance rolls at the old and current ranges. Gait uses the rig scale. Navigation, the root collider, weapon statistics and AI ranges stay unchanged.

The six Profile shapes follow the eleven animated expressions. After regenerating the original Goblin_Expressions asset, run `python ArtSource/Goblin/Profiles.py` from the project root with NumPy and SciPy installed. The script expects this mesh topology and refuses a second bake. It leaves the UVs, triangle order and original expression indices intact. Check both ears on the tier 3 helmet and the two exposed tusks in a snarl.
