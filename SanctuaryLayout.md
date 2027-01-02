# Rearranging Sanctuary

1. In Unity, choose **Tools → Forgotten → Sanctuary → Open Layout**. You can also open [SanctuaryLayout.unity](Assets/Scenes/SanctuaryLayout.unity) in the Project window.
2. Click a prop in the Scene view or expand a group in the Hierarchy. Press **F** to focus, **W** to move, **E** to rotate or **R** to scale. Use **Pivot** mode to turn a prop around its base. For furniture, use the green Y rotation ring and scale uniformly. Multi-selection works.
3. Choose **Check Layout** to check for common mistakes. Keep the cyan travel areas and routes to the workstations open. The guides mark approximate clearances. Check for overlap with walls and other furniture by eye.
4. Press **Ctrl+S** to save the scene and publish the placement changes to the game. Use **Save and Open Dungeon** to return to the procedural scene. You can also start from MainMenu as usual.

## Working in the scene

- **Top View** hides the upper walls and roof for placement. **Aisle View** restores the vault and puts the Scene camera inside the hall. Use the Scene lighting toggle if a corner is too dark.
- **Show Travel Clearances** switches the guides on or off. They never appear in gameplay.
- **Reset Selected** restores just the selected items to the original positions, rotations, scales and visibility. **Ctrl+Z** undoes changes. Save again after an undo to update the game.
- **Workshops** contains two rooms off the west aisle. The first arch from the entrance leads to the forge, anvil, workbench and trough. The second opens onto the alchemy table, assayer’s desk and enchanting altar. The center aisle between the pews leads directly to the binding stone. The anvil and furnace can move independently. Attachments such as the desk candle and scales move together with the parent.
- **Furnishings** contains the storage chest and dry spring. **Shrine** contains the binding stone and two statues. The binding stone carries the two steps and funeral altar as a group. Keep its pivot on the upper landing (0.36 m above the nave floor). Keep the spring against a wall and leave room to stand in front of the shrine and open the chest.
- **Garden**, **Ivy**, **Lighting** and **Ruins** contain optional decorations. Untick a decoration's GameObject in the Inspector to hide it in gameplay. The eye icon only affects your editor view.
- The walls, floor, load-bearing columns, exits, arrival and portal positions are fixed. The scene is a placement reference. Use the generated dungeon to test interactions, collision, animated effects and gameplay lighting.

## Adding and removing props

1. Choose **Tools → Forgotten → Sanctuary → Dungeon Props**. Dock the palette next to the Scene view and use **Top View** for the easiest placement.
2. Search by name or pick a category. Drag a thumbnail to the floor in Scene view or click it to place the prop near the centre of the view. The new prop is selected under **Dungeon props**. Use **W** to raise it onto a table, wall or beam.
3. Select a decoration and press **Ctrl+D** to duplicate it. The copy starts in the same place, so move it before saving. **Delete** removes the selected prop. **Ctrl+Z** undoes a change. If you might want an original decoration back after closing Unity, untick its GameObject instead of deleting it.
4. Use **Check Layout**, then **Ctrl+S**. Keep the whole prop together, either under a layout group or at the scene root. A copy retains its model even if you remove the original.

The garden, ivy, chandeliers, ruins, watchman statues and all palette props can be duplicated and deleted. Keep exactly one of each workshop, the stash, the spring and the binding stone. You can move those freely. For another decorative table or chest, use the palette.

Palette props use the dungeon art as scenery. They don't spawn loot, run interaction scripts or add lights. Hover over a thumbnail to see whether the prop blocks movement. Solid props use a simple box you can disable by unticking **Box Collider** in the Inspector. Duplicate an existing Sanctuary chandelier to include its light.

## Saving and sharing

Use the palette for new models. Raw Project assets, nested prop groups and edits to internal meshes are unsupported. Critical errors keep the previous valid gameplay layout but Unity still saves the authoring scene. Undo the problem and save again. Warnings flag possible overlaps and still allow publishing.

The source scene is `Assets/Scenes/SanctuaryLayout.unity`. Its editor-only artwork is in `Assets/Editor/SanctuaryPreview.asset`. The generated `Assets/Resources/SanctuaryLayout.asset` stores changes relative to the procedural defaults. Keep both scene and data asset together in source control. The scene stays out of the game build. Saved changes apply next time the room is generated and carry across seeds, including the view through the recall portal. Rebuild a standalone player to include later edits.

The editor integration uses Unity's native Scene view and Inspector. Implementation references for Unity 6000.5 include SelectionBaseAttribute, EditorSceneManager.OpenScene and sceneSaved, SceneVisibilityManager.DisablePicking and Hide, SceneView.LookAt, Undo.RecordObjects, and AssetDatabase.SaveAssetIfDirty.

### Prop editor notes

The [dockable palette](Assets/Editor/SanctuaryPropWindow.cs) uses Unity's native IMGUI controls, matching the project's editor tools. Its [catalog](Assets/Editor/SanctuaryProps.cs) supplies decorative models. The [placement marker](Assets/Scripts/Campaign/SanctuaryPlacement.cs) keeps each model together. The [exporter](Assets/Editor/SanctuaryLayoutEditor.cs) publishes edits to the [runtime layout](Assets/Scripts/Campaign/SanctuaryLayout.cs) used by [the cathedral generator](Assets/Scripts/Campaign/CampaignCathedral.cs).

The Unity 6000.5 references for this extension include Editor Windows, IMGUI Controls, IMGUI Layout Modes, Customize IMGUI Controls, Undo.RegisterCreatedObjectUndo, DragAndDrop.StartDrag, DragAndDrop.AcceptDrag, HandleUtility.GUIPointToWorldRay and SceneView.pivot. The project uses its existing Unity packages.

The editor checks covered placement, undo and redo, deleting a duplicate, reloading a saved scene, collision and decorative copies without gameplay scripts. A first thumbnail review exposed sideways furniture. The revised renderer uses the models' placement rotations and larger previews. The [wide palette](AssetReview/SanctuaryLayout/DungeonProps.png) shows the furniture upright and the [narrow search](AssetReview/SanctuaryLayout/FindRubble.png) shows all four rubble options.

## Chapel playtest

Run the development build with `-depthReview -storyReview -chapelReview` for a disposable bound save. The check captures the nave and workshop views, checks both doorways with a player-sized capsule, walks the altar steps in both directions, checks the binding target from the front, verifies refuge coverage and counts the five workshop actions. Use the Editor for rendered captures in `Logs/ChapelReview`. Check the working stations individually in a campaign after restoring their tools.
