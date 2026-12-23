# Stone toad

The playable prefab and mono clips are in Assets/Resources/StoneToad. The mesh and hide are in Assets/Art/Characters/StoneToad. The hide is the source GLB's embedded JPEG. The game animates the rig procedurally in StoneToad.cs. The original Build.py rig is the source for both swimmers.

To regenerate from the original GLB, run Blender 5.1 from the repository root with `--background --factory-startup --python Tools/StoneToad/Build.py -- "path/to/stone toad 3d model.glb"`. This overwrites the packed Blender rig and Skin.bytes and renders test poses under AssetReview/StoneToad. Preserve any manual edits first.

To bake Skin.bytes into Unity, temporarily copy ToadImporter.cs into Assets/Editor, let Unity compile, then choose Tools > Bake Stone Toad. Existing asset GUIDs are preserved. Remove the temporary copy after baking. This intermediate prefab provides the face and materials. Finish with the swimming rig below before entering Play Mode. To regenerate the croak, landing, tongue and bite sounds from the project root, run `node Tools/StoneToad/Voice.cjs`.

The hide is submesh 0. The second index buffer in Skin.bytes holds the palate. The third holds the two replacement eyes. Build.py also generates Amber.png. The eye globes are bound to bones 3 and 4, tracking independently in skull space. Keep the jaw at bone 17 and the Tongue child under the skinned root. The Tongue child is an empty mesh slot until StoneToad.Tongue.cs generates the flexible tongue at runtime. Both oral materials use the existing mimic tissue texture.

StoneToad.Ragdoll.cs creates the physics bodies only on death. The live capsule and navigation agent are disabled first. The body remains dynamic for eight seconds before the sink and cleanup.

The lip split follows a connected path along the original fold. The binding script classifies the adjacent hide by surface distance. Keep the lining rows explicitly indexed because each row can be separated by a different number of duplicated UV vertices.

A successful tongue hit reasserts horizontal velocity through FirstPersonController. A block, parry or miss never starts the pull. Cover, stagger, death, reaching the mouth or the 1.12 second limit releases it. Saliva uses the mimic renderer with toad-specific anchors and extra droplets on the tongue.

Only reeling the player within reach triggers Bite. The toad releases the tether, commits to the player's bearing, and snaps 0.68 animation seconds later. It checks line of sight, height and lateral position at contact. Shield mitigation and parry reactions use the standard melee damage path.

Pool ambushers keep their brow above the water and legs visible through the clear pool. StoneToad.Ambush.cs anchors the pose to the waterline and releases it during takeoff. The cavern owns one reusable spray mesh and uses the existing river material. Breach.wav layers Water_Hit_2, Water_Hit_4 and footstep_water_02 from Assets/Audio/SoundFiles. Frozen water delays launch until thaw.

### Adult swimmer

From the project root run Blender with `--background --factory-startup --python Tools/StoneToad/Toadlet.py -- adult`. This uses the full-resolution torso and creates `StoneToadSwimmer.blend` and `Logs/StoneToadSwimmer.bytes`. It replaces any edits in that swimmer copy. Temporarily copy ToadletImporter.cs to Assets/Editor and choose **Tools > Bake Swimming Stone Toad**. Remove the temporary importer and meta after baking. This updates the adult mesh and prefab in place. The jaw stays at 17, followed by left and right webs at 18 and 19. Both ages use ToadStroke.cs.

### Ambient toadlet

The juvenile has a dedicated 20-bone rig and separate articulated hind legs. Its Unity prefab shares the adult materials. The editable source is `Toadlet.blend`. To regenerate it and the Unity staging file (`Logs/ToadletSwimmer.bytes`), run `blender --background --python Tools/StoneToad/Toadlet.py` from the project root after the adult build. This rebuilds the juvenile from StoneToad.blend and replaces any hand edits in Toadlet.blend.

Temporarily copy `ToadletImporter.cs` into `Assets/Editor`, run **Tools > Bake Cavern Toadlet** in Unity, then remove that temporary copy and its meta file. Only the juvenile mesh and prefab are saved. The controller uses joints 8–10 and 14–16 for thighs, calves and hocks, with webbed feet on 18–19. Keep their order in sync with CavernToadlet.Swim.cs.

