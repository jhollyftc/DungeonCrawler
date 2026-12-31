# Wet Ink

[Watch the locked in-game review](../../../AssetReview/Moss/WetInkHybrid.mp4) · [Story and staging](../../../PHASE_10_MEMORIES.md#10a4--wet-ink)

In the development build choose **Play → Test Memories → Wet Ink → Enter Memory**. Approach the register and use **E** on Ada’s ink stain. After Rusk’s order, look around the office and return to the page. **E** records the death. Both actions wait for the player. The short pauses in the review are for the recording only. **Esc** leaves the rehearsal without changing campaign progress.

For the full route choose **Play → Test Memories → Wet Ink → Face Warden Rusk**. For a visit after the fight choose **Walk to the Office**. Pull the lever on the right. The portcullis seals the chamber behind you. If you chose the fight, claim the keys from Rusk’s belt. Taking his greatsword is optional. At the oak door marked Office of the Keeper, use **E** at the lock above the ring handle. Push the door open, then use **E** at the desk to search for Ada Moss. The portcullis rises when the memory is complete. Finish the memory, walk around the desk, cross the guard passage and look down to the left of Matthias in Cell XVII. **E** slides the cup. This visit never saves. Use **Esc → Main Menu** outside the memory to leave.

## Two visits to the desk

The player first sees Matthias Grey listed as dead. The live office keeps its dungeon lighting until the player examines Ada’s stain. Ink spreads for four seconds. Give the player 3.6 seconds to read *In custody* and see Matthias in Cell XVII before the film begins. During the 40-second inquiry the painting of the page becomes the surface of the physical book. When control returns, let the room breathe for as long as the player hesitates. The quill crosses out *In custody* and writes *Dead*. Hold on the entry, then return to the corridor for Rusk’s next order. After the candle goes out, fade up on the same handwritten verdict. Let the ink withdraw from the room into the stain, revealing the abandoned cell and the old register. In the dungeon, pull back from the page to the player’s original view. Keep the clerk anonymous in the captions and the player’s hands out of sight.

The live office and the flashback share `RegisterOffice.cs` and `RegisterOffice.Details.cs`. The present register and loose sheets in `Office.shader` sample the same `Memories/Ink/Roll` painting as the flashback. Live type preserves the current entries. Rebuild the office furnishings with `MemorySetBuilder.Office`. The hallway tiles, candles, oak door and prison gates use the original dungeon meshes and materials. The two Tripo plaques are prepared by `../Tripo/PrisonSigns.py`. The inset Roman numerals use non-emissive paint. The gallery grille has a raised crossbar to keep the seated prisoner visible from the desk. `../Matthias.py` fits the living prisoner to the flagstones and models his wrist chain. Both periods use the same reference point for the anchor. `RegisterOffice.Court.cs` builds the chamber and places present-day webs. `RegisterOffice.Binding.cs` builds the layered book edges. Shared walls use opposing stone faces. Keep the camera and handwriting offsets relative to the same page when moving the desk. If the floor mesh changes, check the heights of the fallen bust and pages against the new stone. The present-day room, remains and cup are placed by `OfficePort.cs` and `AnsweringKnock.Office.cs`.

The [runtime](../../../Assets/Scripts/Campaign/) splits the desk and register, painted shots and handwriting across `WetInk.cs`, `WetInk.Painted.cs` and `WetInk.Verdict.cs`. The eight original paintings, three shaders and three stereo mixes live in [Memories/Ink](../../../Assets/Resources/Memories/Ink/). The earlier film and three-action rehearsal remain available for comparison.

## Voices and sound

- `Clerk.wav` is the 48 kHz transfer of `Take1_Still Alive_01.mp3` at the original pitch. Keep the hesitation after “He’s.” See the [Elias voice notes](../EliasVenn_ElevenLabs.txt).
- `Narrator.wav` continues the storyteller from *My Little Brother*. Rusk and Matthias use their existing recordings. Preserve the prisoner’s breath for the later recognition scene.
- Run `python ArtSource/Moss/Ink/Mix.py` from the project root with NumPy and SciPy installed. This rebuilds `Inquiry.wav`, the looping `Wait.wav` and `Summons.wav` at 48 kHz. Check the caption cues in `WetInk.Painted.cs` if a performance changes length.

## Capture a review

Run Unity with graphics enabled and these arguments, substituting absolute paths for the project and log.

```text
-batchmode -projectPath "<project>" -executeMethod DepthReviewBuild.Run -depthReview -storyReview -memoryReview -inkCapture -logFile "<log>"
```

After the log reports `9A review exit 0`, run `ArtSource\Moss\Ink\Review.cmd` with FFmpeg on the path. It encodes the frames and stereo audio from `Logs/InkFilm/Capture` to `AssetReview/Moss/WetInkOfficeReview.mp4`. Keep `WetInkHybrid.mp4` locked. The review runs at 1920 × 1080 and 30 fps. The review includes in-game captions and adds 4 dB to the recording only.
