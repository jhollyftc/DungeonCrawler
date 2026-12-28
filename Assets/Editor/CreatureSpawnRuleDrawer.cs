using UnityEditor;
using UnityEngine;
using DungeonGen;

[CustomPropertyDrawer(typeof(CreatureSpawnRule))]
public sealed class CreatureSpawnRuleDrawer : PropertyDrawer
{
    static float Row=>EditorGUIUtility.singleLineHeight+EditorGUIUtility.standardVerticalSpacing;
    public override float GetPropertyHeight(SerializedProperty p,GUIContent label)
        => Row*(p.isExpanded?(p.FindPropertyRelative("groupLimit").intValue==1?7:8):1);

    public override void OnGUI(Rect rect,SerializedProperty p,GUIContent label)
    {
        EditorGUI.BeginProperty(rect,label,p);
        var active=p.FindPropertyRelative("overrideDefaults");
        var min=p.FindPropertyRelative("minimum");
        var max=p.FindPropertyRelative("maximum");
        var chance=p.FindPropertyRelative("probability");
        var group=p.FindPropertyRelative("groupSize");
        int limit=p.FindPropertyRelative("groupLimit").intValue;
        var line=new Rect(rect.x,rect.y,rect.width,EditorGUIUtility.singleLineHeight);
        string summary=!active.boolValue?"Auto":max.intValue==0?"Disabled":$"{min.intValue}–{max.intValue}   {chance.floatValue:P0}";
        p.isExpanded=EditorGUI.Foldout(line,p.isExpanded,label.text+"     "+summary,true);
        if(p.isExpanded)
        {
            EditorGUI.indentLevel++;
            line.y+=Row;
            EditorGUI.PropertyField(line,active);
            using(new EditorGUI.DisabledScope(!active.boolValue))
            {
                line.y+=Row;
                EditorGUI.BeginChangeCheck();
                EditorGUI.PropertyField(line,min);
                if(EditorGUI.EndChangeCheck() && min.intValue>max.intValue)max.intValue=min.intValue;
                line.y+=Row;
                EditorGUI.BeginChangeCheck();
                EditorGUI.PropertyField(line,max);
                if(EditorGUI.EndChangeCheck() && min.intValue>max.intValue)min.intValue=max.intValue;
                line.y+=Row;
                EditorGUI.Slider(line,chance,0,1,new GUIContent("Spawn Probability",chance.tooltip));
                if(limit!=1)
                {
                    line.y+=Row;
                    EditorGUI.IntSlider(line,group,1,limit,new GUIContent(limit==4?"Vines per Wall":"Group Size",group.tooltip));
                }
            }
            line.y+=Row;
            line.height=Row*2;
            EditorGUI.HelpBox(EditorGUI.IndentedRect(line),!active.boolValue?
                "Auto uses the existing dungeon settings. Enable Override Defaults to customize this type.":
                "Minimum first, then roll for extra groups. Depth, budget and valid sites still apply.",MessageType.None);
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }
}
