# My Little Brother

**Complete · [Approved master](MyLittleBrother-Elias.mp4) · [English SDH](MyLittleBrother-Elias.en.srt)** · [Campaign placement](../../../CUTSCENE_PLAN.md) · [Office dialogue](../../../LOST_SOULS_AND_MEMORIES.md)

The approved cut uses Elias Venn’s new voice and Eleanor’s two-part question. She says “Then tell me.” Elias looks down. As she asks “What happened to those children?” the picture returns to Thomas and Ada’s names and ages. This master stays in Git LFS alongside its captions. Rebuilds write a separate review copy.

**86 seconds · 24 fps · 2,064 frames · 1920 × 804 · stereo 48 kHz.** Standalone painted cinematic for Depths 15–16. Start on the player turning the register page. Return control before Rusk answers. Keep the second promise playable.

## Picture

The opening links the names, the signature and the brother Eleanor raised. The Chapel is where she prepares the dead. The office is where she reads the register in this film. Keep the leaded window, the iron-bound door and the books in the reverse angles. Use Reading and Held for the two desk compositions. Vestry and Office are earlier studies.

| First frame | Beat | Direction |
| ---: | --- | --- |
| 0 | Burial register | Let the leaf clear both names and ages. |
| 116 | Eleanor reads | Shift focus from the open book to her face. |
| 220 | E. Venn | Catch candlelight on the wax. |
| 293 | Her little brother | Pull back from Elias to reveal her across the desk. |
| 514 | The questions | Elias looks down at the book when he claims he only keeps records. |
| 777 | Then tell me | Hold on Eleanor for the short demand. |
| 816 | Silence | Give Elias time to look down. Let the question begin over his silence. |
| 861 | Those children | Return to the names and ages. The paper hits the desk after the question. |
| 952 | The question she knows the answer to | Return to her face after he whispers her name. |
| 1232 | Leaving | Move the veil behind the iron straps. Keep the flagstones in the empty passage still. |
| 1285 | The empty doorway | The draught catches the desk candle. |
| 1340 | The service stair | Follow the older prisoner by her brown hood. |
| 1482 | Outside | Show that she got through before the guards take Eleanor. |
| 1551 | The arrest | Cut off the light as the gate falls. |
| 1637 | Looking for her | The narrator echoes Eleanor’s last words. |
| 1756 | Warden Rusk | Hold on Rusk as Elias says his name. |
| 1802 | Silver | The loose coin tips, turns and comes to rest on the wood. |
| 1863 | The request | Neither man touches the money. Wait for the bell. |

[Scene.frag](Scene.frag) controls timing, framing, selective focus, window light, motes and fire. The doorway uses Leave and Passage as separate layers. The coin uses the face and rim in Coins on a rotating cylinder over Table. [Lens.frag](Lens.frag) handles bloom, grain and the fade over the purse.

## Sound

[Elias Venn’s casting and take notes](../EliasVenn_ElevenLabs.txt) cover the five recordings in EliasVenn. Keep his natural pitch. Take 02 opens with a hushed warning. The first sentence of defensive take 01 and the second sentence of take 02 sit on either side of Eleanor naming the children’s ages.

Eleanor.wav supplies “Then tell me.” Leave space for him to answer before [Children.wav](Children.wav) brings her back in with “What happened to those children?” Let the paper rustle in the silence before she asks about his childhood. Keep the last breath with “Please” after the silver lands.

[Mix.py](Mix.py) combines the voices with Silver, the [funeral bell](../Brothers/Bell.wav) and game recordings of cloth, footsteps, iron, paper and air. The desk, corridor and Warden’s chamber have different reflections. There is no score. The MP4 measures −18.7 LUFS integrated and −4.2 dB true peak. Its optional English track and separate caption file contain the same 34 cues.

## Rebuild

Run [Render.cmd](Render.cmd) on Windows with Visual Studio 2022 C++ tools, an OpenGL driver with at least 21 fragment texture units, FFmpeg and FFprobe, and Python with NumPy and SciPy. Set `VIGIL_PYTHON` to the interpreter if needed. The command selects the revised mix with `--elias`. Without that flag, Mix.py produces audio for the [original 84.5-second cut](../../../AssetReview/Moss/MyLittleBrother.mp4). The shared [renderer](../Vigil/Painted/Multiplane.cpp) renders at 2880 × 1206 with five shutter samples. The command checks the final frame count before copying the film and captions into `AssetReview/Moss`. Intermediates stay under `Logs/MyLittleBrother`.
