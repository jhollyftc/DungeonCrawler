# Forgotten — Dungeon room asset plan

Use the dioramas for layout and storytelling. Use the game captures and base color textures for shape, color, surface wear and contrast. The test is whether a player can recognize a room from its doorway before they see a single small prop.

[Open the side-by-side visual guide](AssetReview/RoomStudies/Room-Asset-Plan.html) · [Earlier room concepts](AssetReview/RoomStudies/index.html)

This plan covers the 11 supplied rooms, the four other procedural room types and three supporting areas. The dimensions below are target envelopes for imports.

## Production shortlist

**Phase 7A.2 complete** · [Compare all 15 room types in Unity](AssetReview/OrganicRooms/Rooms.html) · [Read the placement and scale review](AssetReview/OrganicRooms/Review.md) · [Earlier room dressing](AssetReview/RoomAtmosphere/index.html)

The [Phase 7A.2 pilot](AssetReview/OrganicRooms/index.html) adds the supplied bunk and cooking sets to Barracks and Kitchens. The Pantry, Merchant Room, Shrine Room, Throne Room and Treasury use old provision shelves, a scale counter, an incense altar, an empty candlelit throne and a chest flanked by stone kings. Keep the Merchant Room abandoned. A tight stair landing uses paired lanterns without a counter.

