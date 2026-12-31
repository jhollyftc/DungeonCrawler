# The Reversed Rite

[Watch the film](../../../AssetReview/Moss/ReversedRite.mp4) · [English SDH](ReversedRite.en.srt) · [Campaign placement](../../../CUTSCENE_PLAN.md)

**41.5 seconds · 24 fps · 996 frames · 1920 × 804 · stereo 48 kHz.** Standalone film for Depth 12. After the Moon guardian, give the player time to discover the pipes under the altar. Let them examine the royal order. Start on the wax seal and return at the iron fittings. The court’s instructions are already in the film.

## Picture

The funeral painting from [Who Answers for the Dead?](../Brothers/README.md) establishes the position of the rose window. Keep it aligned through both changes at the lectern. The candles in the foreground come from [The King’s Grief](../Vigil/Painted/README.md). The original Mouth and Forge studies are unused in this cut.

| Frame | Image | Cue |
| ---: | --- | --- |
| 0 | Edict | Raking light passes over the crown in the wax. |
| 93 | Rite | Return to the three Brothers. A draught bends the flame. |
| 132–184 | Rite → Vacant → Living | As the candle dies, the shroud and the Brothers fall into shadow. Hold on the empty altar before revealing Martha and the guards. |
| 212 | Sluice | The glove, cuff and lever pull together. The loose robe trails the wrist and settles behind the pipe. Keep the window and valve housing fixed. |
| 273 | Roll | Read Martha Bell’s name on the bread list. |
| 329 | Living | Draw close to her on “The living must now answer for themselves.” |
| 418 | Call | The guard calls her full name. |
| 460 | Bell | Her breath passes into the trumpet. Focus follows it. |
| 537 | Roll | Her answer comes back. Ink cuts through the same name. |
| 597 | Eaves | The King leans in. Warm light returns to his face. |
| 774 | Conduit | Follow the pipes back to the Chapel. |
| 819 | Tapers | A draught blows out three candles from right to left. Each wick smoulders briefly. |
| 878 | Vacant | Return to the same empty book stand. |
| 893–942 | Vacant → Remains | The bell tolls in the pause after “dead”. The Brothers return to their posts. |

[Scene.frag](Scene.frag) controls the cut times, dissolves, valve movement, breath, ink, flame, smoke, camera and lighting. [Lens.frag](Lens.frag) handles the optical finish and fade.

## Sound and continuity

[Mix.py](Mix.py) uses the five edited voice tracks here. The narrator continues the Brothers recording session. [Return.wav](Return.wav) carries the two closing sentences about how the corruption reached the Brothers. The decree, guard and Martha have distinct voices. The pipe repeats Martha’s actual intake of breath and reply. The King hears the final word from the original [daughter whisper](../Vigil/Painted/DaughterWhisper.wav) at its established speed. The bell comes from the [first funeral](../Brothers/Bell.wav). The room, iron, paper and wind use game recordings. Three short gusts pan across the altar with the flames. There is no score.

The review MP4 measures −19.4 LUFS integrated and −4.4 dB true peak. Choose the embedded English track or the sidecar. Both use the same 16 cues.

## Rebuild

Run [Render.cmd](Render.cmd) on Windows with the Visual Studio 2022 C++ tools, an OpenGL driver, FFmpeg and FFprobe, and Python with NumPy and SciPy. Set `VIGIL_PYTHON` to the interpreter path if needed. The film uses the shared [renderer](../Vigil/Painted/Multiplane.cpp) in custom plate mode. It renders at 2880 × 1206 with five shutter samples and downsamples to 1920 × 804. After checking the frame count it copies the film and captions to `AssetReview/Moss`. Intermediate files stay under `Logs/ReversedRite`.
