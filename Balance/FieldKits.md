# Creature progression and counterplay

The supplied Tripo3D spear is fitted at `Resources/Kobold/KoboldSpear`. Its origin sits in the leather grip, with the point 0.87 m along local Y. Both armor tiers use their claw and bite attacks if the prefab is unavailable.

These changes apply to single-player dungeon encounters. Spawn choices use a separate random stream from the floor seed, depth and spawn position. Returning to the same spawn produces the same kit. Each eligible group starts at 14% and ramps linearly to the depth 20 chance below. Rates are per creature, so a single room can vary considerably.

| Group | Starts | D20 chance | What to watch |
| --- | --- | --- | --- |
| Kobold | 5 | 58% | The iron cap signals a spear. Step across the point during its 0.74 second tell. The thrust has a narrow sweep and a long recovery. Up close, expect an occasional low claw strike. |
| Goblin | 6 | 44% | Larger, cool-tinted weapons. Swords hit 6% harder. Hammers and spiked maces gain 10%. The heavier swings also take longer to land and recover. |
| Slime | 6 | 50% | Fire or frost with at most two points of elemental bonus. From depth 10 half the variant rolls instead produce a slam that splits out to both sides. Back out along the front or rear. The lobes share a single hit and retract. |
| Shield guard | 8 | 42% | A flanged mace gains 7% and a watch hammer gains 11%. The slower weapon leaves a longer opening. Separate guards to shorten their parry window. Heavy guard breaks still work. |

Kobold plating absorbs 10% of physical damage. From depth 12, 55% of spear carriers get additional bracers and greaves for 16% total protection. Piercing bypasses part of this protection. Spells bypass it entirely. Scouts can fan out farther when another kobold already has the front.

Spider web aim starts anticipating movement at depth 6. Moving off the initial line beats the shot. The pack waits at least 3.8 seconds before aiming another web at that player. Giant rats retreat farther after biting. From depth 7, an ogre can follow a hook with a stomp against a circling player. From depth 9, necromancers can lead ground spells, but the warning mark stays put once cast.

Unarmed skeletons retain their breakable bodies. Bosses and authored Chapel actors do not roll these kits. Equipment rolls do not add extra loot rolls. On a winning weapon roll, the guard releases its sword, flanged mace or hammer, a spear scout drops Burrowthorn, and a goblin releases its selected weapon. These replace the normal weapon award. The four new definitions live outside the random armoury catalogue. The player can equip all seven. Unsuccessful rolls may still leave temporary debris.

## Checks

The development player's economy review records actual spawns in FieldKits.csv. It forces both outcomes on separate live actors after recording the floor, checks pickup identity and count, and equips the seven definitions. The D20 trial probes an on-axis target and a second target 0.82 metres to the side. The front, side, high and rear views are saved in Balance alongside the gather and recovery poses. The combat model in Encounters.csv estimates solo fights with a fresh character. It samples equipment chances and timing. Captain represents a shield guard in this model. The model cannot measure navigation, visibility, effect stacking or the player's response to the tells.
