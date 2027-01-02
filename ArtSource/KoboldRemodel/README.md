# Kobold Scout

Open KoboldScout.blend in Blender 5.1. The approved Kobold4_Remodeled.blend remains the unrigged source. The rig is saved in its rest pose. Pose Jaw about the left–right axis to open the mouth. The lower gum and tongue follow the jaw. The upper teeth follow Head. LeftEye, RightEye, LeftEar and RightEar are independent. Blink, Brow and Snarl live on the body as shape keys.

Each hand has three joints per digit including the thumb. The old Fingers transforms are retained for gameplay contact tracking. The forearm twist bones share rotation with the wrists. The 28 original gameplay indices are followed by eight tail segments, twelve left digit joints, twelve right digit joints and two twist joints.

## Rebuilding

Use Blender 5.1 in background mode from the project root. Run --python ArtSource/KoboldRemodel/SimulateHem.py first. It reads Thrust.bin, the 60 Hz local joint capture from the development player, runs the pinned cloth cage against the thighs and writes Logs/cloth.npz. Repeat the simulation with -- --gait after the script path to generate Logs/gait.npz from Gait.bin. Then run --python ArtSource/KoboldRemodel/ScoutRig.py to regenerate the rig, textures, Scout.bin, Hem.bin and animated KoboldThrust.blend. This overwrites manual Blender edits. The binary contains rest coordinates, weights and morphs. ScoutRigBuilder.Bake in the Unity Editor imports the two matching binaries and updates Kobold_Character.prefab. The validated spear motion is procedural in KoboldCombat.cs. There is no baked timing dependency between Blender and the attack event.

## Reviewing the attack

Run the development player with -depthReview -storyReview -economyReview -scoutFilm to record the depth 20 trial in Balance/Frames. Side, front, overhead and hand views are sampled at 60 game frames per second. The review also records an off-axis miss and a close-range release and regrip. The visual armor pass is deferred. The current depth rules still govern mitigation.



Run TestScoutIsolation.py in Blender from the project root to rotate the joints one at a time. Logs/ScoutRelative.csv counts movement of the mouth relative to Head and of the tail base relative to Pelvis. For a visual hinge check, rotate Jaw about global X from 0 to 30 degrees and inspect the tongue, lower cheek and fixed fangs from both sides.

The spear attack uses the right foot and shoulder forward, with the rear palm sliding along the shaft as reach changes. The film review compares the spear direction to the attack direction at full extension. It checks palm orientation, wrist bend and grip offset, and estimates clearance from animated trunk vertices with a 25 mm shaft radius and a 31 mm front grip radius.

## Spear animation

Open KoboldThrust.blend and play frames 1-99 at 60 fps. The character and spear are keyed from the review attack. Hem03 through Hem96 carry the simulated offsets as shape keys. The game blends adjacent samples against the live IK pose and fades them with attack weight. The hem is a bake for the spear thrust only. Walking, pursuit and retreat use their own samples. Claw strikes retain the skinned garment.

To capture a revised strike, copy Balance/Frames/Thrust.bin to this folder after a successful film review before repeating the two Blender steps. Each sample contains all 62 joints in character space as seven little-endian floats per joint, position xyz and quaternion xyzw.

## Locomotion

Open KoboldGait.blend for the captured 60 fps motion in place. The timeline marks patrol, pursuit and retreat. Generate this file by running ScoutRig.py again with -- --gait after its path.

The -scoutFilm review writes Balance/Frames/Gait.bin. Each frame contains one float for foot phase followed by the joint format of Thrust.bin. Copy it here before regenerating. Check steady stride windows in SimulateHem.py if changing the route. Hem.bin includes 12 samples per gait after 32 strike samples. Unity mixes cycles using foot phase, speed and direction and fades them during attacks. Blender previews use recorded phases with fixed transition intervals.
