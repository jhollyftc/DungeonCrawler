# Forgotten · Story continuity review

Full spoilers. Read alongside the [story](LOST_SOULS_AND_MEMORIES.md), [film plan](CUTSCENE_PLAN.md), [memory plan](PHASE_10_MEMORIES.md) and [placement rules](STORY_PROGRESSION_PROPOSAL.md). This is a design and script review of the solo route. The live campaign stops at 3. Later encounters are rehearsals or plans. No full campaign playthrough is implied.

## What is settled

The first funeral belongs to the opening bell, before the Brothers fight. The Princess’s Playroom at 10 gives the daughter’s request its living meaning. The royal order and *The Reversed Rite* go to the private oratory at 11. The chambers beneath the Chapel at 12 show consequences. Keep the approved films. The three standalone entrances now use the horse, order and roll.

Approved direction. The first arrival belongs to the solo campaign. Later changes are in rehearsal, with full route and save tests outstanding beyond Depth 3. The biggest opportunities are to **save Eleanor’s family revelation**, **make the signature the first name reveal**, and **separate Elias’s death from his awakening**.

## What the player should gain, in order

| Where | New understanding or action | What to avoid |
| --- | --- | --- |
| Opening, Lower Cells | Two knocks wake me. The finger opens the lock. Tom is looking for Ada. | No source caption for the knocks, identifying property on the body or recognizable royal voice. Keep Tom’s calls spatially separate from the waking sound. |
| First Chapel | The Brothers took a stranger’s place when no family came. What calls from below is dangerous. Fighting them earns a home. | One bell, one funeral. The film ends unanswered. Let a familiar fragment come back from below only in the present. No further explanation after cleansing. |
| 2 · Gaolers’ Walk | I can reassure Tom by answering three times. | A player who already heard the lesson gets the marks and action. A player who missed it gets the lesson here. No repeated introduction. |
| 3 · High Gallery | Rusk orders a living prisoner marked dead. The children are next. I can put water within Matthias’s reach. | The transfer slips explain separation, the register exposes the lie, the cup lets me act. Let each do one job. Keep the signature hidden. |
| 4–6 · A Second Place | The lie costs food. Ada waits through nine and still gives Tom another chance. | The list, bowls and counting form one encounter. Do not trigger the standalone Ada preview too. Show the fallback list only if the first was missed. |
| 7–9 · The Stolen Voices | I recognize Matthias’s breath. I can close a pipe. | Keep later pipes sparse. Give each a quiet interval. Protect Tom, Ada and memory dialogue from overlap. A skipped pipe costs no essential knowledge. |
| 10 · The Princess’s Playroom | I hear a child bargaining for bedtime, then understand why her father would answer after her death. | Never insert the old funeral or an extra chair playback. Let the player explore between the living line and film. The rocking stops without a final voice. |
| 11 · Private oratory | The court made prisoners answer for themselves to keep the King listening. Martha Bell demonstrates the price. | The funeral image briefly changes into the forced rite. No second performance of the original question. The order stays readable. No repeated voice-over. |
| 12 · Black Sanctum | The pipe network reaches actual cells. Eleanor tries to restore a name that the prison erased. | Keep this short and playable after the Moon guardian. No film, rereading of the decree or second account of the children’s rations. |
| 13–14 · The First Promise | I use Tom’s game to deceive Ada. I sign as Elias Venn. | No early name in dialogue labels, menu, prompt, quill, narration or journal. End on footsteps after her unanswered question. |
| 15–16 · My Little Brother | The woman who protects names raised me. She resisted, got people out and was captured. I begged Rusk for her. | Turn the page directly into the approved film. Keep the stair available afterward. Never play the old confrontation as well. |
| 17 · The Second Promise | Inside the door I accept the same lie I sold Ada. | Preserve mirrored lines and footsteps. Change the viewpoint, speed of the answer and who leaves. No subsequent summary of the parallel. |
| 18 · The Lowest Cell | The corpse was mine. I took the very finger that signed those orders. | Give the player the first look. Avoid another movable cup or a recap of Rusk’s trick. |
| 19 · Someone on the Other Side | Ada recognized the man who betrayed her and offered him company. | Hear his cry from her side. She chooses the knocks herself. End on the pair. No replay of the escape or explanation of forgiveness. |
| 20 · The Last Audience | The King is a captive body. I can end the repetition for everyone. | The borrowed question is now evidence of a loop. Keep the 60-second repeat optional. Cut Elias’s stolen answer off mid-word. End stolen speech in the live world. |
| Gate of Dawn and meadow | The children can answer each other. I decide when to leave. | State the cost before crossing. Keep their spoken joke at the threshold, then let grass, laughter and silence carry the film. Do not give them a second reunion or ask the player to knock. |

