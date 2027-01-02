# Forgotten | Loot, crafting and soul progression

## Playing the new campaign

After binding, interact with the Chapel altar again. Choose one of six paths, check the next benefit and confirm the offering. Ranks are permanent. The workbench has Supplies, Refine, Reclaim and a separate Bowcraft view. Find the missing tools in the dungeon, secure them on return and install them at their stations.

Campaign now runs through Depth 20. Test Dungeon still previews individual floors without campaign inventory. Keep the existing Tom exchange, defeat Rusk, loot his keys and complete Wet Ink before descending to Depth 4. Reached landings become available through Sanctuary routes. Existing rank alternatives for workshop training remain in place so their pacing can be evaluated alongside exploration.

At Depths 9, 12 and 18, use the descending stair without fighting the planned story guardians. Their seals remain unearned. Depth 20 is the last playable landing. Return by the ascending stair or recall after exploring. The final guardian and the ending remain on hold. The story readiness flags in the atlas are independent of campaign travel. Character progression applies to solo campaign play.

## Pass two | Sources and decisions

* Binding grants 8 fragments. Each first expedition landing from 2 to 20 grants 5 safe fragments, rising to 8 at depths 5, 10, 15 and 20. Eligible ordinary kills roll 36% for one fragment, captains grant two and hunting pays up to 12 per depth across expeditions. Rusk awards 6 once for a player kill outside the hunt limit.
* Return to secure your earnings. Death moves half of unbanked hunt rewards, rounded up, into a recoverable pool. At the next Well of Souls, interact to recover it before charging the gem. Further losses accumulate. Repeated visits and reloading cannot reset the hunting limit.
* The next offering costs 5 plus one per three purchased ranks. A path caps at ten. The whole character caps at 34. Benefits use rank times (29 minus rank) divided by 190, with whole point capacities rounded. The 34th rank costs 16. Full investment costs 346 fragments out of 349 available.
* Wet Ink grants 15% less poise loss below 33% life. A Second Place adds 5 healing per potion. Both follow the journal and cannot stack through replay.
* Fine drops use a pool of 23 titles, such as Pale Witness and Black Vesper. The weapon asset, depth, quality and cut determine its title. It survives storage and loading. Titles can recur and confer no extra power. Rusk keeps Last Oath.

| Path | Full benefit |
| --- | --- |
| Vitality | 40 extra health |
| Endurance | 30 extra stamina and 15% faster recovery |
| Strength | 20% heavy damage and 25% extra melee stagger |
| Dexterity | 15% light and projectile damage, 10% light swing speed, 5 percentage points of physical crit |
| Spirit | 40 mana and 20% spell damage |
| Resolve | 20% less block stamina, 24% less poise loss, 25% less venom damage |

### Workstations

| Milestone | Tools and recipes |
| --- | --- |
| Binding | Salvage, health and mana potions, lockpicks and mushroom alternatives |
| Visit Depth 2 | First bow upgrade. Steel, stone and blood refining. Recover coal, ash, essence and sinew from surplus. Mortar in the first hall, hammer in the last hall, altar fragments in the first hall or shrine and focus near the Well. Repair to brew basic tonics, temper a weapon or bind a staff. |
| Depth 3 or 3 ranks | Cinder, Rime, ember and frost refining, reclaim dust and sapphires. Berserker, Deadeye, Nightshade and Vitality. The fountain wheel is near the Depth 3 Well. |
| Depth 4 or 5 ranks | Second bow upgrade, Bloodbond, Reprisal, Emberguard and Purity |
| Depth 5 or 7 ranks | Masterwork, second staff attunement, guardian rune refining, Arcane and Bloodthorn |

Training substitutes for depth only. Advanced tonics still need a journal formula from a library or study on Depth 2 or 3. Precision refining still requires Orra’s signet at the scales. Repair requirements remain physical. The well wheel restores the fountain independently of training.

### Relics

