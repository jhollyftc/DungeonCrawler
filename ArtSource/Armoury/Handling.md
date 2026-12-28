# Forgotten · Weapon handling

**Play Mode review for Phase 6D.2** · [Progression and gear values](../../PROGRESSION_PLAN.md) · [Local combat reel](../../AssetReview/Armoury/WeaponHandling.mp4)

The biggest problem was visible in slow motion. Several very different attacks put the hilt through a convincing arc while the part that should do damage moved sideways. A second problem came through on headphones. Fast thrusts and large cuts shared so much of the same short rush of air that the player had little warning of the commitment behind each weapon.

## What changed

The first contact column gives seconds from the start of a light attack to the damage frame. It excludes recovery. Reach is the configured opening sweep distance. An enemy's collider can extend closer than its centre.

| Weapon | First contact · reach | Critique and adjustment |
|---|---|---|
| Watchspike | 0.18 s · 2.16 m | The upright carry looked like a sword. Lowered the point, shortened recovery and changed the height of successive jabs. The old clean combo left a 30 HP goblin standing on 1. The new sequence deals 9, 9, 12. |
| Blackbriar | 0.20 s · 2.24 m | The hiss buried the thrust. The shaft now drives straight in with a crisp air sound over a quieter venom layer. Its lower stagger gives an enemy time to counter. |
| Long Vigil | 0.21 s · 2.43 m | Needed a longer, more deliberate extension while staying quick on the first jab. The heavy reaches 2.56 m and dealt 32 on a clear hit. Its deeper rush and longer recovery distinguish it from Watchspike. |
| Reed | 0.22 s · 1.61 m | A fixed grip put the spine first on the return. The convex edge now leads down, back up and through the draw cut. Kept the light steel whistle and third-cut stamina refund. |
| Gloamhook | 0.25 s · 1.72 m | The magic and curved tip dominated the view. Kept the tip in frame, turned the edge through the return, lowered the magic layer and kept a slower draw than Reed. |
| Nameless Iron | 0.29 s · 1.94 m | Generic sword sweeps obscured its role beside a shield. A compact descending cut and a short-edge return now feed a straight finishing thrust. The third stroke changes from a steel swish to a point-driven rush. |
| Exile’s Rapier | 0.19 s · 1.94 m | Three almost identical extensions read as one repeated jab. Moved the basket clear of the aiming line, gave the point a small disengagement and distinct high and low approaches, and kept a quiet metallic accent. A full lunge reaches 2.18 m. |
| Bearded Axe | 0.32 s · 1.55 m | A sword-like reversal let the back of the head lead. The axe turns between chops and gathers higher for the guard breaker. A short, dense rush preserves the sound of the actual surface hit. |
| Chapel Flail | 0.48 s · 1.78 m | The chain competed with impact. Raised the handle, separated the return swing from the first swing and let the head lag into the blow. Quieter links give way to a late, heavy hit. |
| Siege Crossbow | Ranged · 2.35 s reload | The stock sat low and the last part of the reload was hard to read. Brought it up and forward and separated winding from the sound of seating the bolt. Kept the 26 / 34 normal and braced damage. |
| Gaoler’s Hook | 0.27 s · 2.55 m | The spike drifted sideways. It now opens with a straight thrust, changes to the axe edge for a shorter sweep and overhead chop, then uses the rear hook on a charged pull. The opening rush gives way to a heavier sweep sound. |
| Watch Greatsword | 0.47 s · 2.20 m | It stopped too early on contact and the guard expired. The first two cuts carry through nearby targets. The overhead stays precise. Added a lower, fuller rush, visible guard recoil and a metallic block. Raised base damage from 14 / 32 to 18 / 42. A charged sweep takes 0.87 s to connect and costs 42 standard stamina. |

## Grip and chain follow-up

[First-person grip and inertia reel](../../AssetReview/Armoury/GripsAndChain.mp4) · These poses supersede the earlier combat reel.

- **Bearded Axe.** Rolled the grip 100° clockwise and angled the haft across the view. Rolling alone hid the cutting edge behind the handle.
- **Gaoler’s Hook.** Rolled the shaft 82° counterclockwise. The blade hangs forward and down at rest. The spike, cutting edge and rear hook still lead their respective attacks.
- **Watch Greatsword.** Turned the blade 180° around its long axis. The point and guard position stay in place.
- **Chapel Flail.** The [current motion reel](../../AssetReview/Armoury/ChapelFlail.mp4) shows the handle starting the cut and the heavy ball catching up. The angled handle leaves space for the chain to hang vertically. World gravity and player movement drive the rings during carry, windup and recovery. A hit stops the head at contact. A miss lets it swing past the target. Damage, reach and shield interaction are unchanged.

### Rebuilding the flail attacks

