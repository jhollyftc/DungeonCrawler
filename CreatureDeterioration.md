# Forgotten — creature deterioration

This is the implementation and review log. Preserve existing combat timing, equipment, loot, elemental identities, death sequences and the harmless wildlife. Read condition through the creature itself. Health bands begin at 80%, 60%, 40% and 20% remaining. Use continuous blends across them. Active elemental statuses own their timers. Wounds persist on a surviving creature, and a fresh life starts clean.

## Work order and acceptance checks

1. Shared injury state and attached wounds. Test directional placement, recovery, blocked hits, death and bounded cost.
2. Goblins and kobolds. Check face, guarded posture, injured side, ears and tail while retaining dodge, flight and attack cues.
3. Ogres and cavern trolls. Check breathing, weary recovery and desperate aggression. Protect foot plants and the two-handed rock grip.
4. Skeletons. Check fractures, progressive loss of bone and armor, shield wear from actual blocks, and necromancer instability. Verify death and resurrection.
5. Slimes. Check volume, leaking trail, loot readability and elemental variants. Preserve the final puddle.
6. Stone spiders, large rats and stone toads. Check damaged gait, shell or coat, and avoidance of broken ambush, web, water or ragdoll poses. Leave small wildlife harmless.
7. Mimics and vines. Check damaged exterior, tongue, droop and withering. Preserve disguise, loot and severing.
8. Fire, frost, shock and poison. Check surface history alongside active effects and resistances.
9. Location-based injuries. Check head, arms, torso, legs and tail where present. Bound penalties to keep combat viable.
10. Sound, balance, co-op and performance. Check one-shot timing, shared state, offscreen work, repeated damage and Play Mode captures.

## Review record

Record verification and limitations here as each pass lands. Visual tests are staged unless otherwise noted. Keep gameplay changes independent of camera visibility.

### First implementation pass

- **1–3** Reused Health, wound sampling, locomotion and pose drivers. Limit fresh contacts to three bone attachments, use health for the overall pose and reserve shield wear for resolved blocks. Review in motion for conflicting animations.
- **4** Inspected skeletal mesh connectivity in Unity. The original pair each have two separate shoulder blades. The armored and shrine models are welded together, so eject smaller exterior fragments over a recessed surface. A whole missing plate would expose an empty mesh.
- **5–7** Added volume loss, gait and pose changes, a loose hinge and dying vines. Protect the swallowed item, scripted attacks, death and ambient animals. Check against the real materials and animations in Play Mode.
- **8–10** Carry the damaging element and the victim-relative location into the injury history. Use host-resolved outcomes and keep effects independent of the authority to deal damage. Validate the wire changes and measure costs before signing off.

### Review after the first three Play Mode passes

1. Ran seeded DungeonProc, with 23% blows to 77%, 54%, 31% and 8% remaining health. Inspected the same 13 variants before and after. Full healing cleared the region mask on all 13. Earlier timing readings were invalid because the renderer visibility timer was still running. Repeated with visible renderers and the timer cleared.
2. Goblin and kobold hits read well at short range. The face driver had a binary wounded threshold despite a continuous tooltip. Changed it to blend. Toned down the most saturated red patches.
3. Checked the ogre and troll bends, shoulder protection and stagger in the hall. Keep attack and recoil blends dominant so the injury pose does not pull the hands off the boulder. Critical troll pressure increases by up to 18 percentage points before leg penalties.
4. Confirmed both shoulder stages on all four skeleton bodies. Both original skeletons also retained the second-stage mesh when selecting the separated death skin. A necromancer summons a fresh prefab. Four projectile blocks broke the armed skeleton shield. The fifth shot reached the body. Region bits stayed clear until that fifth shot.
5. Slime compression was legible. Original droplets disappeared almost immediately on contact, so trails now settle for 2.35–3.95 seconds in the fixed particle pool. Death hands control back to the puddle.
6. First stone toad pass was barely distinguishable. Enlarged local shell contacts, added an ink seam and worn mineral edge. Rechecked the toad, spider and rat at low health. Preserve the working limbs and the front spider threat pose.
7. Excluded mimic mouth surfaces from the wood shader. At critical health six side teeth were gone, leaving 19,800 indices and intact saliva anchors. Cut a three-strand barrier to two, checked the surviving canes and the hanging stump after seven seconds.
8. Compared fire, frost, storm and poison on the same goblin. Reduced smooth circular patches. Thorn immobilization does not leave a poison stain. Active durations and actual elemental damage still belong to CreatureElements.
9. Applied all seven local zones to one kobold. Mask 127, minimum ordinary speed multiplier 0.85 and maximum combined recovery multiplier 1.19. Only creatures with the relevant attack or movement driver use these modifiers.
10. First isolated Windows host/guest probe saw the same burn on both sides but missed guest strikes and pickup. Repeated with simulated delay, both players reported 64 HP and left leg only. Initial cold skeleton split measured 13.09 ms vs 0.73 ms when cached. Move preparation out of the hit path and test again.

