using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <see cref="FixedArenaLayout"/>을 시각적 3×3 격자로 편집하는 에디터 윈도우.
/// - 각 셀에 Empty / Mob / SubArena 를 지정
/// - Mob 슬롯은 여러 <see cref="MobPlacement"/>의 리스트를 가지며 각자 localPos01 오프셋을 가짐
/// - SubArena 의 childLayout을 드릴다운해 재귀적으로 편집 (breadcrumb 지원)
/// </summary>
public class FixedArenaLayoutEditorWindow : EditorWindow
{
    private const int PreviewMaxDepth = 2;

    /// <summary>드릴다운 스택 한 항목. Root 는 <c>slotIndex = -1</c>.</summary>
    private struct Crumb
    {
        public FixedArenaLayout layout;
        public int slotIndex;
    }

    private readonly List<Crumb> breadcrumb = new List<Crumb>();
    private int selectedSlot = -1;
    private int selectedPlacement = -1;
    private Vector2 rightScroll;

    private FixedArenaLayout Current =>
        breadcrumb.Count > 0 ? breadcrumb[breadcrumb.Count - 1].layout : null;

    [MenuItem("Tools/Fixed Arena Layout Editor")]
    public static void Open()
    {
        var w = GetWindow<FixedArenaLayoutEditorWindow>("Arena Layout");
        w.minSize = new Vector2(720, 520);
    }

    /// <summary>외부(예: 커스텀 인스펙터 버튼)에서 특정 레이아웃을 바로 열 때 호출.</summary>
    public static void OpenWith(FixedArenaLayout layout)
    {
        var w = GetWindow<FixedArenaLayoutEditorWindow>("Arena Layout");
        w.minSize = new Vector2(720, 520);
        w.SetRoot(layout);
    }

    private void SetRoot(FixedArenaLayout layout)
    {
        breadcrumb.Clear();
        if (layout != null)
            breadcrumb.Add(new Crumb { layout = layout, slotIndex = -1 });
        selectedSlot = -1;
        selectedPlacement = -1;
        Repaint();
    }

