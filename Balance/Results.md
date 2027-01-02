# Balance verification and playtest notes

The first pass used 17.24 seconds for a typical Siege crossbow boss duel, 18.30 for Watchspike and 9.59 for the greatsword at depth 20. The greatsword had too large a lead for the cost of using both hands. Watchspike paid too much for thrusts and the first timing model omitted its heavy bonus. The second pass took the greatsword from 18/42 to 17/38 and lifted Watchspike from 9/19 to 10/20, with corresponding cost changes. Pilgrim also uses less stamina. Repeated light attacks now phase in their additional reaction chance over several floors. The first cap check found an Exile combination spending just 21 on a heavy. The global 10/22 floors and a smaller Balanced discount keep lightened rapiers within limits.

The comparison model also gained explicit regeneration lockout, heavy spear bonus, and a ranged exposure assumption. Changes between tests reflect both balance and measurement changes. At depth 20 the final typical greatsword and Watchspike times were 11.21 and 14.74 seconds. The gap fell from 8.71 to 3.53 seconds. Siege took 17.13 seconds. Exceptional gear still has the best group result. A high roll without a modifier is not guaranteed to beat a typical draw with a useful modifier.

## Depth targets and results

Design bands for the average of available typical kits are 2–4 seconds and 2–4 contacts against an armored-or-unarmored goblin, 4–9 seconds and 4–7 against a captain, 9–16 seconds and 7–11 against a reference boss. Target modeled boss survival is 75–100% through depth 6, 55–100% through 14, and 35–80% thereafter. Avoid mean time jumps above 15% for the same kit mix. Boss and captain are benchmarks. These data do not assert actual boss placements.

G, C and B mean goblin, captain and reference boss. Each pair gives seconds / successful contacts. Dmg is gross incoming against the boss. Defense is the share of player attacks avoided by the boss. Upgrade is the conditional chest rate against the two-floor comparison. Every row uses a fresh player.

| Depth | G | C | B | Dmg | Survival | Defense | Upgrade | Fine |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 2.23 / 2.8 | 5.29 / 5.3 | 11.00 / 8.7 | 60.9 | 92.5% | 9.5% | 34.24% | 3% |
| 2 | 2.11 / 2.7 | 4.78 / 4.9 | 10.52 / 8.4 | 57.9 | 96.8% | 9.8% | 47.32% | 4% |
| 3 | 2.66 / 2.5 | 5.33 / 4.6 | 10.71 / 7.7 | 58.7 | 94.8% | 10.8% | 59.70% | 5% |
| 4 | 2.85 / 2.7 | 5.48 / 4.6 | 11.13 / 7.7 | 60.0 | 94.5% | 12.6% | 61.95% | 6% |
| 5 | 2.85 / 2.7 | 5.52 / 4.7 | 11.17 / 7.8 | 62.6 | 93.4% | 12.2% | 61.41% | 7% |
| 6 | 2.84 / 2.6 | 5.66 / 4.7 | 11.34 / 7.8 | 63.9 | 92.5% | 12.8% | 61.79% | 8% |
| 7 | 3.13 / 2.9 | 5.76 / 4.7 | 11.57 / 7.9 | 64.7 | 91.4% | 13.7% | 61.62% | 9% |
| 8 | 3.05 / 2.8 | 5.95 / 4.8 | 12.02 / 8.0 | 70.7 | 88.4% | 15.3% | 62.25% | 10% |
| 9 | 3.12 / 2.8 | 6.32 / 4.9 | 12.30 / 8.0 | 73.0 | 85.9% | 16.5% | 62.12% | 11% |
| 10 | 3.52 / 3.2 | 6.56 / 5.0 | 12.68 / 8.0 | 77.3 | 67.1% | 18.1% | 61.81% | 12% |
| 11 | 3.47 / 3.1 | 6.67 / 5.0 | 12.73 / 8.1 | 77.7 | 69.1% | 18.2% | 62.49% | 13% |
| 12 | 3.52 / 3.1 | 6.77 / 5.0 | 13.05 / 8.2 | 80.7 | 65.0% | 18.6% | 63.24% | 14% |
| 13 | 3.47 / 3.1 | 7.01 / 5.1 | 13.37 / 8.2 | 84.1 | 63.0% | 20.0% | 63.93% | 15% |
| 14 | 3.57 / 3.1 | 7.12 / 5.2 | 13.40 / 8.2 | 85.9 | 62.1% | 20.1% | 63.70% | 16% |
| 15 | 3.53 / 3.0 | 7.22 / 5.3 | 13.57 / 8.3 | 87.0 | 61.1% | 20.5% | 63.44% | 17% |
| 16 | 3.59 / 3.1 | 7.41 / 5.3 | 13.80 / 8.3 | 91.4 | 57.5% | 21.5% | 63.80% | 18% |
| 17 | 3.64 / 3.0 | 7.67 / 5.4 | 14.00 / 8.4 | 92.8 | 56.8% | 21.7% | 65.38% | 19% |
| 18 | 3.59 / 3.0 | 7.83 / 5.3 | 14.23 / 8.4 | 93.9 | 58.4% | 21.9% | 65.38% | 20% |
| 19 | 3.58 / 3.0 | 8.06 / 5.4 | 14.47 / 8.5 | 97.0 | 55.9% | 22.4% | 66.57% | 21% |
| 20 | 3.57 / 2.9 | 8.30 / 5.5 | 14.50 / 8.5 | 101.7 | 50.7% | 22.7% | 65.74% | 22% |