The initial stash contains Red Votive. The original Wellglass and Briar Seal restore extra mana and parry stamina respectively. Cloister Seal joins at Depth 2 for 12% lower block cost, Blue Hour at Depth 3 for one extra mana per second during regeneration and Ash Censer at Depth 5 for 25% less venom damage. Secret and mimic chests draw from the eligible deck, as do roughly one in four locked chests. Each draw removes that entry from the floor deck. Three attunement slots keep duplicate effects from stacking.

## Pass three | Risks and corrections

Large floors supplied enough free consumables to crowd out alchemy. Loose potion placement now scales more slowly and caps at eight per type in the distribution pass. Treasure, enemies and placed story supplies are additional sources. Table lockpicks cap at two outside treasure testing. The pre-Chapel healing alcoves remain intact.

Mushrooms used to reward every stem. Dim clusters now provide scenery. Luminous clusters yield one per interaction, paired arrangements two, and mature amber colonies include essence. The number of ripe sites is five plus one per four depths. Gathering consumes the whole site. The first audit of silver found zero seams. The revised placement checks for a complete path from the cavern entrance and selects up to one seam, rising to two separated seams at Depth 8. Violet mana blooms stay separate.

For a missed ingredient, Reclaim provides six deliberately costly alternatives. Two hardwood yield coal, coal and two hardwood yield two ash, three glowcaps and ash yield essence, three iron and essence yield dust, two venom and hardwood yield sinew, and frost with two dust yields a sapphire.

### Reading the evidence

* BeforeEconomy.csv and Availability.csv sample one Test Dungeon layout per depth, seeds 13035 + depth. Counts include unopened or inactive world items. They describe potential supply and do not model a player's route, inventory space, drops on destruction or final campaign chest contents. The old Weapons column included templates. Compare only the final rolled weapon counts. RipeYield is harvestable mushroom units. The unrestricted columns describe what all the visible clusters could yield under the old rules.
* SoulProgression.csv simulates 1,000 runs for each of three hunt rates, assuming 10% captains, a player kill on Rusk, no unrecovered deaths and purchases spread across paths. The combat CSVs remain the neutral baseline. They exclude optional soul builds and tonic combinations.
* Development player switches pair -depthReview with -storyReview -economyReview for the floor census, -storyReview -balanceReview for economic and combat checks, or -travelReview for the isolated campaign route. Add -fullDescent to -travelReview to exercise Depths 2–20 and back with the campaign ledger, save reloads and the recall portal.

The next human test should track supplies still on the belt after Rusk, whether the first tonic competes with a potion, and whether spending on one attribute is more appealing than distributing early ranks.

## Build verification

Across 19 matched test seeds the following counts were recorded.

| Supply | Before | After |
| --- | ---: | ---: |
| Glowcap units | 1821 | 158 |
| Health flasks | 513 | 363 |
| Mana flasks | 464 | 276 |
| Lockpick objects | 370 | 370 |

The sample contained 31 silver seams. Test Dungeon defaults to extra treasure caches and lockpicks in every eligible room. The campaign disables this override and targets two to four loose picks plus up to two table picks, before incidental drops. The unchanged test count cannot measure campaign pick supply. Check actual belt overflow before another reduction.

Median ranks at Depth 20 were 23 for eight kills per floor, 31 for twenty, and 34 for forty. The isolated campaign route passed the Rusk reward, altar purchases, workbench exchange, stat reload and 48 stair plans. The neutral balance suite passed 4.2 million source rolls, 300,160 fights and 567 save checks.

### Campaign traversal through Depth 20

The full descent test passed 36 stair transitions from Depth 2 through 20 and back. At Depth 20 it recalled, continued from disk and returned through the paired portal. The same run checked restored layouts, map pins, the Warden’s loot, altar purchases, Reclaim, death and a shortcut to the deepest unlocked landing. It uses a disposable campaign save, moves directly to the levers, forces the Warden kill and records the completed office memory. This verifies travel and persistence on one route. Combat pacing and material scarcity still need a player-led run.