| Room | First addition | What you should see from the door |
| --- | --- | --- |
| [Library](#library) | Low double-sided bookcase | Aisles of books lead to one illuminated reading place. |
| [Study](#study) | Survey map on battens | One person was charting a way out. |
| [Barracks](#barracks) | Double bunk with short ladder | Rows of bed ends and personal belongings tell you people slept here. |
| [Armory](#armory) | Notched weapon rack | Upright steel and a deliberate gap in the weapon rack. |
| [Kitchen](#kitchen) | Hearth crane and cauldron | The hanging pot cuts a dark silhouette across a bright hearth. |
| [Pantry](#pantry) | Cloth-capped preserve crock | Rows of sealed jars and dried food hang over narrow storage runs. |
| [Merchant Room](#merchant-room) | Divided appraisal tray | A counter still divides customer and keeper, but the keeper is gone. |
| [Shrine Room](#shrine-room) | Hooded stone effigy | Repeated hooded figures draw the eye toward a distant altar. |
| [Reliquary](#reliquary) | Roofed relic case | An enclosed object in the center invites you to walk around it. |
| [Throne Room](#throne-room) | Torn ceremonial runner | A long, empty approach ends at a single seat. |
| [Treasury](#treasury) | Iron-strapped ingot tray | The room is full of secured valuables, with the richest cache at the back. |

## Keep the look of Forgotten

- **Form** — Use the dioramas to decide what belongs together and what can be seen from the door. Keep Forgotten’s broad beveled blocks, recessed joints, heavy timber sections and simplified painted facets. Choose one outline per room that survives fog and a dark doorway.
- **Finish** — Use dark chestnut, iron bands, worn leather, uneven stone and small dull brass fasteners. Put wear where hands, boots or books rub. Avoid uniform gold edging, lacquered wood, dense rock chips and deep baked shadows.
- **Light** — Use the existing room lights and fog to color the scene. Keep base colors readable in neutral light. Let the dungeon shader supply outlines and highlights. Save bright glows and the clearest contrast for interactions.
- **Story** — Leave evidence of one interrupted activity. A missing weapon, discarded map or broken seal says more at player height than filling every horizontal surface. Keep weapons, loot, scrolls, moving parts and flames separate from the furniture.

### Color references from the game

These are small 7 × 7 pixel sRGB averages from the project's base color textures, recorded with their sample centers. Use them as references for value and warmth. Keep the variation in the actual wood, leather and stone. The amber light on a candlelit desk belongs to the scene.

| Reference | Sample | Source | Center (x, y) |
| --- | --- | --- | --- |
| Aged timber | `#33251A` | [shelf_basecolor.png](Assets/Art/Models/Textures/shelf_basecolor.png) | 634, 483 |
| Dark fitting | `#27221F` | [shelf_basecolor.png](Assets/Art/Models/Textures/shelf_basecolor.png) | 494, 592 |
| Library wood | `#362920` | [Wall_Library_Shelves_basecolor.jpg](Assets/Art/Models/Textures/Wall_Library_Shelves_basecolor.jpg) | 540, 130 |
| Shelf shadow | `#221F18` | [Wall_Library_Shelves_basecolor.jpg](Assets/Art/Models/Textures/Wall_Library_Shelves_basecolor.jpg) | 862, 151 |
| Warm desk tone | `#8C653E` | [StudyDesk_basecolor.jpg](Assets/Art/Models/Textures/StudyDesk_basecolor.jpg) | 350, 653 |
| Worn light accent | `#C18F46` | [StudyDesk_basecolor.jpg](Assets/Art/Models/Textures/StudyDesk_basecolor.jpg) | 568, 519 |
| Court timber | `#31281F` | [Throne_basecolor.jpg](Assets/Art/Models/Textures/Throne_basecolor.jpg) | 534, 531 |
| Court dark | `#201009` | [Throne_basecolor.jpg](Assets/Art/Models/Textures/Throne_basecolor.jpg) | 535, 418 |

## Fit the 3 × 3 m kit

The generator uses a 3 m cell. Rooms span multiple cells. These allowances are proposed starting sizes, subject to collision and clearance checks on import.

- **Wall bay** — One 3 × 3 m wall face. Start with a 2.60–2.80 m wide dressing piece under 2.65 m tall and 0.40–0.50 m deep. Measure pillars and actual wall relief before final sizing. Keep the backing flush. A deeper niche needs a real replacement wall tile.
- **Half bay** — Two separate 1.20–1.30 m units can share a 3 m run. Keep bookcase trim, hanging cloth and hooks inside their own widths so they still fit at a corner.
- **Floor piece** — One 3 × 3 m floor tile is the starting footprint. A Library case around 2.20 m wide × 0.65 m deep × 1.50 m high gives a visible sightline over it. Reserve a separate clear route around it. An object fitting on a tile does not guarantee passage.
- **Tall rooms** — Only add galleries or stacked shelf bays where the room has two clear wall heights. Use 3 m straight sections and independent ends. Place stair fabric against the real steps. A dais, table or gallery needs its full footprint checked against the generated floor.
- **Placement** — Use floor-center and wall-bottom-center anchors to match the kit, with the wall front facing local +Z. Check rotated bounds at all four orientations. Keep door swings, stairs, pits, interaction reach, secret bookcase sweeps, creature routes and combat lanes clear. When space runs out, drop optional dressing first.

## Room briefs

### Library

*Reading Room • Apothecary* · [In-game reference](AssetReview/MistFinal/LibraryLit.jpg) · [Shelf finish](AssetReview/SecretVault/LampTurn.jpg) · [Recipe table](AssetReview/Alchemy/Library.png) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Library.png)

**Aisles of books lead to one illuminated reading place.**

- **Make first** — A freestanding, two-sided bookcase with a solid plinth, a few slumped folios and plain iron corner straps. Its finished ends should look like the sides of the existing Shelf.
- **Reuse** — Wall_Library_Shelves, the moving skull bookcase, ladder, tables, StudyDesk, the Archivist and Ruined Abbey paintings, scrolls and leaded glass. Add the alchemy bench and bottles only in the Apothecary.
- **Layout and story** — Run low cases perpendicular to the perimeter stacks. From the doorway, the shelf tops should reveal a lamp and a route between the books. Leave one dusty gap where a volume has been pulled. Preserve the secret shelf's full travel and the recipe pickup.
- **Color and light** — Steel-blue haze, dark brown wood, faded oxblood and moss leather. A warm pool of light marks the reading surface.
- **Optional** — Give the existing ladder a pair of iron hooks. Try a shallow pointed stone surround over a standard book bay. For a grand reading room, pick one feature — a raised desk with a tarnished armillary sphere, or a wooden bookwheel from the earlier concept.

### Study

*Private Study* · [In-game reference](AssetReview/Alchemy/Study.png) · [Existing painting](AssetReview/Paintings/TheAstronomer.png) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Study.png)

**One person was charting a way out.**

- **Make first** — A curling parchment map pinned between wooden battens. Reuse the same artwork as a folded chart on a table. Keep a broad ink route legible from a few steps away.
- **Reuse** — The existing sloped StudyDesk already has the open tome, candle, quill and ink. Use the globe, one chair, one shelf, scrolls and either the Astronomer or Candlebearer painting.
- **Layout and story** — Angle the chair away from the desk as if the scholar left in a hurry. Hang the map just above a low cabinet and echo it on the worktop. Keep the sealed recipe scroll distinct from the decorative parchment.
- **Color and light** — Aged parchment in one candle pool, warm brown wood and a touch of muted violet in the shadows.
- **Optional** — A bound bundle of map tubes and a pair of dividers. Reserve the armillary for a grand Library if both rooms appear on the same floor.

### Barracks

*Bunkhouse • Mess Hall • Watch Room • Infirmary* · [In-game reference](AssetReview/StoneFinal/Barracks.jpg) · [Regimental art](AssetReview/Paintings/TheCommander.png) · [Timber and iron](AssetReview/GaolPolish/Talk.png) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Barracks.png)

**Rows of bed ends and personal belongings tell you people slept here.**

- **In game** — Two-tier bunks have a fixed ladder and a separate footlocker tucked under the bed or pulled out. Boots and a discarded gauntlet vary with the seed.
- **Reuse** — Straw and iron cots, tables, seating, mugs, bowls, fireplace, military banners and the Commander painting. Give the Infirmary single cots and use the existing table as the focus in the Mess Hall.
- **Layout and story** — Repeat bunks along the side walls, leaving a clear run between them. Put one pair of boots under the wrong bed. A communal table fits at one end of a larger room.
- **Color and light** — Faded blue-grey bedding and straw, dark pegs and amber light between beds. Share the Armory's heraldry at a smaller scale.
- **Shared storage** — A nearby uniform locker and cloak serve a row of beds when a wall is free. The Watch Room version has a bell.

### Armory

*Quartermaster* · [In-game reference](AssetReview/CineFinal/DoorArmory.jpg) · [Existing arms and heraldry](AssetReview/Paintings/ArmsOfTheWatch.png) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Armory.png)

**Upright steel and a deliberate gap in the weapon rack.**

- **Make first** — An empty timber rack with broad iron-bound notches and a lower blade rest. Add a low slotted shield cradle for round shields. Keep the equipment separate so one missing blade reads clearly.
- **Reuse** — Recessed armor wall, pike wall, shields, weapons, armor displays, worktable and Arms of the Watch painting. Use real pickups wherever a weapon looks available.
- **Layout and story** — Line the longest intact wall with vertical weapons. Put shield rims below and turn the inspection table across one end. Keep projecting spear points clear of the entry and player camera.
- **Color and light** — Cold steel edge highlights, browned iron and worn leather. Repeat the same faded military emblem used in the Barracks.
- **Optional** — A rolled mail shirt with gloves for the inspection table. Try the existing armor recess first before commissioning a freestanding armor stand.

### Kitchen

*Cookhouse* · [In-game reference](AssetReview/StoneFinal/KitchenLit.jpg) · [Compare the Pantry](AssetReview/MistFinal/PantryLit.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Kitchen.png)

**The hanging pot cuts a dark silhouette across a bright hearth.**

- **In game** — The crane suspends a cauldron over a separate fire, leaving the oven door accessible. Steam rises from the pot. A cutting table with cheese, candle and crockery faces the working area.
- **Reuse** — Fireplace, oven, butcher table, Pot_rack, crockery, knives, chains, cookware and fire effects. Keep the real fire and its light independent of the metal.
- **Layout and story** — Place the hearth in sight of the entrance, set the worktable to one side and leave a passage between them. A bowl and knife left beside a half-cut ingredient suggest work interrupted.
- **Color and light** — Soot-black iron against a living amber fire. Allow subdued copper and warm wood around the prep table.
- **Wash area** — A stone basin, garlic braid and basket of roots occupy a free wall near the cooking area. In tight rooms the oven and preparation space take priority.

### Pantry

*Larder • Supply Depot* · [In-game reference](AssetReview/MistFinal/PantryLit.jpg) · [Compare the Kitchen](AssetReview/StoneFinal/KitchenLit.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Pantry.png)

**Rows of sealed jars and dried food hang over narrow storage runs.**

- **Make first** — A squat clay preserve crock with a tied cloth lid, varied by glaze and fabric. Add one braided garlic string as a recognizable hanging shape.
- **Reuse** — Shelf_rottenFood, ration and pottery stock, sacks, barrels, crates, bowls and the existing chopping block. Let the Supply Depot lean more heavily on packed crates.
- **Layout and story** — Stack supplies horizontally around the edges, with a small sorting surface at the end. Hang the braid just inside the doorway. Leave a low shelf raided and crumbs leading to a crack.
- **Color and light** — Dusty clay, flax and muted olive, with a small amber light. Keep the strongest orange firelight in the Kitchen.
- **Optional** — A removable basket insert of shriveled roots or a cut cheese wheel. A split sack and tiny tracks in spilled flour can be a decal.

### Merchant Room

*Abandoned Trade Post* · [In-game reference](AssetReview/MistFinal/MerchantLit.jpg) · [Existing pan balance](AssetReview/DepthOne/Balance.png) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/MerchantRoom.png)

**A counter still divides customer and keeper, but the keeper is gone.**

- **Make first** — A low felt-lined tray with small divided compartments and a few empty impressions. Dress the existing counter with a faded cloth bearing the balance mark.
- **Reuse** — MerchantCounter, the pan balance, storage shelves, cabinets, bottles, crates and trade goods. Use a single ledger assembled from existing book props.
- **Layout and story** — Face the counter toward the entry. Keep a passage around its open end and put stock behind it. Leave one weight on the scale. The abandoned stall preserves the solitude of the campaign and introduces no vendor or currency.
- **Color and light** — A small warm lamp over blue-grey cloth and tarnished scales, with the stockroom receding into cold fog.
- **Optional** — Hang a collapsed hooded cloak on a peg behind the counter. From the door it can briefly suggest the missing merchant. A half-closed timber shutter could frame larger stalls.

### Shrine Room

*Crypt • Sanctuary furnishing variant* · [In-game reference](AssetReview/StoneFinal/ShrineWide.jpg) · [Compare the Reliquary](AssetReview/MistFinal/ReliquaryLit.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/ShrineRoom.png)

**Repeated hooded figures draw the eye toward a distant altar.**

- **Make first** — One hooded stone guardian holding a broken ring, with hands and silhouette readable from below. Fit it into a shallow niche and repeat it in pairs.
- **Reuse** — The existing altar, shrine walls, candles, stone steps, urns and chains. In the Crypt, use the existing funerary pieces and leave space for the encounter.
- **Layout and story** — Keep the center open for a procession. Face a group of figures toward the altar at the far wall. Leave one niche vacant, with only a dust outline and spent candles.
- **Color and light** — Plum haze, cool grey statues and low ivory candlelight. Reserve the binding shrine's active magic for the player's Sanctuary.
- **Optional** — A frayed altar cloth carrying the broken-ring motif. A single suspended censer can mark the most intact example.

### Reliquary

*Votive Vault* · [In-game reference](AssetReview/MistFinal/ReliquaryLit.jpg) · [Compare the Shrine](AssetReview/StoneFinal/ShrineWide.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Reliquary.png)

**An enclosed object in the center invites you to walk around it.**

- **Make first** — A small pitched-roof case with sturdy dark metal uprights, a low base and a removable cushion. Build the frame open so the relic and any glass can be added independently in Unity.
- **Reuse** — Existing low stone supports, idols, chalices, skulls, urns and candles. Share the hooded figure from the Shrine at the perimeter. Keep the Sanctuary binding model exclusive to its gameplay role.
- **Layout and story** — Set the protected object near eye level and leave walking space around the display. One broken seal or an empty recess in a side case hints at a previous theft.
- **Color and light** — Dark iron and a few worn gilt edges, a deep wine lining and close warm light in a dim red room. Keep the contents readable without excessive glass glare.
- **Optional** — A low sloping side display and a broken wax seal. In a small room use one wall display alone, with enough space to inspect it.

### Throne Room

*Royal Court* · [In-game reference](AssetReview/StoneFinal/ThroneRoomLit.jpg) · [Doorway](AssetReview/CineFinal/DoorThroneRoom.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/ThroneRoom.png)

**A long, empty approach ends at a single seat.**

- **Make first** — A repeatable floor runner with a worn center, a separate frayed end and a version fitted over the existing stair profile. This can begin as a material and placement task.
- **Reuse** — The current Throne, lion banners, paired statues, columns, existing stairs and candles. Try matched fire bowls on plinths using the existing fire effect. The composition should make the current seat feel larger.
- **Layout and story** — Align the runner, seat and far banner. Frame the approach with widely spaced pairs and leave the fighting area empty. Break the symmetry in one place with a fallen standard.
- **Color and light** — A restrained strip of oxblood under the existing teal atmosphere. Let two warm light pools catch the seat and its flanking silhouettes.
- **Optional** — One crouching gargoyle finial, placed as a pair if the existing statues leave the approach too plain. A torn banner can share the runner motif.

### Treasury

*Strong Room* · [In-game reference](AssetReview/StoneFinal/TreasuryLit.jpg) · [Doorway](AssetReview/CineFinal/DoorTreasury.jpg) · [Supplied layout](file:///C:/Users/jonat/Documents/Forgotten/Rooms/Treasury.png)

**The room is full of secured valuables, with the richest cache at the back.**

- **Make first** — An open, reinforced tray fitted to short cast ingots. Use a separate insert for the bars. Reuse the Merchant's divided tray for smaller gems and valuables.
- **Reuse** — Working chests, existing treasure, gems, goblets, shelves, guards and low stone platforms. Stage the main chest under an arch with a clear approach.
- **Layout and story** — Build up two or three groups of valuables at different heights. Retain the feeling of abundance in your reference with salvage, precious vessels and real loot. Loose coin carpets would promise an economy the game has retired.
- **Color and light** — Local golden light over small glints of metal and colored stones. Keep the shelves dark so the real pickups read first.
- **Optional** — A padded coffer insert with one empty socket. Try a reinforced lockplate on existing storage before making another large chest.

## Other procedurally generated rooms

No new model is essential for these four rooms in this pass.

- **Common Hall** — Worn, open crossing with one off-center broken pillar and cart scuffs. Reuse the stone kit and rubble. Optional wheel ruts are a decal.
- **Start** — An uncluttered arrival stair and a cool marker beyond the landing. Reuse the entrance kit and leave the arrival path clear. Keep the Well of Souls out of Depth 1.
- **Exit** — Frame the descent with the existing horned arch, stairs, lever and portcullis where applicable. Preserve the distinct walk into Sanctuary at the end of Depth 1. A visible counterweight is optional.
- **Chest Vault** — One accessible, working chest in a tight space. Reuse the storage kit and keep the lid clear. Optional cut rope and packing straw suggest a hidden shipment.

### Abandoned Garrison

**Requested Tripo3D assets for the next art pass** · A fighting position overrun and left to decay. Keep worn wood, dull iron and faded military colours close to the Barracks kit.

| Piece | Use |
|---|---|
| Broken timber barricade with one collapsed end | Lean against a wall or pillar. Keep under 2.4 m wide within a 3 m bay. Leave doorways and the centre lane clear. |
| Split round shield and battered shield with a missing section | Prop a shield against the barricade or leave it face down among the splinters. |
| Broken sword and snapped spear | Keep the detached pieces close, with blunt or jagged breaks that distinguish them from equipment drops. |
| Smashed bench, overturned table with a broken leg, shattered stool | Place one group where defenders would have dragged furniture across the room. Leave usable loot visible. |

Keep the pieces separate for seeded arrangements. Use the existing military props until the damaged variants are supplied.

## Related spaces

- **Prison** — Bar shadows, straw cots and scratched tally marks. Use the existing furniture and reserve open space for the finger bone, grate and lever.
- **Sanctuary** — Keep the binding shrine, Hooded Flame mural, greenery and restoration landmarks unique. Reuse the current arrangement and keep the player's custom layout intact.
- **Cavern** — Irregular natural edges, wet stone, fungi and drips. Keep the view into the cave free of straight furniture silhouettes. A flowstone edge is optional.

## Suggested production order

### 01 / Match the shelf

Start with one low, finished-on-both-sides Library bookcase. Use the in-game shelf close-up and its base color texture as the finish references. Borrow the aisle arrangement from the supplied Library. Show it alone at three-quarter view on white under neutral light when image work resumes.

### 02 / Test a small Library

Use existing perimeter stacks, ladder, painting, lamp and reading table with one new low shelf. Try both Reading Room and Apothecary layouts. Check the view from the entry, the first turn and the recipe pickup. Compare against an existing shelf by torchlight and in cool fog.

### 03 / Spend on the silhouette

If it still reads as a generic storeroom, add the pointed shelf surround or ladder hooks. For a large Library choose the raised desk and armillary first. Reserve a roughly 2.1 m diameter wooden bookwheel for a rare alternate layout with clear space around its supports.

### 04 / Expand by contrast

Test the Study with the shared map artwork, then tackle the bunk and rack, the hearth and crocks, the effigy and relic case. Finish with the Merchant, Treasury and Throne Room using the shared tray, cloth and existing set pieces.

## Checklist for future Tripo references

- Pick a comparable object from a game capture and its actual base color. Take the silhouette or arrangement from the concept.
- Show one complete object per white-background image with soft neutral lighting. Leave clear margins, visible feet and an unobstructed view of the functional side. Keep separate pickups and effects out of the image.
- Record target dimensions, mounting face, moving parts and pivot beside each image. Finish both sides of exposed pieces. Keep wall pieces inside their bay.
- Check the imported object beside its older counterpart with the dungeon shader, near and from a doorway, in warm and cool lighting. Check readability with the nearest torch extinguished.
- Verify small and large generated layouts, including a corner, a doorway, a pit edge and any secret passage. Remove optional furniture before shrinking props below believable character scale.

## Project references

[Room types](Assets/Scripts/Generation/DepthProfile.cs) · [Room styling](Assets/_Settings/RoomStyle.asset) · [Furnishing sets](Assets/_Settings/PropSets/Furnishings) · [Grid size](Assets/Scripts/Rendering/DungeonVisualizer.cs) · [Kit alignment](Assets/Scripts/Rendering/DungeonKitPlacer.cs) · [Prop placement](Assets/Scripts/Placement/RoomPropPlacer.cs) · [Dungeon shader](Assets/Shaders/ToonLit.shader)

The visual guide links to the original supplied room PNGs in Documents/Forgotten/Rooms and to the captures stored in AssetReview. It uses the existing files directly.

