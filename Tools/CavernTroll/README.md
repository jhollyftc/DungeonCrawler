# Stonehide

The playable cavern troll uses `Assets/Resources/CavernTroll.prefab`. The encounter generator loads it by resource name. Unity drives gait, combat, expressions, cloth, gaze and death procedurally. The Blender timeline is a pose library for inspecting deformation. Frame 1 is the bind pose. The 12 named markers cover the two strides, foot pass, rock lift and throw, and melee poses.

## Authoring

The troll prefab references the mastered WAVs in `Assets/Art/Characters/CavernTroll/Audio`. The game requires no online connection. To remaster the local MP3s from `AssetReview/TrollVoice`, run `node Tools/ElevenLabs/masterTroll.mjs` at the project root with FFmpeg available. Running `node --env-file=.env Tools/ElevenLabs/troll.mjs --generate` spends credits on missing source takes only. Keep the mastered WAVs in place when rebuilding Stonehide.

* `TrollSource.glb` is a copy of the supplied T-pose model. The source color map is 1024 square. The detail pass builds 2048-square albedo, relief and surface images. The Unity importer limits the surface mask to 1024. Green carries roughness and blue carries metallic.
* `Stonehide.blend` contains an editable armature, the supplied eyes, separate leather controls, facial poses and hand shapes. The Unity importer replaces the eye geometry with tracking globes using DeepAmber and adds the tongue. It fits the vertices to the shared gameplay skeleton.
* `BuildStonehide.py` generates the blend file, textures and `Stonehide.bytes` and `LiftShapes.bytes` from the GLB and the saved reference poses in `HipReference.zip` and `ArmReference.bin`. Run from the project root with Blender 5.1 in background mode using `blender --background --factory-startup --python Tools/CavernTroll/BuildStonehide.py`. This overwrites the generated files. Save manual Blender edits separately. The script reads the GLB, so manual changes in the .blend do not propagate to Unity automatically.
* To bake the exported data, copy `StonehideImporter.cs` into `Assets/Editor` and use **Tools → Forgotten → Rebuild Stonehide**. This regenerates the mesh, materials and prefab. Existing game assets are ready to use without rebuilding.
* Bone indices 20–21 drive the eyes, 22–25 support knees and hips, and 26–29 drive the side panels and front and rear flaps. Keep shape order consistent with OgreFace and TrollBoulder. Bones 30–35 support the two shoulder caps, elbows and wrist wraps. Shapes 9–12 drive the fists and two-handed grip. The importer inserts Half.L and Half.R as 50% frames of the fist shapes, keeping the runtime indices unchanged.
* `ArmReference.bin` stores the 53,358 fitted body positions followed by 36 bind matrices and 12 sets of 36 bone transforms in Unity space. The shoulder fit uses these poses with the source GLB vertex order. Regenerate that data if the underlying mesh or joint placement changes.
* `LiftReference.bin` contains 36 Unity bone matrices for each of three boulder poses at 2.15, 2.375 and 2.50 seconds (frames 86, 95 and 100 at 40 fps). Recapture after changing the lift or rig. Blender solves the shoulder and upper arm corrections in pose space and exports bind-space deltas. `CorrectLift` blends Raise, Overhead and Release at indices 13–15 with the attack weight.
* `CavernTrollBaker.cs` and the HipLoops files belong to the previous model. Running the old baker would replace Stonehide with that model.