The goblin mean rises 26% from 2.11 to 2.66 seconds at depth 3 when the slow crossbow and flail enter the sample. This is a change in the tested weapon mix. The mean stays within band. The largest adjacent boss mean change is under 5%. Survival is sensitive to discrete damage thresholds. The depth 9–10 transition deserves attention in human play.

## Equipment sensitivity at depth 20

| Kit | Boss time | Contacts | Survival | Time waiting on stamina |
|---|---:|---:|---:|---:|
| Poor | 16.83 | 9.43 | 36.79% | 5.89 s |
| Typical | 14.5 | 8.51 | 50.71% | 4.69 s |
| Strong | 14.69 | 8.42 | 49.46% | 4.95 s |
| Exceptional | 12.24 | 7.73 | 69.46% | 3.32 s |

## Evidence and limits

* Unity development player, seeded with 42719. The 4,200,000 source opportunities cover 30,000 draws per depth and source. Maximum source deviation was 0.74 percentage points and the largest individual conditional grade deviation was 2.64 points. Grade totals were exact. The test modeled 300,160 fights over 3,752 settings with 80 trials each. The single-kit survival estimates are noisy.
* The runtime test loaded 30 eligible definitions and checked 567 eligible depth/weapon pairs through both possession and loose-item JSON, ledger reconstruction and actual Health contacts. It checked reproducibility and legal grade/cut combinations at max forge rank. These are separate from the timed duels. This does not test restored state from every historical build.
* Actual Test Dungeon floors 2, 4, 7, 10, 11, 14, 17 and 20 yielded 24, 38, 51, 58, 51, 55, 68 and 99 scaled actors respectively. The same maps contained 6, 8, 12, 17, 17, 12, 17 and 19 rolled pickups including inactive containers. An actual blade was equipped on each floor and checked at the next landing. A full map count includes optional rooms and hidden items. One seed per floor is insufficient to infer typical player acquisition rates.
* Single fresh duels against ordinary enemies are very forgiving. Test attrition across rooms, grouped attacks and the time needed to recover after a failed block. Test Pilgrim and Watchspike against bosses before increasing damage again. Many late floors stock more than a dozen finds. Watch how many the player actually inspects before increasing drop chances.
* Further testing should compare real guard and dodge frequencies, charged spells and area hits against groups, and backtracking with actual campaign inventory once the remaining story gates open. There is no human difficulty calibration in these figures.

## Regression coverage

The Windows campaign route ran with an isolated save. It exercised Tom’s response, the Warden and his two separate pickups, recall, reloading a middle landing, and world state restoration. All 48 generated stair plans passed. The test temporarily allows depth 4 in the isolated route only. Existing creature appearance checks covered 121 skeletons, kobolds and slimes on four floors. The memory entrance checks passed on depths 10, 11, 12, 14 and 16.

Local evidence is in Logs/TunedFinal.log, Logs/FieldQA.log, Logs/BalanceRoute.log and Logs/FinalPass*.log. The executable is Builds/DepthProfiles/Forgotten.exe. Keep the data directory next to it.