## Highest priority changes before more production

### 1. Give Eleanor one introduction and one revelation

The [Chapel rehearsal](Assets/Scripts/Campaign/MemorySession.Chapel.cs) previously said she raised the clerk. The [approved film](ArtSource/Moss/MyLittleBrother/MyLittleBrother-Elias.en.srt) explains the same fact in its first seconds. The early note also makes the signature easier to guess. Keep the film intact. At 12 use her one line, “Everyone deserves a name.” Give her a practical reason to look for the clerk. A possible note reads **“Cell XVII. No name entered. Where can I find the clerk who signed this? — Eleanor”**. Restore Matthias’s name using evidence present here even if the player never touched his cup. At 15 the player learns what it cost her to go looking. This narrows the previously planned early family disclosure and needs approval.

The surviving [promise rehearsal](Assets/Scripts/Campaign/MemorySession.Promises.cs) also stages the confrontation before turning the page, including the discarded line about what happens to them. Replace this section when connecting the film. Keep only the page interaction and quiet return. The old staging and film are alternatives.

### 2. Protect the moment the player becomes Elias

The first promise currently passes “Elias” to Say before the player signs. [Say](Assets/Scripts/Campaign/MemorySession.cs) prints the speaker’s name. Use **Clerk** until the signature finishes, then **Elias**. Review localized subtitles and journal unlocks as well. Recognizing the actor from *Wet Ink* is a fair suspicion. Reading his name in advance removes the discovery.

Give Tom’s transfer an author. The story says Elias separated the children, but the current evidence proves only that the guards moved Tom. Let the signed order at 14 share a distinctive correction or transfer reference with the slips at 3. A second, small line on the form can credit the separation to that office. No second scene of Tom being processed.

### 3. Make the opening and the final two memories fit together

The opening is in the Lower Cells. At 18 the **trigger** is in the Inverted Bastion. The **memory** must return to the original cell. Match the lock, wall damage, seated pose and hand, including in a generated dungeon. Establish where the conduit runs. At 19 the player is hearing across a reopened channel, which does not require Ada to have been imprisoned in the Bastion.

Elias dies before the tremor. His shade is crying years later. At 18 use the final breath and a clear passage of time, then reveal the body from the awakened viewpoint. At 19 let the tremor open the conduit before the cry. Reuse a brief audible detail of the cry and Ada’s recognition of his questioning voice. Reserve the exact two waking knocks for her choice. No second death speech. A live cry can falter or respond. A recorded call repeats precisely. That distinction matters here.

### 4. Keep one physical history for the Chapel and the pipes

Show the crest at a passage off the Forsaken Abbey leading to the old family wing. Depth 13 can still reveal the scale of the royal court. At 10 show the child in her portrait only. Carry the toy’s recognizable repair or ribbon into the chair shot. Let the film’s rose and narration establish the change of place and time. Do not imply she died in the playroom.

The court’s reversal follows the first call. The daughter’s voice therefore cannot depend on a prisoner already having paid for it. The fissure could already carry voices of the dead. The court bought **more time**. Leave the origin of the first call mysterious. Keep the living bedtime exchange free of the pipe effect. Reserve the exact recorded pipe take for the throne. Never give the Listener invented dialogue, including the fourth voice after the funeral. A distorted return of a word already heard will do.

At 11 and 12 distinguish the private oratory, its buried workings and the safe Chapel hub. Give the lower mechanism the same rose-shaped conduit pattern under the Moon light. A plan or cutaway on the stone can connect these locations without rebuilding the hub at depth. The film’s skeletal Brothers returning to their posts explains the first fight. Do not wake them again in gameplay.

### 5. Deliver the ending once

The [Dawn rehearsal](Assets/Scripts/Campaign/MemorySession.Dawn.cs) still plays two sets of boot steps before the crossing. The meadow film supplies another departure through grass. Keep the joke, a short retreat into silence and the player’s unhurried choice. Let the film own the full walk away. On stepping back from the threshold or reloading, do not restart the whole exchange. Keep the light safe until the player steps through.