### Corrections and verification

- **Visual checks**. The second set of close-ups exposed a straight texture seam through the toad's face. Projected the fractures relative to its moving shell. Reduced the brightest fracture edges on bone. The scar remains visible when the actual frost coating expires. The measured frost speed multiplier changed from 0.46 back to 1.00. A physical Rimefang pickup became usable next to the ice puddle and remained usable after its host was destroyed. A first attempt to inspect the drop queried the already destroyed slime. The corrected check follows the pickup itself.
- **Defense and sound**. A clean parry left health, block count and injury regions unchanged. A goblin shield absorbed three blocks before coming off, an armed skeleton shield four. The following projectile landed on the body in both cases. Audited existing audio sources for BoneStir, Carapace, ToadGulp, ChestSplinter and ChestStretch in Play Mode. Reused the project's creature voices, pool and nearby sound limits. No new recordings or full mix listening session.
- **Network**. Protocol 7044 sends the resolved defense, contact relative to the victim, pulse flag, health ceiling and host frame with the hit. Ignore stale health snapshots and register recent spawns before handling events. Local smoke test now waits for the host's burn before guest attacks. Verified both ends at 97 HP with zero wound regions after the pulse, then 64 HP with left leg only after guest melee, projectile and melee. The guest pickup, revival and floor change also completed. This is a localhost check of the health/event path with a stationary test target. Fragment trajectories remain local. Both peers need matching builds.
- **Performance**. Moved one-time mesh preparation to population, then reused scratch buffers for skin samples and dental indices. First skeleton break in the last pass cost 4.80 ms in the Editor, later breaks 0.62–1.39 ms. The first goblin hit, including the entire damage path, still took 8.10 ms and showed about 0.3 MB heap growth. Repeating the visible wear update 500 times per creature took 0.22–1.02 ms per batch. These are synchronous Editor samples, not frame times or GPU measurements.
- **Measurement correction**. Discarded the original per-thread byte counter because a 20 KB positive control also returned zero. Unity's managed heap readout detected the control, as well as roughly 0.94–1.26 MB on each old skeleton break. It showed no measurable growth on the final repeat loops, breaks or fang loss. Small allocations below the counter's resolution and native mesh memory are still possible.

Final Windows development build verified on localhost with the delay simulator. Host and guest agreed on burn, left-leg damage, pickup ownership and revival. Both advanced to the next floor. The guest reported 82 matched mobile actors across the two floors and zero misses. The last Play Mode run finished all 13 staged variants. Logs are in `AssetReview/Wear/Verified.log`, `FinalHost.log` and `FinalGuest.log`.

### Scope and follow-up

All ten phases have an implementation pass. Health stages and equipment durability are independent. A full heal clears body injury and restores affected meshes. A lost shield stays lost. Living creatures keep their functional limbs. Only the two original skeleton meshes shed complete shoulder blades. Armored and shrine variants use recessed chips. This depends on the current meshes and must be checked again if they are replaced. Vine cuts remain decisive and cumulative wear belongs to the remaining plant. The existing Hollow Shade treatment is unchanged.

The strongest changes in motion are the large creatures' posture, the collapsing gel and the moment a shield gives way. Individual shoulder chips, lost side teeth and the rat's guarded gait are easier to miss in deep shadow. Evaluate shield lifetime, rare retreats, resurrection and enemy group difficulty in ordinary play. This pass did not run every encounter, a full campaign, an internet co-op session or a comparative GPU benchmark.

The local review folder `AssetReview/Wear` contains the staged silent comparison, shield and loot clips, frost still, Play Mode logs and archived batch probe. The comparison uses a fixed seed, extra light and controlled hits. The gold bar is an editing aid for remaining health. No health bar was added to the enemies. For the network smoke test, use paired development players with `-coopTest host -wearTest` and `-coopTest guest -wearTest` on localhost.