    private void OnGUI()
    {
        DrawToolbar();
        DrawBreadcrumb();
        EditorGUILayout.Space(4);

        if (Current == null)
        {
            EditorGUILayout.HelpBox(
                "편집할 FixedArenaLayout을 툴바의 슬롯에 드래그하거나, 새 에셋을 만들어 지정하세요.",
                MessageType.Info);
            return;
        }

        EditorGUILayout.BeginHorizontal();

        Rect gridArea = GUILayoutUtility.GetRect(
            400, 400,
            GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
        DrawGrid(gridArea, Current);

        GUILayout.Space(8);

        rightScroll = EditorGUILayout.BeginScrollView(
            rightScroll, GUILayout.Width(300), GUILayout.ExpandHeight(true));
        DrawInspector(Current);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.EndHorizontal();
    }

    // ---------------------------------------------------------------------
    // Toolbar / Breadcrumb
    // ---------------------------------------------------------------------

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        FixedArenaLayout root = breadcrumb.Count > 0 ? breadcrumb[0].layout : null;
        FixedArenaLayout picked = (FixedArenaLayout)EditorGUILayout.ObjectField(
            root, typeof(FixedArenaLayout), false, GUILayout.Width(280));
        if (picked != root)
            SetRoot(picked);

        GUILayout.FlexibleSpace();

        GUI.enabled = breadcrumb.Count > 1;
        if (GUILayout.Button("◀ Back", EditorStyles.toolbarButton, GUILayout.Width(70)))
            GoBack();
        GUI.enabled = breadcrumb.Count > 1;
        if (GUILayout.Button("Home", EditorStyles.toolbarButton, GUILayout.Width(60)))
            GoHome();
        GUI.enabled = true;

        if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(60)))
            AssetDatabase.SaveAssets();

        EditorGUILayout.EndHorizontal();
    }

    private void GoBack()
    {
        if (breadcrumb.Count <= 1) return;
        int last = breadcrumb[breadcrumb.Count - 1].slotIndex;
        breadcrumb.RemoveAt(breadcrumb.Count - 1);
        selectedSlot = last >= 0 ? last : -1;
        selectedPlacement = -1;
        Repaint();
    }

    private void GoHome()
    {
        if (breadcrumb.Count <= 1) return;
        Crumb root = breadcrumb[0];
        breadcrumb.Clear();
        breadcrumb.Add(root);
        selectedSlot = -1;
        selectedPlacement = -1;
        Repaint();
    }

    private void DrawBreadcrumb()
    {
        if (breadcrumb.Count == 0) return;

        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < breadcrumb.Count; i++)
        {
            Crumb c = breadcrumb[i];
            string label;
            if (i == 0)
            {
                label = c.layout != null ? c.layout.name : "(null)";
            }
            else
            {
                int sx = c.slotIndex % 3;
                int sy = c.slotIndex / 3;
                string childName = c.layout != null ? c.layout.name : "(null)";
                label = $"({sx},{sy}) {childName}";
            }

            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                while (breadcrumb.Count > i + 1)
                    breadcrumb.RemoveAt(breadcrumb.Count - 1);
                selectedSlot = -1;
                selectedPlacement = -1;
                GUIUtility.ExitGUI();
            }

            if (i < breadcrumb.Count - 1)
                GUILayout.Label("▸", GUILayout.Width(14));
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    // ---------------------------------------------------------------------
    // Grid drawing & picking
    // ---------------------------------------------------------------------

    /// <summary>
    /// 슬롯 인덱스 <c>i = y*3 + x</c> (y=0 이 바닥). 화면에서는 y가 아래로 증가하므로
    /// 바닥 행을 화면 하단에 그리기 위해 <c>screenRow = 2 - y</c> 로 매핑합니다.
    /// </summary>
    private void DrawGrid(Rect area, FixedArenaLayout layout)
    {
        float size = Mathf.Min(area.width, area.height) - 8f;
        if (size < 100f) size = 100f;

        float px = area.x + (area.width - size) * 0.5f;
        float py = area.y + (area.height - size) * 0.5f;
        Rect gridRect = new Rect(px, py, size, size);

        EditorGUI.DrawRect(gridRect, new Color(0.12f, 0.12f, 0.14f));

        float cellSize = size / 3f;
        Event e = Event.current;

        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 3; x++)
            {
                int slotIndex = y * 3 + x;
                float cx = gridRect.x + x * cellSize;
                float cy = gridRect.y + (2 - y) * cellSize;
                Rect cellRect = new Rect(cx + 2, cy + 2, cellSize - 4, cellSize - 4);

                DrawSlotContent(cellRect, layout.GetSlot(slotIndex), 0);

                if (selectedSlot == slotIndex)
                    DrawOutline(cellRect, new Color(0.35f, 0.8f, 1f), 3f);
                else
                    DrawOutline(cellRect, new Color(0f, 0f, 0f, 0.3f), 1f);

                GUI.Label(
                    new Rect(cellRect.x + 3, cellRect.y + 2, 40, 14),
                    $"({x},{y})", MiniLabel());

                if (e.type == EventType.MouseDown && e.button == 0 && cellRect.Contains(e.mousePosition))
                {
                    if (selectedSlot != slotIndex)
                        selectedPlacement = -1;
                    selectedSlot = slotIndex;
                    GUI.FocusControl(null);
                    e.Use();
                    Repaint();
                }
            }
        }
    }

    private static void DrawOutline(Rect r, Color color, float width)
    {
        Handles.BeginGUI();
        Color prev = Handles.color;
        Handles.color = color;
        Handles.DrawAAPolyLine(width,
            new Vector3(r.xMin, r.yMin),
            new Vector3(r.xMax, r.yMin),
            new Vector3(r.xMax, r.yMax),
            new Vector3(r.xMin, r.yMax),
            new Vector3(r.xMin, r.yMin));
        Handles.color = prev;
        Handles.EndGUI();
    }

    private void DrawSlotContent(Rect rect, ArenaSlot slot, int depth)
    {
        if (slot == null || slot.kind == ArenaSlotKind.Empty)
        {
            EditorGUI.DrawRect(rect, new Color(0.22f, 0.22f, 0.26f));
            return;
        }

        if (slot.kind == ArenaSlotKind.Mob)
        {
            EditorGUI.DrawRect(rect, new Color(0.42f, 0.22f, 0.24f));

            List<MobPlacement> mobs = slot.mobs;
            int validCount = 0;
            if (mobs != null)
            {
                // 각 placement 위치에 작은 썸네일/점을 그립니다.
                float thumbSize = Mathf.Clamp(rect.width * 0.28f, 10f, 48f);
                for (int i = 0; i < mobs.Count; i++)
                {
                    MobPlacement mp = mobs[i];
                    if (mp == null) continue;

                    float dx = rect.x + Mathf.Clamp01(mp.localPos01.x) * rect.width;
                    float dy = rect.y + (1f - Mathf.Clamp01(mp.localPos01.y)) * rect.height;

                    if (mp.enemyPrefab != null)
                    {
                        validCount++;
                        if (depth == 0)
                        {
                            Texture2D tex = AssetPreview.GetAssetPreview(mp.enemyPrefab);
                            if (tex == null) tex = AssetPreview.GetMiniThumbnail(mp.enemyPrefab);
                            if (tex != null)
                            {
                                Rect t = new Rect(dx - thumbSize * 0.5f, dy - thumbSize * 0.5f, thumbSize, thumbSize);
                                GUI.DrawTexture(t, tex, ScaleMode.ScaleToFit);
                                bool isSel = (depth == 0 && selectedSlot >= 0 &&
                                              selectedSlot < 9 && selectedPlacement == i);
                                DrawOutline(t, isSel ? new Color(1f, 0.85f, 0.3f) : new Color(0f, 0f, 0f, 0.5f),
                                            isSel ? 2f : 1f);
                                continue;
                            }
                        }
                    }

                    // 프리팹이 없거나 깊은 미리보기: 작은 점만 찍음.
                    float ds = depth == 0 ? 7f : 4f;
                    EditorGUI.DrawRect(
                        new Rect(dx - ds * 0.5f, dy - ds * 0.5f, ds, ds),
                        mp.enemyPrefab != null ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.3f, 0.3f));
                }
            }

            if (depth == 0)
            {
                string text;
                if (mobs == null || mobs.Count == 0) text = "(empty)";
                else if (validCount == mobs.Count) text = $"x{mobs.Count}";
                else text = $"x{validCount}/{mobs.Count}";

                GUI.Label(
                    new Rect(rect.x, rect.yMax - 16f, rect.width, 14f),
                    text, CenterMini());
            }
            return;
        }

        // SubArena
        EditorGUI.DrawRect(rect, new Color(0.18f, 0.28f, 0.38f));

        if (slot.childLayout != null && depth < PreviewMaxDepth)
        {
            float mini = rect.width / 3f;
            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 3; x++)
                {
                    int idx = y * 3 + x;
                    float cx = rect.x + x * mini;
                    float cy = rect.y + (2 - y) * mini;
                    Rect child = new Rect(cx + 1, cy + 1, mini - 2, mini - 2);
                    DrawSlotContent(child, slot.childLayout.GetSlot(idx), depth + 1);
                }
            }
        }
        else
        {
            DrawHatching(rect);
            if (depth == 0)
            {
                string s = slot.childLayout != null ? "Deep…" : "SubArena";
                GUI.Label(
                    new Rect(rect.x, rect.yMax - 16f, rect.width, 14f),
                    s, CenterMini());
            }
        }
    }

    private static void DrawHatching(Rect rect)
    {
        Handles.BeginGUI();
        Color prev = Handles.color;
        Handles.color = new Color(0.5f, 0.7f, 0.9f, 0.25f);
        const float step = 10f;
        for (float o = -rect.height; o < rect.width; o += step)
        {
            float ax = rect.x + o;
            float ay = rect.y;
            float bx = rect.x + o + rect.height;
            float by = rect.yMax;
            if (ax < rect.x) { ay += (rect.x - ax); ax = rect.x; }
            if (bx > rect.xMax) { by -= (bx - rect.xMax); bx = rect.xMax; }
            if (ax >= rect.xMax || bx <= rect.x) continue;
            Handles.DrawLine(new Vector3(ax, ay), new Vector3(bx, by));
        }
        Handles.color = prev;
        Handles.EndGUI();
    }

    // ---------------------------------------------------------------------
    // Inspector (right panel)
    // ---------------------------------------------------------------------

    private void DrawInspector(FixedArenaLayout layout)
    {
        GUILayout.Label("Slot Inspector", EditorStyles.boldLabel);

        if (selectedSlot < 0)
        {
            EditorGUILayout.HelpBox("왼쪽 격자에서 칸을 클릭해 선택하세요.", MessageType.None);
            return;
        }

        int sx = selectedSlot % 3;
        int sy = selectedSlot / 3;
        GUILayout.Label($"Slot ({sx}, {sy})  |  index {selectedSlot}");

        ArenaSlot slot = layout.GetSlot(selectedSlot);
        if (slot == null) return;

        // Kind 변경은 즉시 기록(리스트/child 상태를 건드릴 수 있으므로 별도 처리).
        ArenaSlotKind newKind = (ArenaSlotKind)EditorGUILayout.EnumPopup("Kind", slot.kind);
        if (newKind != slot.kind)
        {
            Undo.RecordObject(layout, "Change Slot Kind");
            slot.kind = newKind;
            if (slot.mobs == null) slot.mobs = new List<MobPlacement>();
            selectedPlacement = -1;
            EditorUtility.SetDirty(layout);
        }

        if (slot.kind == ArenaSlotKind.Mob)
            DrawMobSlotInspector(layout, slot);
        else if (slot.kind == ArenaSlotKind.SubArena)
            DrawSubArenaInspector(layout, slot);

        EditorGUILayout.Space(10);
        EditorGUILayout.HelpBox(
            "Tip: Mob 슬롯은 한 칸에 여러 마리를 각자 오프셋으로 배치할 수 있습니다. " +
            "SubArena 의 childLayout 을 연결하면 그 안도 재귀적으로 편집할 수 있습니다.",
            MessageType.None);
    }

    // ---------- Mob slot inspector ----------

    private void DrawMobSlotInspector(FixedArenaLayout layout, ArenaSlot slot)
    {
        if (slot.mobs == null) slot.mobs = new List<MobPlacement>();
        List<MobPlacement> mobs = slot.mobs;

        EditorGUILayout.Space(4);
        GUILayout.Label($"Mobs ({mobs.Count})", EditorStyles.boldLabel);

        int removeAt = -1;
        for (int i = 0; i < mobs.Count; i++)
        {
            MobPlacement mp = mobs[i];
            if (mp == null)
            {
                mp = new MobPlacement();
                mobs[i] = mp;
            }

            Rect row = EditorGUILayout.BeginVertical("box");

            using (new EditorGUILayout.HorizontalScope())
            {
                bool isSel = selectedPlacement == i;
                GUIStyle tagStyle = new GUIStyle(EditorStyles.miniButton);
                if (isSel) tagStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
                if (GUILayout.Button(isSel ? $"● #{i}" : $"#{i}", tagStyle, GUILayout.Width(36)))
                {
                    selectedPlacement = i;
                    Repaint();
                }

                GameObject newPrefab = (GameObject)EditorGUILayout.ObjectField(
                    mp.enemyPrefab, typeof(GameObject), false);
                if (newPrefab != mp.enemyPrefab)
                {
                    Undo.RecordObject(layout, "Edit Mob Prefab");
                    mp.enemyPrefab = newPrefab;
                    EditorUtility.SetDirty(layout);
                }

                if (GUILayout.Button("×", GUILayout.Width(22)))
                    removeAt = i;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Pos (0~1)", GUILayout.Width(60));
                Vector2 newPos = EditorGUILayout.Vector2Field(GUIContent.none, mp.localPos01);
                newPos.x = Mathf.Clamp01(newPos.x);
                newPos.y = Mathf.Clamp01(newPos.y);
                if (newPos != mp.localPos01)
                {
                    Undo.RecordObject(layout, "Edit Mob Position");
                    mp.localPos01 = newPos;
                    EditorUtility.SetDirty(layout);
                }
            }

            EditorGUILayout.EndVertical();

            // 행 전체를 클릭해도 선택되도록.
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && row.Contains(ev.mousePosition)
                && selectedPlacement != i)
            {
                selectedPlacement = i;
                Repaint();
            }
        }

        if (removeAt >= 0)
        {
            Undo.RecordObject(layout, "Remove Mob Placement");
            mobs.RemoveAt(removeAt);
            if (selectedPlacement >= mobs.Count) selectedPlacement = mobs.Count - 1;
            EditorUtility.SetDirty(layout);
            GUI.changed = true;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+ Add Placement"))
            {
                Undo.RecordObject(layout, "Add Mob Placement");
                mobs.Add(new MobPlacement { localPos01 = new Vector2(0.5f, 0.5f) });
                selectedPlacement = mobs.Count - 1;
                EditorUtility.SetDirty(layout);
            }
            using (new EditorGUI.DisabledScope(mobs.Count == 0))
            {
                if (GUILayout.Button("Clear"))
                {
                    Undo.RecordObject(layout, "Clear Mob Placements");
                    mobs.Clear();
                    selectedPlacement = -1;
                    EditorUtility.SetDirty(layout);
                }
            }
        }

        EditorGUILayout.Space(6);
        GUILayout.Label("Layout Pad (drag selected ●)", EditorStyles.miniBoldLabel);
        DrawMultiPlacementPad(layout, mobs);
    }

    /// <summary>
    /// 리스트의 모든 placement를 점으로 그리고, 선택된 점을 드래그해 위치를 편집하는 미니 패드.
    /// </summary>
    private void DrawMultiPlacementPad(FixedArenaLayout layout, List<MobPlacement> mobs)
    {
        Rect pad = GUILayoutUtility.GetRect(160, 160, GUILayout.ExpandWidth(false));
        if (pad.width > 180) pad.width = 180;
        pad.height = pad.width;

        EditorGUI.DrawRect(pad, new Color(0.15f, 0.15f, 0.18f));
        DrawOutline(pad, new Color(0f, 0f, 0f, 0.4f), 1f);

        // 9분할 보조선
        Handles.BeginGUI();
        Handles.color = new Color(1f, 1f, 1f, 0.08f);
        for (int i = 1; i <= 2; i++)
        {
            float tx = pad.x + pad.width * (i / 3f);
            float ty = pad.y + pad.height * (i / 3f);
            Handles.DrawLine(new Vector3(tx, pad.y), new Vector3(tx, pad.yMax));
            Handles.DrawLine(new Vector3(pad.x, ty), new Vector3(pad.xMax, ty));
        }
        Handles.EndGUI();

        if (mobs == null) return;

        // 비선택 점 먼저, 선택 점 나중에 그려서 위로 오도록.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < mobs.Count; i++)
            {
                MobPlacement mp = mobs[i];
                if (mp == null) continue;
                bool isSel = selectedPlacement == i;
                if ((pass == 0 && isSel) || (pass == 1 && !isSel)) continue;

                float dx = pad.x + Mathf.Clamp01(mp.localPos01.x) * pad.width;
                float dy = pad.y + (1f - Mathf.Clamp01(mp.localPos01.y)) * pad.height;
                float r = isSel ? 6f : 4f;
                EditorGUI.DrawRect(
                    new Rect(dx - r, dy - r, r * 2f, r * 2f),
                    isSel ? new Color(1f, 0.85f, 0.3f) : new Color(0.95f, 0.55f, 0.55f, 0.85f));
                GUI.Label(new Rect(dx + r + 1, dy - 8, 20, 14), i.ToString(), MiniLabel());
            }
        }

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && pad.Contains(e.mousePosition))
        {
            // 가장 가까운 점을 선택.
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < mobs.Count; i++)
            {
                MobPlacement mp = mobs[i];
                if (mp == null) continue;
                float dx = pad.x + Mathf.Clamp01(mp.localPos01.x) * pad.width;
                float dy = pad.y + (1f - Mathf.Clamp01(mp.localPos01.y)) * pad.height;
                float d = Vector2.Distance(e.mousePosition, new Vector2(dx, dy));
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0 && bestD <= 18f)
            {
                selectedPlacement = best;
                MoveSelectedPlacementTo(layout, mobs, pad, e.mousePosition);
                e.Use();
                Repaint();
            }
            else if (best < 0)
            {
                // 빈 리스트에 클릭하면 새 placement를 추가.
                Undo.RecordObject(layout, "Add Mob Placement");
                MobPlacement mp = new MobPlacement();
                mobs.Add(mp);
                selectedPlacement = mobs.Count - 1;
                MoveSelectedPlacementTo(layout, mobs, pad, e.mousePosition);
                EditorUtility.SetDirty(layout);
                e.Use();
                Repaint();
            }
        }
        else if (e.type == EventType.MouseDrag && e.button == 0 && pad.Contains(e.mousePosition)
                 && selectedPlacement >= 0 && selectedPlacement < mobs.Count)
        {
            MoveSelectedPlacementTo(layout, mobs, pad, e.mousePosition);
            e.Use();
            Repaint();
        }
    }

    private void MoveSelectedPlacementTo(
        FixedArenaLayout layout, List<MobPlacement> mobs, Rect pad, Vector2 mouse)
    {
        if (selectedPlacement < 0 || selectedPlacement >= mobs.Count) return;
        MobPlacement mp = mobs[selectedPlacement];
        if (mp == null)
        {
            mp = new MobPlacement();
            mobs[selectedPlacement] = mp;
        }
        Undo.RecordObject(layout, "Move Mob Placement");
        mp.localPos01 = new Vector2(
            Mathf.Clamp01((mouse.x - pad.x) / pad.width),
            Mathf.Clamp01(1f - (mouse.y - pad.y) / pad.height));
        EditorUtility.SetDirty(layout);
    }

    // ---------- SubArena inspector ----------

    private void DrawSubArenaInspector(FixedArenaLayout layout, ArenaSlot slot)
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Child Layout", EditorStyles.boldLabel);

        FixedArenaLayout candidate = (FixedArenaLayout)EditorGUILayout.ObjectField(
            slot.childLayout, typeof(FixedArenaLayout), false);
        if (candidate != slot.childLayout)
        {
            if (candidate != null &&
                (candidate == layout || candidate.ContainsLayoutRecursive(layout)))
            {
                EditorUtility.DisplayDialog(
                    "순환 참조",
                    $"'{candidate.name}' 는 이 레이아웃('{layout.name}')을 직·간접적으로 포함하므로 연결할 수 없습니다.",
                    "OK");
            }
            else
            {
                Undo.RecordObject(layout, "Set Child Layout");
                slot.childLayout = candidate;
                EditorUtility.SetDirty(layout);
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(slot.childLayout == null))
            {
                if (GUILayout.Button("Edit →"))
                {
                    breadcrumb.Add(new Crumb { layout = slot.childLayout, slotIndex = selectedSlot });
                    selectedSlot = -1;
                    selectedPlacement = -1;
                    GUIUtility.ExitGUI();
                }
            }
            if (GUILayout.Button("Create New…"))
            {
                FixedArenaLayout created = CreateChildAssetInteractive(layout);
                if (created != null)
                {
                    Undo.RecordObject(layout, "Set Child Layout");
                    slot.childLayout = created;
                    EditorUtility.SetDirty(layout);
                }
            }
        }
    }

    /// <summary>Mob slot 미니 패드(단일 점) — 현재는 사용하지 않지만 유틸로 남겨둡니다.</summary>
    private Vector2 DrawLocalPosPad(Vector2 value)
    {
        Rect pad = GUILayoutUtility.GetRect(120, 120, GUILayout.ExpandWidth(false));
        if (pad.width > 140) pad.width = 140;
        pad.height = pad.width;

        EditorGUI.DrawRect(pad, new Color(0.15f, 0.15f, 0.18f));
        DrawOutline(pad, new Color(0f, 0f, 0f, 0.4f), 1f);

        Handles.BeginGUI();
        Handles.color = new Color(1f, 1f, 1f, 0.08f);
        for (int i = 1; i <= 2; i++)
        {
            float tx = pad.x + pad.width * (i / 3f);
            float ty = pad.y + pad.height * (i / 3f);
            Handles.DrawLine(new Vector3(tx, pad.y), new Vector3(tx, pad.yMax));
            Handles.DrawLine(new Vector3(pad.x, ty), new Vector3(pad.xMax, ty));
        }
        Handles.EndGUI();

        float dx = pad.x + Mathf.Clamp01(value.x) * pad.width;
        float dy = pad.y + (1f - Mathf.Clamp01(value.y)) * pad.height;
        EditorGUI.DrawRect(new Rect(dx - 4f, dy - 4f, 8f, 8f), new Color(1f, 0.75f, 0.2f));

        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) &&
            e.button == 0 && pad.Contains(e.mousePosition))
        {
            value.x = Mathf.Clamp01((e.mousePosition.x - pad.x) / pad.width);
            value.y = Mathf.Clamp01(1f - (e.mousePosition.y - pad.y) / pad.height);
            e.Use();
            Repaint();
            GUI.changed = true;
        }

        return value;
    }

    private FixedArenaLayout CreateChildAssetInteractive(FixedArenaLayout parent)
    {
        string parentPath = AssetDatabase.GetAssetPath(parent);
        string dir = string.IsNullOrEmpty(parentPath)
            ? "Assets"
            : System.IO.Path.GetDirectoryName(parentPath);
        string suggested = parent != null ? $"{parent.name}_Child.asset" : "FixedArenaLayout_Child.asset";

        string path = EditorUtility.SaveFilePanelInProject(
            "Create FixedArenaLayout",
            suggested,
            "asset",
            "자식 레이아웃 에셋 저장 위치를 선택하세요.",
            dir);
        if (string.IsNullOrEmpty(path)) return null;

        FixedArenaLayout asset = ScriptableObject.CreateInstance<FixedArenaLayout>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return asset;
    }

    // ---------------------------------------------------------------------
    // Styles
    // ---------------------------------------------------------------------

    private static GUIStyle _centerMini;
    private static GUIStyle CenterMini()
    {
        if (_centerMini == null)
        {
            _centerMini = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter
            };
            _centerMini.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
        }
        return _centerMini;
    }

    private static GUIStyle _miniLabel;
    private static GUIStyle MiniLabel()
    {
        if (_miniLabel == null)
        {
            _miniLabel = new GUIStyle(EditorStyles.miniLabel);
            _miniLabel.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        }
        return _miniLabel;
    }
}

/// <summary>
/// <see cref="FixedArenaLayout"/> 인스펙터에 "Open In Editor Window" 버튼을 노출합니다.
/// </summary>
[CustomEditor(typeof(FixedArenaLayout))]
public class FixedArenaLayoutInspector : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Open In Arena Layout Editor"))
        {
            FixedArenaLayoutEditorWindow.OpenWith((FixedArenaLayout)target);
        }
        EditorGUILayout.Space(4);
        DrawDefaultInspector();
    }
}
