using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Inspector drawer for PropSet entries: a summary foldout header
    /// ("Throne — Feature · Back Center") instead of "Element N", bold section
    /// headers, and only the fields that apply to the chosen anchor (Feature
    /// entries don't show scatter density, scatter entries don't show wall
    /// sides, wallGap only appears when a snap uses it, etc). Pure editor UX;
    /// the serialized data is untouched.
    /// </summary>
    [CustomPropertyDrawer(typeof(PropSet.PropEntry))]
    public class PropSetEntryDrawer : PropertyDrawer
    {
        const float Pad = 2f;
        const float HeaderGap = 6f;

        // A yielded token starting with '§' is a bold section header, not a
        // serialized field. Keeps VisibleFields the single source of truth for
        // both layout and height.
        static bool IsHeader(string s) => s.Length > 0 && s[0] == '§';

        /// <summary>
        /// Sub-cell packing, and the OWNER of `sharesTile` for the two scatter anchors — that
        /// flag is the gate (`DecorPacking.Engaged`), so it belongs beside what it gates rather
        /// than up under Snapping where the relationship is invisible.
        ///
        /// The three dials stay hidden until the gate is on, since they would otherwise
        /// advertise settings that do nothing — but the SECTION is always drawn, so a fresh
        /// entry shows a Packing heading with the checkbox that opens it.
        ///
        /// Shared by the FloorScatter and CeilingHung cases rather than written out twice: the
        /// two paths already drifted once over which snapping fields they show, and an
        /// unregistered field does not appear in the inspector AT ALL, with no error.
        /// </summary>
        static IEnumerable<string> PackingFields(SerializedProperty prop)
        {
            bool shares = prop.FindPropertyRelative("sharesTile").boolValue;
            var tier = (PropTier)prop.FindPropertyRelative("tier").enumValueIndex;
            bool decor = tier == PropTier.StaticDecor;

            // THE SECTION IS ALWAYS PRESENT AND `sharesTile` LIVES INSIDE IT. It used to sit
            // under Snapping with the packing fields hidden behind it, which meant a new
            // FloorScatter entry showed no Packing section at all and nothing said that a
            // checkbox named "Shares Tile" was the way to reveal one — field-reported as the
            // options simply not being there. §12's rule: the fix for a setting that looks
            // absent is to make it announce itself, not to document it harder.
            yield return shares && !decor
                ? $"§Packing  —  INACTIVE: tier is {tier}, and packing is Static Decor only"
                : "§Packing";
            yield return "sharesTile";
            if (!shares || !decor) yield break;
            yield return "itemsPerCell";
            yield return "clearanceRadius";
            yield return "packingAttempts";
        }

        static IEnumerable<string> VisibleFields(SerializedProperty prop)
        {
            yield return "label";
            yield return "prefabs";
            yield return "anchor";
            yield return "tier";
            // Above the switch because it applies to EVERY anchor — it is a property of the
            // room rather than of how the prop is placed in it. Registered here rather than
            // per-case for the same reason, so a new anchor cannot forget it.
            yield return "minRoomHeightCells";
            yield return "avoidEntranceCell";

            var anchor = (PropAnchor)prop.FindPropertyRelative("anchor").enumValueIndex;
            bool guaranteed = prop.FindPropertyRelative("guaranteed").boolValue;
            bool insideCorner = prop.FindPropertyRelative("snapToInsideCorner").boolValue;

            switch (anchor)
            {
                case PropAnchor.Feature:
                    yield return "§Position";
                    yield return "featurePositionMode";
                    if ((FeaturePositionMode)prop.FindPropertyRelative("featurePositionMode").enumValueIndex
                        == FeaturePositionMode.WallSide)
                    {
                        yield return "featureWallSide";
                        yield return "featureSpot";
                        yield return "snapToWall";
                        if (prop.FindPropertyRelative("snapToWall").boolValue) yield return "wallGap";
                    }
                    yield return "§Orientation";
                    yield return "featureFacing";
                    yield return "featureYaw";
                    yield return "§Spacing";
                    yield return "minSpacing";
                    break;

                case PropAnchor.NearPropAsset:
                    yield return "§Host";
                    yield return "hostLabel";
                    yield return "companionLayout";
                    var layout = (CompanionLayout)prop.FindPropertyRelative("companionLayout").enumValueIndex;
                    if (layout == CompanionLayout.Adjacent) yield return "flankHost";
                    if (layout == CompanionLayout.WallStation) yield return "wallGap";
                    yield return "chancePerHost";
                    yield return "§Placement";
                    yield return "yawRange";
                    yield return "subCellJitter";
                    yield return "minSpacing";
                    yield return "sharesTile";
                    break;

                case PropAnchor.NearWallAsset:
                    yield return "§Host";
                    yield return "hostLabel";     // matches WallAsset.featureLabel
                    yield return "chancePerHost";
                    yield return "§Placement";
                    yield return "wallGap";       // distance off the wall
                    yield return "subCellJitter"; // lateral along the wall
                    yield return "yawRange";
                    yield return "minSpacing";
                    yield return "sharesTile";
                    break;

                case PropAnchor.CeilingHung:
                {
                    yield return "§Count";
                    yield return "guaranteed";
                    if (guaranteed) yield return "count";
                    else { yield return "chancePerCell"; yield return "maxPerRoom"; }

                    yield return "§Layout";
                    yield return "ceilingLayout";
                    bool grid = (CeilingLayout)prop.FindPropertyRelative("ceilingLayout").enumValueIndex == CeilingLayout.Grid;
                    if (grid) yield return "gridStride";

                    yield return "§Where";
                    yield return "preferredZones";
                    yield return "allowCenter";
                    yield return "facing";
                    yield return "yawRange";

                    bool ceilCorner = !grid && insideCorner;
                    yield return "§Snapping";
                    if (!grid)
                    {
                        yield return "snapToInsideCorner";
                        if (!ceilCorner) yield return "snapToCeilingWall";
                        if (ceilCorner || prop.FindPropertyRelative("snapToCeilingWall").boolValue) yield return "wallGap";
                    }
                    if (!ceilCorner) yield return "subCellJitter"; // corner ignores jitter
                    foreach (var f in PackingFields(prop)) yield return f; // owns sharesTile
                    break;
                }

                case PropAnchor.WallMounted:
                    yield return "varyModels";
                    yield return "§Count";
                    yield return "guaranteed";
                    if (guaranteed) yield return "count";
                    else { yield return "chancePerCell"; yield return "maxPerRoom"; }

                    yield return "§Mount";
                    yield return "clearAboveFurniture";
                    yield return "mountHeight";
                    yield return "mountHeightJitter";
                    yield return "wallGap";       // distance off the wall face
                    yield return "subCellJitter"; // lateral spread along the wall
                    yield return "yawRange";      // narrow — variation on the out-from-wall facing
                    break;

                default: // FloorScatter
                    yield return "varyModels";
                    yield return "§Count";
                    yield return "guaranteed";
                    if (guaranteed) yield return "count";
                    else { yield return "chancePerCell"; yield return "maxPerRoom"; }

                    yield return "§Where";
                    yield return "preferredZones";
                    yield return "allowCenter";
                    yield return "facing";
                    yield return "yawRange";

                    yield return "§Snapping";
                    yield return "snapToInsideCorner";
                    if (!insideCorner) yield return "snapToWall";
                    if (!insideCorner && prop.FindPropertyRelative("snapToWall").boolValue) yield return "wallRun";
                    if (!insideCorner && prop.FindPropertyRelative("snapToWall").boolValue) yield return "needsClearWall";
                    if (insideCorner || prop.FindPropertyRelative("snapToWall").boolValue) yield return "wallGap";
                    if (!insideCorner) yield return "subCellJitter"; // corner ignores jitter
                    yield return "minSpacing";
                    foreach (var f in PackingFields(prop)) yield return f; // owns sharesTile
                    break;
            }

            // Per-room emissive tint — AFTER the switch, so it applies to every anchor. A
            // glow can belong to a ceiling chandelier, a wall sconce, a floor candle or a
            // socket child alike, and there is nothing anchor-specific about recolouring it.
            yield return "§Tint";
            yield return "tintToRoomPalette";
            if (prop.FindPropertyRelative("tintToRoomPalette").boolValue)
            {
                yield return "tintMaterial";
                yield return "tintIntensity";
            }
        }

        /// <summary>Packing state in the collapsed summary — otherwise the only way to tell a
        /// packed entry from an ordinary one is to expand it.</summary>
        static string PackLabel(SerializedProperty prop)
        {
            if (!prop.FindPropertyRelative("sharesTile").boolValue) return "";
            // A collider tier with sharesTile on keeps the ORIGINAL meaning — no arbitration —
            // so calling it "packed" in the summary would misreport it at a glance, which is
            // the one thing a collapsed label must not do.
            if ((PropTier)prop.FindPropertyRelative("tier").enumValueIndex != PropTier.StaticDecor)
                return " · shares tile";
            var n = prop.FindPropertyRelative("itemsPerCell").vector2IntValue;
            int lo = Mathf.Max(1, n.x), hi = Mathf.Max(lo, n.y);
            if (hi <= 1) return " · packed";
            return lo == hi ? $" · packed ×{hi}" : $" · packed ×{lo}-{hi}";
        }

        static string Header(SerializedProperty prop)
        {
            string name = prop.FindPropertyRelative("label").stringValue;
            if (string.IsNullOrEmpty(name))
            {
                var prefabs = prop.FindPropertyRelative("prefabs");
                name = prefabs.arraySize > 0 && prefabs.GetArrayElementAtIndex(0).objectReferenceValue != null
                    ? prefabs.GetArrayElementAtIndex(0).objectReferenceValue.name
                    : "(empty)";
            }

            var anchor = (PropAnchor)prop.FindPropertyRelative("anchor").enumValueIndex;
            string detail;
            switch (anchor)
            {
                case PropAnchor.Feature:
                    var mode = (FeaturePositionMode)prop.FindPropertyRelative("featurePositionMode").enumValueIndex;
                    detail = mode == FeaturePositionMode.RoomCenter
                        ? "Feature · room center"
                        : $"Feature · {(FeatureWallSide)prop.FindPropertyRelative("featureWallSide").enumValueIndex} " +
                          $"{(FeatureSpot)prop.FindPropertyRelative("featureSpot").enumValueIndex}";
                    break;
                case PropAnchor.CeilingHung:
                    if ((CeilingLayout)prop.FindPropertyRelative("ceilingLayout").enumValueIndex == CeilingLayout.Grid)
                        detail = $"Ceiling · grid ÷{prop.FindPropertyRelative("gridStride").intValue}";
                    else if (prop.FindPropertyRelative("snapToInsideCorner").boolValue)
                        detail = "Ceiling · inside corner";
                    else
                        detail = prop.FindPropertyRelative("snapToCeilingWall").boolValue ? "Ceiling · wall" : "Ceiling";
                    detail += PackLabel(prop);
                    break;
                case PropAnchor.WallMounted:
                    detail = $"Wall-mounted · {prop.FindPropertyRelative("mountHeight").floatValue:0.#}m";
                    break;
                case PropAnchor.NearPropAsset:
                    string hl = prop.FindPropertyRelative("hostLabel").stringValue;
                    detail = $"Near prop · {(string.IsNullOrEmpty(hl) ? "(no host)" : hl)}";
                    break;
                case PropAnchor.NearWallAsset:
                    string wl = prop.FindPropertyRelative("hostLabel").stringValue;
                    detail = $"Near wall · {(string.IsNullOrEmpty(wl) ? "(no host)" : wl)}";
                    break;
                default:
                    string zones = ZonesLabel(prop.FindPropertyRelative("preferredZones").intValue);
                    string corner = prop.FindPropertyRelative("snapToInsideCorner").boolValue ? " · corner" : "";
                    detail = prop.FindPropertyRelative("guaranteed").boolValue
                        ? $"Scatter ×{prop.FindPropertyRelative("count").intValue} · {zones}{corner}"
                        : $"Scatter · {zones}{corner}";
                    detail += PackLabel(prop);
                    break;
            }
            return $"{name}  —  {detail}";
        }

        static string ZonesLabel(int mask)
        {
            if (mask == 0) return "no zone";
            if (mask == (int)RoomZoneMask.Perimeter) return "Perimeter";
            var parts = new List<string>();
            foreach (RoomZone z in System.Enum.GetValues(typeof(RoomZone)))
                if ((mask & (1 << (int)z)) != 0) parts.Add(z.ToString());
            return string.Join("+", parts);
        }

        public override void OnGUI(Rect position, SerializedProperty prop, GUIContent label)
        {
            var headerRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            prop.isExpanded = EditorGUI.Foldout(headerRect, prop.isExpanded, Header(prop), true);
            if (!prop.isExpanded) return;

            EditorGUI.indentLevel++;
            float line = EditorGUIUtility.singleLineHeight;
            float y = position.y + line + Pad;
            foreach (var name in VisibleFields(prop))
            {
                if (IsHeader(name))
                {
                    y += HeaderGap;
                    EditorGUI.LabelField(new Rect(position.x, y, position.width, line), name.Substring(1), EditorStyles.boldLabel);
                    y += line + Pad;
                }
                else
                {
                    var p = prop.FindPropertyRelative(name);
                    float h = EditorGUI.GetPropertyHeight(p, true);
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), p, true);
                    y += h + Pad;
                }
            }
            EditorGUI.indentLevel--;
        }

        public override float GetPropertyHeight(SerializedProperty prop, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float h = line;
            if (!prop.isExpanded) return h;
            foreach (var name in VisibleFields(prop))
                h += IsHeader(name) ? HeaderGap + line + Pad
                                    : EditorGUI.GetPropertyHeight(prop.FindPropertyRelative(name), true) + Pad;
            return h;
        }
    }
}