After victory, disable random stolen pipe speech. Keep historical recordings available through explicit replay. Ensure the siblings’ live voices are clearly in conversation with one another, away from any pipe. Leave their final joke out of all earlier echoes. The same distinction explains why freeing the dead does not mean the children have already vanished.

## Other overlaps and logic checks

- **Tovin and Ada.** The optional bowl task currently appears just before the two bowls in the Provisioner’s Hall. Move Tovin later within the catacombs, or show a potter’s mark on a repaired vessel and evidence someone secretly fed a prisoner. Keep the discovery of lost rations with Ada.
- **Three cups.** Matthias asks and the player can help. Elias reaches and cannot. The King drops a ceremonial cup that repeats with the voice. Keep the first two visually related, the royal cup unmistakably ornate, and the final fallen cup still. The court rehearsal uses a footed ceremonial goblet.
- **Martha, Ada and Elias.** Martha teaches the rule once. Ada reveals who exploited it. Elias reveals why the trick works even on its author. Preserve all three. Show the same open pipe, full name and self-acknowledgement each time. Ordinary conversation and knocking remain safe.
- **Eleanor’s voice.** The film ends with arrest and the plea. At 17 the repeated breath proves a borrowed voice. Resist a separate flashback of her capture. Give Rusk’s pipe the same flower and opening sound as Martha’s. Record Eleanor’s call once and reuse the recording. The rehearsal currently uses an inhale with captions.
- **Chronology.** A false death entry precedes the children’s summons. Keep their present-day status obscured where appropriate and distinguish transfer slips, removal of rations and later burial entries. A burial entry without a delivered body is precisely what alarms Eleanor. She rescued some prisoners, never the Moss children.
- **Guard and escape.** The optional guard can demonstrate someone holding a passage open. Save the identity of the organizer and her arrest for Eleanor’s film. Orra’s repair remains independent. Neither quest should be needed to understand the escape.
- **Silence between scenes.** Depths 10 and 11 now have adjacent films. Place ordinary traversal between the chair and order. Make 12 a short physical discovery. Give the player a stretch of control between the signature, Eleanor’s page and Rusk’s door. Avoid automatic film starts on arrival.
- **Seals and saves.** The generic rule that victory opens every descent conflicts with the live Rusk exception. Award his seal immediately. Keep the office visit required, protect the key and unlock state, and let the completed desk reopen the portcullis. No optional story should gate a seal. Keep Tree at 9, Moon at 12, Flame at 18 and Sun at 20. Install the four smaller seals before Sun. Never add another for the Brothers.

## Test the shortest route as well as the complete one

These are proposed acceptance tests, not playtest results.

1. Rush to the Chapel without stopping at Tom. His introduction must finish before the bell. Skip the film. A readable funeral inscription and the empty family pew should explain who spoke for strangers. Die during the fight. Retry without replaying the bell, spiders or film. Confirm binding cannot spawn the Brothers again.
2. Ignore optional souls, reject the promise to Tom and never open the journal. Still learn two and three, see the transfer, find the desk and understand the false death. Leave Cell XVII untouched. The later roll must supply Matthias’s name independently.
3. Miss the Provisioner’s Hall. By 6 show the struck names once on a delivery list. If the player saw the full memory, keep any later paperwork quiet. Ignore every optional pipe. The royal order and Martha’s returned breath must still explain the rite.
4. Skip the films individually. At 10 leave a dated memorial beside the chair and evidence the King returned to listen. At 11 keep the decree beside the pipe. At 12 let the player match a cell to a missing name. At 16 leave Eleanor’s page, the escape record and evidence of the plea. Make evidence available without forcing a recap on viewers who watched.
5. Play with captions only. Check the first visible use of Elias’s name, the direction of the two promises, the repeated breaths, the difference between the dying man and the crying shade, and who gives each set of knocks. Verify the player never needs to see their own hands.
6. Reach the throne immediately, then on another run wait a full minute. Both routes should reveal what animates the King. Side pipes are optional combat aids, although the rehearsal requires both. Return through an uncleared pipe location after victory and listen for silence.
7. Open the gate, back away, save and return. Check that the warning survives, the joke plays once, and only the deliberate crossing completes the campaign. Skip the ending after crossing and verify completion and replay access.

**Blind-playtest questions.** Who answered at the funeral? Why did the King say yes? What happened to a prisoner’s bread? When did you know who you were? Why did Elias answer Rusk? Whose finger did you use to open the lock? Who woke you, and why? Who answered Ada at dawn? If a player can answer those without a journal, leave the Listener’s motives and the question of forgiveness open.
