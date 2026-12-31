# Who Answers for the Dead?

[Watch the film](../../../AssetReview/Moss/Brothers.mp4) · [English SDH](Brothers.en.srt) · [Story, script and shot timings](../../../CUTSCENE_PLAN.md) · [The King’s Grief](../Vigil/Painted/README.md)

**39.5 seconds · 24 fps · 948 frames · 1920 × 804 · stereo 48 kHz.** This standalone cut is for the first binding. Save victory and show the cleansing before playing it. The bell is already in the mix. On return, let the altar candle settle before showing the gem tutorial.

## Picture

The paintings share the Chapel, rose and candlelight of *The King’s Grief*. Keep the hands and faces still. Let the camera reveal the empty place and return to it at the answer. The voice beneath the stone is never seen.

| First frame | Painting | Cue |
| ---: | --- | --- |
| 0 | Rite | Focus through the foreground candles to the living Brothers. |
| 204 | Empty | Look across the pew from the bier. |
| 303 | Reader | The elder asks the question. |
| 384 | Witness | Return to the same pew, now occupied. |
| 477 | Thread | Hold on the name tied to the shroud. |
| 558 | Vigil | Draw the flame toward the cleft. |
| 630 | Heard | The witness takes a breath. |
| 735 | Hush | The elder stops him with a finger to his lips. |
| 864 | Vigil | The flame returns upright. Fade out by frame 947. |

[Scene.frag](Scene.frag) sets the camera paths, planes, lights, dust and candle motion. [Lens.frag](Lens.frag) finishes the image. The foreground candles and [shared renderer](../Vigil/Painted/Multiplane.cpp) come from the King film. The explicit `--plates` list selects this film’s scene and paintings.

## Sound and captions

The storyteller continues the original narration session from *The King’s Grief*. The trimmed performances are Narrator, Reader, Witness and Below. Bell is the opening toll. [Mix.py](Mix.py) places them in the Chapel with the project’s flagstone steps, cloth, wood, air, breath and bedrock. Keep the narrator close and the Brothers in the room. The last warning has space on either side. No score.

The review mix measures −20.6 LUFS integrated and −4.3 dB true peak. [Brothers.en.srt](Brothers.en.srt) is both the source for the optional embedded English track and the sidecar for playback systems that need one. Use one caption source at a time.

## Rebuild

Run [Render.cmd](Render.cmd) on Windows with Visual Studio 2022 C++ tools, OpenGL, FFmpeg and FFprobe on the path, and Python with NumPy and SciPy. Set `VIGIL_PYTHON` to the interpreter path if needed. The script rebuilds the mix and renderer, renders at 2880 × 1206, downsamples to the review size and checks the frame count before copying the film and captions to `AssetReview/Moss`. Intermediate files stay under `Logs/Brothers`. The original King film uses the default renderer settings.
