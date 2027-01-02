# Forgotten | Combat progression, depths 1–20

See [Loot, crafting and soul progression](Economy.md) for passes two and three.

## Playing the build

Use a new game for the opening, Chapel, first expedition, Rusk and the forge. Play → Test Dungeon selects individual depths through 20. Single-player stair travel carries the two equipped weapon copies between test floors. Test Dungeon does not create a campaign inventory or a campaign save. Campaign now supports normal travel through Depth 20. The existing prison gates remain active. Later story guardians and their seals are deferred while testing progression. Multiplayer keeps its existing equipment and combat rules.

## What changed and why

The old expedition pool clamped depth to three. Campaign weapons drew from a separate damage table while test maps could hand out later weapons immediately. Veteran health stopped increasing after the third floor, and raising the goblin shield rate alongside immediate dodges made fast follow-up attacks especially hard to read. Blocking spent poise with no endurance trade-off. Special attacks can replace their own recovery, so changing only a prefab’s recovery would miss some of the roster.

[DepthBalance.cs](../Assets/Scripts/Combat/DepthBalance.cs) owns the depth curves. The generator deals physical items without editing shared definitions. Smithwork applies the copy before the forge, the attack snapshots it, and Health applies the contact result before normal defense. [DepthCombat](../Assets/Scripts/NPC/DepthCombat.cs) handles generated enemies and Rusk. MeleeAttack adjusts the final recovery without speeding up the telegraph. Visual variation remains independent. Incidental props, summoned bodies, tiny scavengers, scripted scenes and hazards do not get a blanket difficulty multiplier.

## Reading the tables

* [Weapons](Weapons.csv) covers the eligible random pool by depth, move and form. Min and max span legal copies. Mean is the weighted neutral damage including spell bonus where applicable. Normal hit bounds add the strike spread. MeanWithCrit uses base critical chance before Keen. DPS is an uninterrupted first-swing estimate. Cycle includes recovery and omits hit-stop, combo changes, cancels and charge holds. Poise and reach are definition baselines before attack-specific overrides. Zero stamina/DPS per stamina means a mana or reload action. Siege uses full reload. Eligible lists potential cuts at Fine quality.
* [Loot](Loot.csv) separates opportunity rate from conditional workmanship and sample counts. Common means one eligible enemy, Elite means a heavy or shielded captain, Wild means a vine, Cache means a guaranteed draw such as a locked chest or cavern prize. Armoury includes barracks. Campaign approach and mimic chests also draw when stock remains. A depleted pool can yield supplies. Slimes retain a 1% stocked weapon chance and can carry actual swallowed objects. Rusk always offers his own unique greatsword, with separate keys. Boss rows model a guaranteed roll for comparison only. No random grade replaces Rusk’s sword or the Lost Blade. UpgradesPct measures copies beating the neutral power of a two-floor-old item by over 3% before forging, conditional on a drop. It does not estimate how many players actually switch weapons.
* [Creatures](Creatures.csv) provides explicit coefficients and reference profiles. Goblin, kobold, brittle skeleton, slime and beast use representative 30/30/18/24/18 HP baselines. Captain uses a 65 HP comparison target, boss uses Rusk’s unbroken 118 HP as a benchmark across all depths. These are encounter models, not a promise of a boss on every floor. Actual HP and attacks use authored values, including Rusk’s seal reductions. Mitigation excludes active guards. HitsSurvived counts full unblocked noncritical hits before the lethal one. Pace is a recovery and locomotion factor on applicable rigs. Read is the chance of an opportunity to react, before facing, stamina, cooldown, animation and personality checks. Counter applies to an existing opening from depth 11.
* [Encounters](Encounters.csv) compares seven weapon choices as they unlock. Each row represents 80 duels. Poor carries a low-quality standard roll up to three floors old. Typical samples the depth pool. Strong uses quality 80 Standard. Exceptional uses quality 100 Fine with Keen when available. No forge, healing or potions are assumed. The timed model uses two lights then a heavy, stamina lockout and refill, attack spread, crits, spear thrusts, armor and a probabilistic defense proxy. It assumes 54% of incoming threats land, 40% for the ranged build. Incoming measures pressure until victory even when it exceeds 100. Survival means taking less than 100. It omits geometry, animation contacts, player skill, multiple attackers, buffs, follow-up effects and attrition between encounters. Interpret it as a comparison under those assumptions.

## Rules and caps