Run Blender 5.1 from this directory with `blender --background --python BakeChapel.py`. [BakeChapel.py](BakeChapel.py) opens the original assembly, drives the swivel through four paths and simulates four chain spans and a weighted head. It writes the [keyframed Blender scene](Restored/ChapelMotion.blend) and `Assets/Resources/Armoury/ChapelMotion.bytes`. The forehand and return share a mirrored path. The overhead and heavy swings use separate timings.

Unity samples the same 37 poses for the handle and chain, with sample 0 at release and 24 at contact. The first eight intervals blend in from the live chain. After the cut, the last joint velocities feed into recovery. If the model changes, check the swivel distance, ring spacing and head offset against the bake.

The Chapel reel uses scripted Unity Play Mode inputs and invisible targets. The test supplied the locked-cursor condition in batch mode, staged the charge and triggered the normal release. The slow replay uses a separate 90 fps run shown at 30 fps without sound. Movement and normal-speed attacks use the game effects from the 30 fps run.

## Checks

Unity Editor Play Mode, DungeonProc test dungeon, seed 12345. A temporary test script equipped the table weapons, positioned targets, aimed and triggered attacks. The reel shows live goblin AI with the HUD and music off, a local inspection light and real game effects. Cuts omit equipment changes and setup. The held guard pose in the reel was staged. Damage mitigation was tested separately. The Watchspike clip shows a defended combo. Its final damage change was checked against a controlled target.

- **Contact.** All 44 centre-target melee checks landed across three light attacks and one heavy for each melee weapon. Compared the motion at the striking end against the imported mesh's edge or point. Both sabres, the axe and the two halberd cuts led with their blades. The halberd opener and all twelve spear thrusts moved along the shaft at impact. This checks the animation at the damage frame. Hit detection still uses game sweeps.
- **Width.** A second target at 29° took 18, 18, 0 and 42 from the greatsword. The target at 69° took zero throughout. The 68° light sweeps and 96° heavy sweep reward positioning. The third light concentrates damage on the aimed enemy.
- **Defence.** A frontal hit worth 20 dealt 10 through a held greatsword, 4 through a shield and 20 through a halberd after its parry window. All three timed parries took zero. Rear attacks dealt 20. Arrows dealt 20 through the sword and 4 through the shield. Sword blocks consume 20% more poise and absorb half the knockback a shield would absorb. Only the shield can bash.
- **Ranged.** The Siege Crossbow rejected an immediate second shot. A normal 26-damage bolt dealt 8.84 against a guarding goblin. Its audible reload is important because closing enemies can punish that delay.
- **Limits.** Position and attack timing were scripted. The active opponents could move, counter, block and dodge. The tests measure individual exchanges. Extended manual play, co-op and late-depth enemy scaling remain separate balance checks.

## Movement references

These informed the direction and sequence of the attacks. The game exaggerates windups, recovery and camera response to make the timing readable in first person.

| Family | Reference and application |
|---|---|
| Spear | [The Spear of Fiore dei Liberi](https://www.selohaar.org/CW2010/The_Spear_of_Fiore_dei_Liberi.pdf#page=7) informed the transition from guard to a threatening point. |
| Sabre | [Academy of Historical Fencing, Roworth’s system](https://swordfight.uk/introduction-to-the-system-of-sabre/) informed the forehand, returning cut and orientation of the true edge. |
| One-handed sword | [I.33 sword and buckler overview](https://www.hema101.com/post/i-33-a-summary-of-the-system) informed the compact cuts and extension into long point. |
| Rapier | [Introduction to Italian Rapier, Capo Ferro](https://amhebatesta.fr/wp-content/uploads/2018/09/atelier-rapiere-introduction-to-italian-rapiercapoferro.pdf#page=16) informed the point-led lunge and change of line. |
| Axe | [Hurstwic’s illustrated axe study](https://www.hurstwic.com/history/articles/manufacturing/text/viking_axe.htm) informed how the curved edge meets the target. |
| Flail | [Kotowicz’s study of flails](https://muzeum.sanok.pl/images/stories/amm_2_pdf/amm2-kotowicz.pdf#page=16) informed the relationship of handle, chain and extended head. The chained combo is a stylized interpretation. |
| Crossbow | [Royal Armouries windlass](https://royalarmouries.org/objects-and-stories/up-close-online-exhibition/crossbow) and [Castelnaud’s collection of military crossbows](https://castelnaud.com/wp-content/uploads/2022/05/Guide-Castelnaud-Anglais-2022.pdf) informed the vulnerable winding interval after a shot. |
| Halberd | [Swiss National Museum, the halberd](https://blog.nationalmuseum.ch/en/2022/01/the-rise-of-the-all-purpose-weapon-halberd/) distinguishes the jobs of spike, blade and hook. Each gets a separate attack. |
| Greatsword | [Figueiredo’s montante rules, translated by Myers and Hick](https://www.oakeshott.org/wp-content/uploads/2016/10/Figueiredo_Montante_Translation_Myers_and_Hick_v2.pdf#page=10) informed the broad cut and continuous reversal. |
