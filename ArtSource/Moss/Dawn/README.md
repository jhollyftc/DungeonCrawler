# Beyond the Gate of Dawn

[Watch the meadow cut](../../../AssetReview/Moss/BeyondTheGateOfDawn-Meadow.mp4) · [English SDH](BeyondTheGateOfDawn-Meadow.en.srt) · [Original cut for comparison](../../../AssetReview/Moss/BeyondTheGateOfDawn.mp4) · [Campaign placement](../../../CUTSCENE_PLAN.md)

**30 seconds · 24 fps · 720 frames · 1920 × 804 · 48 kHz stereo**

Film five begins on the white of the crossing. The knocks, the joke and the moment when the player can still turn back belong to the playable ending. Tom has the last word. The film has no dialogue, narration or score.

## Picture

| First frame | Action |
| ---: | --- |
| 0 | Daylight catches the rim of the fallen cup. The focus shifts to an empty throne. The listening pipe rises from a socket in the stone dais. |
| 80 | Move close to the eight petals on the bowl. |
| 108 | Match their center to the rose. Sunlight returns to the glass. |
| 167 | Light crosses the same [empty pew](../Brothers/Empty.png) where a Brother once sat for a stranger. |
| 222 | Read both names in the open book. The birds begin before we leave the Chapel. |
| 292 | Tom waits on the hill. Ada comes into view beside him and giggles. |
| 371 | Their hands meet. Tom chuckles as tall grass brushes their clothes. |
| 418 | Their laughter carries across the cut and fades into the valley. Hold on the empty path. |
| 552 | Look back. The last shadow dissolves across the sunlit paving. |
| 636 | The door remains open. Let the sound outlast the picture. |

[Scene.frag](Scene.frag) stages the paintings with layered focus, light and moving grass. The two separate poses of the children carry the movement through the cuts. [Lens.frag](Lens.frag) handles the opening white, bloom, grain and fade.

## Sound and rebuild

[Mix.py](Mix.py) uses the Chapel [bell](../Brothers/Bell.wav), the throne room and wind from the game, and the birdsong from the original story film in Daybreak.wav.

Run [Meadow.cmd](Meadow.cmd) to build the alternate mix. It copies the picture from the original cut, building that cut first if needed. [Meadow.py](Meadow.py) replaces the footsteps with brushes of [grass](Grass.wav) and laughter trimmed from Ada’s two Dawn takes and Tom’s Ending and EndingLaugh takes. The last echo fades before the return to the gate. The meadow cut measures −23.8 LUFS integrated with a true peak of −4.5 dBTP and has eight optional caption cues.

To rebuild the picture and original footstep mix, run [Render.cmd](Render.cmd) on Windows with Visual Studio 2022 C++ tools, OpenGL, FFmpeg, FFprobe and Python with NumPy and SciPy. Set `VIGIL_PYTHON` to the interpreter if needed. The shared [renderer](../Vigil/Painted/Multiplane.cpp) works at 2880 × 1206 with five shutter samples. Both scripts check the frame count before placing the film and captions in `AssetReview/Moss`. Intermediates stay in `Logs/Dawn`.
