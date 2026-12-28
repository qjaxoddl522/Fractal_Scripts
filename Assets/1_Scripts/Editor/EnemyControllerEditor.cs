#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// EnemyController의 Patterns([SerializeReference] List<IEnemyPattern>)에
// 버튼으로 패턴 타입을 추가할 수 있게 해주는 커스텀 에디터.
[CustomEditor(typeof(EnemyController))]
public class EnemyControllerEditor : Editor
{
    private const string PatternsPropName = "patterns";
    private const float AddPatternRowHeight = 24f;
    private const float MinAddPatternViewport = 40f;
    private const float MaxAddPatternViewport = 640f;
    private const float MaxAddPatternViewportScreenFraction = 0.5f;
    private const float MinButtonWidthGuess = 92f;
    private const float InspectorWidthSlack = 72f;

    private Vector2 addPatternScroll;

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

            if (prop.name == PatternsPropName)
            {
                DrawPatternsList(prop);
                DrawAddButtons(prop);
            }
            else
            {
                EditorGUILayout.PropertyField(prop, true);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    // [SerializeReference] 리스트는 기본 인스펙터에서 "Element 0"로만 표시되어
    // 어떤 패턴이 들어갔는지 구분되지 않는다. 각 요소의 managedReferenceValue
    // 실제 타입 이름을 라벨로 사용해 수동으로 그린다.
    private void DrawPatternsList(SerializedProperty listProp)
    {
        listProp.isExpanded = EditorGUILayout.Foldout(listProp.isExpanded, listProp.displayName, true);
        if (!listProp.isExpanded) return;

        EditorGUI.indentLevel++;

        int newSize = EditorGUILayout.DelayedIntField("Size", listProp.arraySize);
        if (newSize != listProp.arraySize && newSize >= 0)
        {
            listProp.arraySize = newSize;
        }

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            string typeLabel = GetManagedReferenceTypeLabel(element);
            string header = $"[{i}] {typeLabel}";

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(element, new GUIContent(header), true);

            if (GUILayout.Button("▲", GUILayout.Width(22)) && i > 0)
            {
                listProp.MoveArrayElement(i, i - 1);
            }
            if (GUILayout.Button("▼", GUILayout.Width(22)) && i < listProp.arraySize - 1)
            {
                listProp.MoveArrayElement(i, i + 1);
            }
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
        {
            return element.displayName;
        }

        string fullTypeName = element.managedReferenceFullTypename;
        if (string.IsNullOrEmpty(fullTypeName))
        {
            return "(null)";
        }

        int spaceIdx = fullTypeName.IndexOf(' ');
        string typeOnly = spaceIdx >= 0 ? fullTypeName.Substring(spaceIdx + 1) : fullTypeName;
        int dotIdx = typeOnly.LastIndexOf('.');
        string shortName = dotIdx >= 0 ? typeOnly.Substring(dotIdx + 1) : typeOnly;
        return ObjectNames.NicifyVariableName(shortName);
    }

    private void DrawAddButtons(SerializedProperty listProp)
    {
        // [핵심 변경] IBossPattern 대신 IEnemyPattern을 찾습니다.
        var patternTypes = TypeCache.GetTypesDerivedFrom<IEnemyPattern>()
            .Where(t => !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null)
            .ToList();

        EditorGUI.indentLevel++;
        EditorGUILayout.LabelField($"Add Pattern ({patternTypes.Count})");

        if (patternTypes.Count == 0)
        {
            EditorGUILayout.HelpBox("추가할 IEnemyPattern 파생 타입이 없습니다.", MessageType.Info);
            EditorGUI.indentLevel--;
            return;
        }

        float usableWidth = Mathf.Max(160f, EditorGUIUtility.currentViewWidth - InspectorWidthSlack);
        int columns = Mathf.Max(1, Mathf.FloorToInt(usableWidth / MinButtonWidthGuess));
        int rows = Mathf.CeilToInt(patternTypes.Count / (float)columns);
        float contentHeight = rows * AddPatternRowHeight + 8f;
        float viewportCap = Mathf.Min(MaxAddPatternViewport, Screen.height * MaxAddPatternViewportScreenFraction);
        float viewportHeight = Mathf.Clamp(contentHeight, MinAddPatternViewport, viewportCap);

        addPatternScroll = EditorGUILayout.BeginScrollView(
            addPatternScroll,
            GUILayout.Height(viewportHeight));

        for (int i = 0; i < patternTypes.Count; i += columns)
        {
            EditorGUILayout.BeginHorizontal();
            for (int c = 0; c < columns && i + c < patternTypes.Count; c++)
            {
                Type type = patternTypes[i + c];
                string label = ObjectNames.NicifyVariableName(type.Name);
                var content = new GUIContent(label, type.FullName);
                if (GUILayout.Button(
                        content,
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