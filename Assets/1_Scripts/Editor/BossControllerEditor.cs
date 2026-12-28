#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BossController))]
public class BossControllerEditor : Editor
{
    private const string PhasesPropName = "phases";
    private const string PatternsPropName = "patterns";
    private const float AddPatternRowHeight = 24f;
    private const float MinButtonWidthGuess = 92f;
    private const float InspectorWidthSlack = 72f;
    private const float MaxAddPatternViewport = 400f;

    private readonly Dictionary<int, Vector2> phaseScrollPositions = new Dictionary<int, Vector2>();
    private readonly Dictionary<int, bool> phaseAddFoldouts = new Dictionary<int, bool>();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty prop = serializedObject.GetIterator();
        bool enterChildren = true;
        while (prop.NextVisible(enterChildren))
        {
            enterChildren = false;

            if (prop.propertyPath == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(prop);
                continue;
            }

            if (prop.name == PhasesPropName)
            {
                DrawPhasesList(prop);
            }
            else
            {
                EditorGUILayout.PropertyField(prop, true);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawPhasesList(SerializedProperty phasesProp)
    {
        phasesProp.isExpanded = EditorGUILayout.Foldout(phasesProp.isExpanded, "Phases", true);
        if (!phasesProp.isExpanded) return;

        EditorGUI.indentLevel++;

        for (int p = 0; p < phasesProp.arraySize; p++)
        {
            SerializedProperty phaseProp = phasesProp.GetArrayElementAtIndex(p);
            SerializedProperty hpThreshProp = phaseProp.FindPropertyRelative("hpThreshold");
            float hpVal = hpThreshProp != null ? hpThreshProp.floatValue : 1f;
            string phaseLabel = $"Phase {p} — HP ≤ {hpVal * 100f:F0}%";

            EditorGUILayout.BeginHorizontal();
            phaseProp.isExpanded = EditorGUILayout.Foldout(phaseProp.isExpanded, phaseLabel, true);

            if (GUILayout.Button("▲", GUILayout.Width(22)) && p > 0)
                phasesProp.MoveArrayElement(p, p - 1);
            if (GUILayout.Button("▼", GUILayout.Width(22)) && p < phasesProp.arraySize - 1)
                phasesProp.MoveArrayElement(p, p + 1);
            if (GUILayout.Button("X", GUILayout.Width(22)))
            {
                phasesProp.DeleteArrayElementAtIndex(p);
                EditorGUILayout.EndHorizontal();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (!phaseProp.isExpanded) continue;

            EditorGUI.indentLevel++;

            // 페이즈 기본 설정 필드들
            DrawPhaseFields(phaseProp);

            // 패턴 리스트
            SerializedProperty patternsProp = phaseProp.FindPropertyRelative(PatternsPropName);
            if (patternsProp != null)
            {
                DrawPatternsList(patternsProp, p);
                DrawAddButtons(patternsProp, p);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        if (GUILayout.Button("+ Add Phase"))
        {
            phasesProp.arraySize++;
        }

        EditorGUI.indentLevel--;
    }

    private static void DrawPhaseFields(SerializedProperty phaseProp)
    {
        string[] fieldNames = { "hpThreshold", "transitionDelay", "patternCooldown", "crackMaintainTime", "selectionMode" };
        foreach (string name in fieldNames)
        {
            SerializedProperty field = phaseProp.FindPropertyRelative(name);
            if (field != null)
                EditorGUILayout.PropertyField(field);
        }
    }

    private static void DrawPatternsList(SerializedProperty listProp, int phaseIndex)
    {
        listProp.isExpanded = EditorGUILayout.Foldout(listProp.isExpanded,
            $"Patterns ({listProp.arraySize})", true);
        if (!listProp.isExpanded) return;

        EditorGUI.indentLevel++;

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            string typeLabel = GetManagedReferenceTypeLabel(element);
            string header = $"[{i}] {typeLabel}";

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(element, new GUIContent(header), true);

            if (GUILayout.Button("▲", GUILayout.Width(22)) && i > 0)
                listProp.MoveArrayElement(i, i - 1);
            if (GUILayout.Button("▼", GUILayout.Width(22)) && i < listProp.arraySize - 1)
                listProp.MoveArrayElement(i, i + 1);
            if (GUILayout.Button("X", GUILayout.Width(22)))
            {
                listProp.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUI.indentLevel--;
    }

    private static string GetManagedReferenceTypeLabel(SerializedProperty element)
    {
        if (element.propertyType != SerializedPropertyType.ManagedReference)
            return element.displayName;

        string fullTypeName = element.managedReferenceFullTypename;
        if (string.IsNullOrEmpty(fullTypeName))
            return "(null)";

        int spaceIdx = fullTypeName.IndexOf(' ');
        string typeOnly = spaceIdx >= 0 ? fullTypeName.Substring(spaceIdx + 1) : fullTypeName;
        int dotIdx = typeOnly.LastIndexOf('.');
        string shortName = dotIdx >= 0 ? typeOnly.Substring(dotIdx + 1) : typeOnly;
        return ObjectNames.NicifyVariableName(shortName);
    }

    private void DrawAddButtons(SerializedProperty listProp, int phaseIndex)
    {
        if (!phaseAddFoldouts.ContainsKey(phaseIndex))
            phaseAddFoldouts[phaseIndex] = false;

        phaseAddFoldouts[phaseIndex] = EditorGUILayout.Foldout(
            phaseAddFoldouts[phaseIndex], "Add Pattern…", true);
        if (!phaseAddFoldouts[phaseIndex]) return;

        var patternTypes = TypeCache.GetTypesDerivedFrom<IBossPattern>()
            .Where(t => !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null)
            .ToList();

        if (patternTypes.Count == 0)
        {
            EditorGUILayout.HelpBox("추가할 IBossPattern 파생 타입이 없습니다.", MessageType.Info);
            return;
        }

        EditorGUI.indentLevel++;

        float usableWidth = Mathf.Max(160f, EditorGUIUtility.currentViewWidth - InspectorWidthSlack);
        int columns = Mathf.Max(1, Mathf.FloorToInt(usableWidth / MinButtonWidthGuess));
        int rows = Mathf.CeilToInt(patternTypes.Count / (float)columns);
        float contentHeight = rows * AddPatternRowHeight + 8f;
        float viewportHeight = Mathf.Min(contentHeight, MaxAddPatternViewport);

        if (!phaseScrollPositions.ContainsKey(phaseIndex))
            phaseScrollPositions[phaseIndex] = Vector2.zero;

        phaseScrollPositions[phaseIndex] = EditorGUILayout.BeginScrollView(
            phaseScrollPositions[phaseIndex],
            GUILayout.Height(viewportHeight));

        for (int i = 0; i < patternTypes.Count; i += columns)
        {
            EditorGUILayout.BeginHorizontal();
            for (int c = 0; c < columns && i + c < patternTypes.Count; c++)
            {
                Type type = patternTypes[i + c];
                string label = ObjectNames.NicifyVariableName(type.Name);
                if (GUILayout.Button(new GUIContent(label, type.FullName),
                    GUILayout.MinHeight(AddPatternRowHeight - 2f),
                    GUILayout.ExpandWidth(true)))
                {
                    int idx = listProp.arraySize;
                    listProp.arraySize++;
                    listProp.GetArrayElementAtIndex(idx).managedReferenceValue =
                        Activator.CreateInstance(type);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
        EditorGUI.indentLevel--;
    }
}
#endif