The game has four workmanship labels, plus separate forge ranks. Lightened and Weighted are alternatives. Fine is the premium grade. A roll has one of these labels, depth, a uniform quality from 0 through 100 and at most one cut. Fixed power is 1 + 0.019 per depth after one, ±7 percentage points from quality, plus grade adjustments of 0, −1.5, +6 or +8.5 points. Adjacent depths overlap. Each eligible direct contact independently varies ±4%. Crit starts at 2.4%, ends at 6.2% before Keen and multiplies by 1.305–1.4. The top rank-two copy stays below twice unmodified damage before contact bonuses. The save stores the roll alongside the item ID, including loose and swallowed copies. Old copies without a roll are neutral.

Standard carries no cut. Fine draws one whenever eligible. Other grades try at 32–70%. Eligible cuts are equiprobable, with strength 65–100% from quality. The following limits apply to physical melee unless specified.

| First depth | Cut | Effect and restriction |
|---|---|---|
| 2 | Swift | +5.85–9% swing and hit recovery speed, excludes Weighted |
| 3 | Crushing | +10.4–16% stagger, excludes Lightened |
| 4 | Keen | +3.9–6 critical percentage points, includes ranged and spell weapons |
| 5 | Balanced | Saves 1–2 stamina, excludes Weighted, subject to floors |
| 7 | Long | Adds 6.8–10.5 cm, excludes knives and two-handed weapons |
| 8 | Piercing | Bypasses 24.7–38% of passive physical reduction, excludes inherent Pierce |
| 11 | Guarded | Fine greatswords only, 14.3–22% less block cost |

Weapon powers retain their original move triggers. The first floor offers combo and rupture effects. Elemental control, venom and spirit weapons enter by depth 2. Execution, siphon, rally and heavy finishers enter by 3. A cut adds no extra recurring damage or healing trigger. Existing inscriptions occupy one slot with two forge ranks. Cinder and Rime trade 10% base damage for their effects. Bloodbond spends 6 MP for at most 4 HP once per swing, limited by damage dealt. Reprisal exchanges 20% poise damage for a bigger parry refund. Siphon and Rally keep their swing checks. Periodic ticks cannot roll critical hits. Slows use the strongest effect and control duration falls by up to 22%. Unarmed skeletons keep their brittle hit limit.

Light/heavy costs start at 18/34 with form and workmanship adjustments and floors of 10/22. Sprint drains 16 per second, quick push 24, bash 38 and torch strike 14. An ordinary block spends 45% of incoming damage clamped to 4–15 before Guarded. Empty stamina yields 45% of normal block effectiveness. Timed parries keep the existing reward and cooldown. Regeneration is 30/s after 0.64 s or 0.94 s when exhausted, with recovery at 40. Endurance raises refill to 45/s.

## Tactical progression

| Depths | Pressure | Counterplay |
|---|---|---|
| 1–3 | Clear tells, long decision delay, limited reaction pool | Learn guard, timing and heavy commitment |
| 4–6 | First 15% goblin armor, crit and cost choices | Mix heavy and light attacks, use spells |
| 7–10 | Armor reaches 25% then 35%, repeated quick attacks are easier to read | Pause, flank, pierce or stagger |
| 11–14 | Cautious enemies shorten pauses on openings, control wears off sooner | Avoid exhausting a full bar in reach |
| 15–17 | Nearby attackers on the same target stagger follow-up timing | Separate enemies, punish recovery |
| 18–20 | Faster recovery and resource refill, higher pressure and better finds | Combine spacing, blocks and counters |

Enemies pay 12 reserve on recovery, 21 for reactive decisions or 14 to brace. Missed payments extend recovery by 0.52 s or deny defense. Goblin and kobold decisions wait 73–165 ms after visible motion and have a 1–1.65 s cooldown. Existing directional checks remain. Kobold facing tolerance widens and dodge cooldown drops. Slime spit falls from 6.3 to 5.3 s. Enemy crits start at 7 and reach 7% for a 15% bonus. A scaled direct enemy strike caps at 48% of maximum player HP. Environmental damage and concurrent hits remain dangerous.

## Repeating the checks

Run the development player with `-batchmode -nographics -depthReview -storyReview -balanceReview` for the seeded tables. Use `-depthReview -storyReview -ironReview -fieldReview` with graphics to exercise real floor generation, equipment and stair transfers. The probes use isolated campaign paths. The spreadsheet files are regenerated in this directory.
