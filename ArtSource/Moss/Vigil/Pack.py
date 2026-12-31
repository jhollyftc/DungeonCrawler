"""Prepare the editable movie scene with the mixed audio embedded. Run in Blender."""
from pathlib import Path
import bpy as b

root=Path.cwd()
s=b.context.scene
target=root/'ArtSource/Moss/KingsGrief.blend'
assert Path(b.data.filepath).resolve()==target.resolve() and s.camera.name=='A fixed witness'
b.context.preferences.filepaths.save_version=0
ed=s.sequence_editor or s.sequence_editor_create()
mix='Chapel | 19s stereo print'
old=ed.strips.get(mix)
if old:ed.strips.remove(old)
snd=ed.strips.new_sound(mix,str(root/'Logs/KingsGrief/Vigil.wav'),channel=1,frame_start=1)
snd.show_waveform=True
s.sync_mode='AUDIO_SYNC'
s.render.use_sequencer=False
s.frame_set(1)
for screen in b.data.screens:
    for area in screen.areas:
        if area.type!='VIEW_3D':continue
        v=area.spaces.active
        v.clip_start=.001
        v.overlay.show_overlays=False
        v.shading.type='SOLID'
        v.shading.color_type='MATERIAL'
        v.shading.show_cavity=True
        if screen.name=='Layout':
            v.region_3d.view_perspective='CAMERA'
            v.region_3d.view_camera_zoom=12
for a in b.data.materials:
    if not a.node_tree:continue
    for n in a.node_tree.nodes:
        if n.type=='BSDF_PRINCIPLED':
            a.diffuse_color=n.inputs['Base Color'].default_value
        if n.type=='EMISSION':
            a.diffuse_color=n.inputs['Color'].default_value
note=b.data.texts.get('The King’s Grief') or b.data.texts.new('The King’s Grief')
note.clear()
note.write("""FORGOTTEN    /    The Keeper of Names
The King's Grief    •    Chapel of the Unnamed    •    19s at 24 fps

The camera stays still throughout. Preview from frame 1 with sound.
The gold rim is polished by use. Watch it against the barrel of the pipe.
Each change of candle leaves the wax from the previous one in the saucer.
The two calls are one recording. The king only draws breath the first time.

Collections 01 and 02 contain the chased metalwork. 03 and 03b hold the
melt cycles and drying flowers. 04 and 05 hold the chapel, lights and focus.
Use Cycles to see the polished metal and the wear. The solid viewport uses
simple material colors. The printed version adds bloom, dust, vignette,
a short fade in and a cut to black. Review the MP4 for the final timing.
Keep hand edits in a copy. Rebuilding from KingsGrief.py replaces this file.
""")
b.ops.file.pack_all()
assert snd.sound.packed_file and snd.frame_final_duration==456
print('Packed audio:',snd.sound.packed_file.size,'bytes',snd.frame_final_duration,'frames')
b.ops.wm.save_as_mainfile(filepath=str(target))

