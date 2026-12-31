# The King’s Grief · Painted cut

[Narration test](../../../../AssetReview/Moss/KingsGriefNarrated.mp4) · [English captions for the test](KingsGriefNarrated.en.srt) · [Original painted cut](../../../../AssetReview/Moss/KingsGriefPainted.mp4) · [Compare the Blender cut](../../../../AssetReview/Moss/KingsGrief.mp4) · [Original English captions](../KingsGrief.en.srt)

Use the **26-second narrated cut with the whispered ending**. The King is a painted portrait in two sittings. The daughter stays off camera. The original and Blender cuts run for 19 seconds.

The [two spoken calls comparison](../../../../AssetReview/Moss/KingsGriefRecast.mp4) uses the fifth reading by Ffion, trimmed to 15.43–17.79 seconds of the session and saved at original speed in DaughterVoice.wav. Mix.py plays this take 12% faster, softens the brass reflections and places both copies 12.14 seconds apart. Keep the older Daughter.wav for reference.

### Whisper ending selected

[Watch the selected cut](../../../../AssetReview/Moss/KingsGriefWhisper.mp4) · [English captions](KingsGriefWhisper.en.srt)

The first call and narration match the recast. For the second call, DaughterWhisper.wav holds the seventh whispered reading by Ffion, trimmed to 25.54–28.56 seconds of the whisper session. The mix plays it 9% faster and brings it close as the wind dies. The light lingers on the King’s face until “Father?” and reaches black before the cup falls. This is his experience of the memory. Retain the original spoken take for the exact repeats at the throne.

The **26-second narration test** starts at source frame −168. Focus shifts from the wick to the chapel window. At −48 the camera cuts to the toy and takes two extra seconds to rise. From frame 93 the picture timing matches the original. Add 168 frames to the original frame numbers below to locate those shots in the narrated export.

ChapelVoice.wav and AnswerVoice.wav are excerpts from the earlier Keeper of Names narration take A, at 28.09–35.98 and 42.16–46.13 seconds. Narration.py adds the chapel ambience and keeps the wind lower during the King’s answer. Both calls and both cups remain at their original levels.

| Frames at 24 fps | Picture | Sound |
| --- | --- | --- |
| 0–92 | Rise past the little horse to the empty chair. | Her question begins. |
| 93–197 | Push toward the King. The tear catches the light. | “Father?” He draws breath. A cup falls. |
| 198–317 | Pull away. The ribbon stirs. The wicks go out as the sunlight gives way to blue. | The wind rises and dies. |
| 318–427 | The same pose emerges from the dark. He has aged and the pipe has tarnished. | The same question returns. He never draws breath. |
| 428–455 | Black. | The cup rings out again. |

## Editing the shot

Keep the dimensions and transparency of the seven PNGs when replacing art. The camera looks through the blackthorn and candles toward the horse and chair. The chapel is the far plane. The floor has its own perspective. The two portrait paintings include the horn so its contact with the King’s brow stays fixed.

- [Vigil.frag](Vigil.frag) controls staging, motion, lighting and the edit. The origin is the upper left. Screen coordinates use 1920 × 804. Wick positions, shadows and the tear use pixels in the relevant source painting.
- [Lens.frag](Lens.frag) controls halation, grain, vignette and the cut to black.
- [Multiplane.cpp](Multiplane.cpp) composites offscreen on Windows. The master uses seven shutter samples per frame at 2880 × 1206 before reduction to 1920 × 804.

## Rendering

Use Visual Studio 2022 with Desktop development for C++, Windows OpenGL 3.3 compatibility support, FFmpeg and FFprobe on the path. Build.cmd uses the active developer environment or the default Community installation. The shared mix only needs rebuilding if the WAV is absent or the sound has changed. Mix.py requires NumPy and SciPy.

From the project root in PowerShell 7.4 or later

```powershell
if (!(Test-Path Logs/KingsGrief/Vigil.wav)) { python ArtSource/Moss/Vigil/Mix.py }
& ./ArtSource/Moss/Vigil/Painted/Render.cmd
& ./ArtSource/Moss/Vigil/Painted/Render.cmd narrated
python ArtSource/Moss/Vigil/Painted/Recast.py
& ./ArtSource/Moss/Vigil/Painted/Render.cmd whisper
```

For a single frame after compiling

```powershell
Push-Location ArtSource/Moss/Vigil/Painted
& ../../../../Logs/PaintedVigil/Multiplane.exe 1920 106 106 1 | ffmpeg -y -f rawvideo -pix_fmt rgb24 -s 1920x804 -r 24 -i pipe:0 -frames:v 1 ../../../../Logs/PaintedVigil/Check.png
Pop-Location
```

The output goes to AssetReview/Moss. The films are not loaded by Unity. To select a specific Python interpreter for the narration mix, set VIGIL_PYTHON to the executable path before running Render.cmd.
