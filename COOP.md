# Forgotten co-op

Use the same Windows build on both PCs. **Play** remains an offline run. **Host → Online → Create Session** displays a private code to give one companion. They choose **Join → Online**, enter it and choose **Join Session**. The dungeon loads once both players connect. For a local game switch both menus to **Local Network**. Use the host's LAN IPv4 address, or 127.0.0.1 for a second instance on the same computer. Allow UDP 7777 only on trusted private networks if Windows prompts.

The host leads floor changes. Both players can move and open their own maps independently. The map and pause screens leave the simulation running. Hold R beside a fallen companion for two seconds to bring them back with 45% health. If both players fall the same floor starts over. If a guest leaves the host can continue alone. Leaving as host ends the session. Start a new session to play together again.

## Architecture and test scope

Unity Multiplayer Services private sessions supply anonymous sign-in and Relay. LAN uses Unity Transport directly. Both use the same Netcode for GameObjects message protocol. The ordinary Play path creates no lobby or network connection. Two trusted players only. No public matchmaking, host migration, hot join or persistent cloud save.

The host selects a seed and depth, then each process generates the floor locally. Every event carries the floor generation so stale packets cannot move actors or change loot after traversal. Local cameras, input, first-person presentation, inventories and player defences stay local. The host resolves shared damage and arbitrates guest pickup requests. Guest movement and attack reports are trusted within basic sanity checks. Each peer also runs local animation, AI and physics, with corrections for tracked actors and interactive objects. This design assumes cooperative peers. Local ragdolls, particles and special enemy behaviour can diverge.

Player motion targets 20 updates per second. Nearby actors target 10, distant actors 1. Motion snapshots use unreliable packets of at most 24 actors, under 1 KiB each. Ordered reliable messages carry damage, loot, floor changes and map edits. Profiling targets are under 50 KiB/s for a typical host and no recurring scene-wide scans during traversal.

## Reproducing the checks

Build with Unity batch method `CoopBuild.Run`. Use `CoopBuild.Quick` for scripts-only iteration after a full build. Run the resulting development player with separate log paths for each process. Test controls are excluded from release builds.

* `-coopTest solo` follows the solo Play flow.
* `-coopTest host` and `-coopTest guest` exercise local play.
* `-coopTest keeper` and `-coopTest wanderer` exercise live Relay with two anonymous profiles on the same computer. The invitation is exchanged via a short-lived file in Unity's temporary cache.
* Add `-coopDelay` to both players to delay received gameplay messages by 85 ms in each direction and discard every thirteenth pose or actor snapshot. This leaves the underlying transport and service handshake untouched.

Check the `[Probe]` entries for matching floors, movement, damage, pickup counts, recovery and disconnect. Verify normal input and all encounter types on two separate devices before shipping.

## Validation on Windows

Two development players on one PC used the Host and Join UI callbacks on both LAN and private Relay. A separate run entered solo Play with networking offline. With simulated delay and loss, Relay seed 1934236169 matched 69 mobile actors at depth 10 and 24 after a forced transition to seed 24681 at depth 2. The host initiated a skeleton Rake and the guest reported the same move. Three injected hits through Health (melee, projectile, melee) reduced the fixture from 100 to 67 in both processes. A lockpick disappeared on both sides and increased only the guest's inventory. The guest fell and recovered to 45 HP after the host sent the rescue event. The host opened the atlas. Host departure disconnected the guest. A separate LAN run verified the host continuing offline after guest departure.

These are scripted integration checks. The tests invoke the revive message directly and do not exercise physical keyboard timing. They do not establish full encounter parity, full-run performance, internet behaviour across different networks or protection against manipulated clients.

## Companion interaction update · protocol 7042

Both players need the updated ZIP. Extract it into an empty folder. Earlier builds use a different pose packet and are incompatible.

The host grants a guest's carry request before the carry controller takes over. The holder sends poses during the lift, followed by a reliable release with velocity and spin. The host resumes shared physics after release. A torn grate uses its original socket as a stable identifier. Vine hits resolve on the host, which sends the chosen strand and joint so independent idle animation cannot change which strand was cut.

Remote weapon, footstep, throw, lockpick and potion cues use clips from the receiving player's game. Personal interface sounds, journal reading, cameras and inventory remain local. The companion's active slot, draw and potion state drive its third-person model.

The interaction checks used a temporary physics crate and generated grates, locks and vines in two Windows processes. The LAN and Relay runs exercised guest carrying, throwing and pushing, guest grate removal and unlocking, mixed-player vine cutting, and the host's melee cue, bow switch and potion sequence. The audio checks verified playback calls, not listening balance. Retest with two people for perceived timing and volume.
