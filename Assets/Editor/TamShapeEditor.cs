using Clipper2Lib;
using Codice.CM.Client.Differences;
using GluonGui.Dialog;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.UIElements;


public enum EditMode {
    PointEdit, // 顶点编辑模式
    ModeA      // 你自定义的模式A
}

[CustomEditor(typeof(TamShape))]
public class TamShapeEditor : Editor {
    private TamShape shape;
    private HashSet<int> selected = new HashSet<int>();
    private int alignDivisions = 2; // 默认把 90° 分成 2 份 → 步长 45°
    private bool useAngleGrid = false;      // 开关
    private int angleDivisions = 2;         // 90°被分成多少份，2→45°步长
    private Dictionary<int, Vector3> _dragStart = new Dictionary<int, Vector3>();

    // 用来记录一次拖拽过程的起始中心和原始点
    private bool isGroupDragging = false;
    private Vector3 groupDragStartCenter;
    private Dictionary<int, Vector3> groupOriginalLocal = new Dictionary<int, Vector3>();

    //倒角参数
    private float chamferRadius = 1.0f;
    private int chamferSegments = 10;

    //布尔运算
    private TamShape otherShape;
    private enum BooleanOp { Difference, Union, Intersection, Xor }

    SerializedProperty rotationSplitProp;

    private void OnEnable() {
        shape = (TamShape)target;
        Undo.undoRedoPerformed += OnUndoRedo;
        rotationSplitProp = serializedObject.FindProperty("rotationSplit");
    }
    private void OnDisable() {
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    public override void OnInspectorGUI() {
        DrawDefaultInspector();

        // —— Toolbar: 切换编辑按钮 ——  
        if (GUILayout.Button(shape.isEditing ? "Stop Editing" : "Edit Shape")) {
            shape.isEditing = !shape.isEditing;
            SceneView.RepaintAll();
        }

        // —— Toolbar: 调整颜色功能 ——  
        EditorGUI.BeginChangeCheck();
        shape.fillColor = EditorGUILayout.ColorField("填充颜色", shape.fillColor);
        if (EditorGUI.EndChangeCheck()) {
            UpdateMeshAndCollider(shape); // ✅ 颜色改变时立即更新
            EditorUtility.SetDirty(shape); // 确保场景标记为“已修改”
        }

        // —— Toolbar: 模式切换 ——  
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("编辑模式", EditorStyles.boldLabel);
        TamShape.EditMode oldMode = shape.editMode;
        shape.editMode = (TamShape.EditMode)GUILayout.Toolbar(
            (int)shape.editMode,
            new string[] { "顶点编辑", "模式 A" }
        );
        if (oldMode != shape.editMode) {
            // 切换模式时，可以在这里做些额外初始化
            EditorUtility.SetDirty(shape);
            SceneView.RepaintAll();
        }

        // —— Toolbar: 倒角 ——  
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("倒角工具 (仅编辑器)", EditorStyles.boldLabel);
        // 在这里让用户调整倒角参数
        chamferRadius = EditorGUILayout.FloatField("倒角半径", chamferRadius);
        chamferSegments = EditorGUILayout.IntSlider("分段数", chamferSegments, 0, 50);
        using (new EditorGUI.DisabledScope(selected.Count == 0)) {
            if (GUILayout.Button("对选中顶点倒角")) {
                Undo.RecordObject(shape, "Chamfer Points");
                DoChamfer(selected, chamferRadius, chamferSegments);
                UpdateMeshAndCollider(shape);
                EditorUtility.SetDirty(shape);
                EditorSceneManager.MarkSceneDirty(shape.gameObject.scene);
                SceneView.RepaintAll();
            }
        }

        // —— Toolbar: 多点对齐 UI —— 
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("多点对齐", EditorStyles.boldLabel);
        alignDivisions = EditorGUILayout.IntSlider(
            "对齐份数 (90°/份)", alignDivisions, 1, 10);

        // 只有选中 >=2 个点才启用
        EditorGUI.BeginDisabledGroup(selected.Count < 2);
        if (GUILayout.Button("对齐选中顶点")) {
            AlignSelectedPoints(alignDivisions);
            UpdateMeshAndCollider(shape);
            EditorUtility.SetDirty(shape);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(shape.gameObject.scene);
            SceneView.RepaintAll();
        }
        EditorGUI.EndDisabledGroup();

        // —— Toolbar: 角度Grid开关 —— 
        EditorGUILayout.Space();
        useAngleGrid = EditorGUILayout.Toggle("开启角度Grid模式", useAngleGrid);
        if (useAngleGrid)
            angleDivisions = EditorGUILayout.IntSlider("90° 分成几份", angleDivisions, 1, 10);


        // —— Toolbar: 布尔运算 —— 
        EditorGUILayout.Space();
        otherShape = (TamShape)EditorGUILayout.ObjectField(
                   "Boolean Target",
                   otherShape,
                   typeof(TamShape),
                   true
               );

        // 三个按钮，分别做差集/并集/交集/Xor
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("差集 A - B")) DoBoolean(BooleanOp.Difference);
        if (GUILayout.Button("并集 A ∪ B")) DoBoolean(BooleanOp.Union);
        if (GUILayout.Button("交集 A ∩ B")) DoBoolean(BooleanOp.Intersection);
        if (GUILayout.Button("异或 A ⊕ B")) DoBoolean(BooleanOp.Xor);
        EditorGUILayout.EndHorizontal();

        // —— Toolbar: 旋转对称 镜像对称 —— 
        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        serializedObject.Update();
        EditorGUILayout.PropertyField(rotationSplitProp, new GUIContent("Rotation Split"));
        EditorGUILayout.LabelField("Mirror Symmetry", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("mirrorX"), new GUIContent("Mirror X (左右)"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("mirrorY"), new GUIContent("Mirror Y (上下)"));
        serializedObject.ApplyModifiedProperties();
        if (EditorGUI.EndChangeCheck()) {
            UpdateMeshAndCollider(shape); // ✅ 颜色改变时立即更新
            EditorUtility.SetDirty(shape); // 确保场景标记为“已修改”
        }
        // —— 镜像对称 —— 
        if (GUILayout.Button("Apply")) {
            serializedObject.ApplyModifiedProperties();  // 先把刚才在界面改的值写回 shape.rotationSplit
            var shape = (TamShape)target;
            ApplyAndMerge(shape);
            serializedObject.Update();                  // 把 rotationSplit=1 等改动同步回 Inspector
        }
    }

    private void OnSceneGUI() {
        bool needInit = false;
        if (shape.regions.Count == 0) {
            needInit = true;
        } else if (shape.regions.Count == 1) {
            if (shape.regions[0].Count == 0) needInit = true;
        }
        if (needInit) {
            shape.regions.Clear();
            TamShapeRegion region = new TamShapeRegion();
            // 默认三角形区域
            region.Add(new Vector3(-1, 0));
            region.Add(new Vector3(0, 1));
            region.Add(new Vector3(1, 0));
            shape.regions.Add(region);
        }

        if (!shape.isEditing)
            return;

        if (shape.editMode == TamShape.EditMode.PointEdit) {
            for (int r = 0; r < shape.regions.Count; r++) {
                TamShapeRegion points = shape.regions[r];
                for (int i = 0; i < points.Count; i++) {
                    Vector3 worldPoint = shape.transform.TransformPoint(points[i]);

                    // ─── Delete Mode ─────────────────────────────────────────
                    if (Event.current.shift) {
                        // only draw a click-to-delete button when Shift is down
                        Handles.color = UnityEngine.Color.green;
                        if (Handles.Button(worldPoint, Quaternion.identity, HandleUtility.GetHandleSize(worldPoint) * 0.1f, HandleUtility.GetHandleSize(worldPoint) * 0.1f, Handles.DotHandleCap)) {
                            Undo.RecordObject(shape, "Delete Point");
                            points.items.RemoveAt(i);
                            UpdateMeshAndCollider(shape);
                            Event.current.Use();
                            break;
                        }
                    } else if (Event.current.CtrlOrCmd()) {
                        // 画一个小手柄（只是为了显示位置，不响应拖拽）
                        //Handles.DotHandleCap(0, worldPoint, Quaternion.identity, HandleUtility.GetHandleSize(worldPoint) * 0.2f, EventType.Repaint);
                        int handleId = r * 10000 + i;

                        // 高亮已选的点
                        if (selected.Contains(handleId)) {
                            Handles.color = UnityEngine.Color.yellow;
                        } else {
                            Handles.color = UnityEngine.Color.cyan;
                        }
                        // 只要点击到这个点（Handle 区域），就触发选中逻辑
                        if (Handles.Button(
                                worldPoint,
                                Quaternion.identity,
                                HandleUtility.GetHandleSize(worldPoint) * 0.1f,    // 视觉大小，同 FreeMoveHandle 用的值
                                HandleUtility.GetHandleSize(worldPoint) * 0.1f,    // 检测点击的“拾取”半径
                                Handles.DotHandleCap)) {
                            // 切换选中状态
                            if (selected.Contains(handleId)) {
                                selected.Remove(handleId);
                            } else {
                                selected.Add(handleId);
                            }
                            Event.current.Use(); // 吃掉点击，不让它被别的 Handle 抢去
                        }
                    } else {
                        // ─── Drag Mode ────────────────────────────────────────────
                        //Handles.DotHandleCap(0, worldPoint, Quaternion.identity, HandleUtility.GetHandleSize(worldPoint) * 0.05f, EventType.Repaint);
                        Handles.color = UnityEngine.Color.cyan;
                        EditorGUI.BeginChangeCheck();
                        Vector3 newWorld = Handles.FreeMoveHandle(
                            worldPoint,
                            HandleUtility.GetHandleSize(worldPoint) * 0.05f,
                            Vector3.zero,
                            Handles.DotHandleCap
                        );

                        if (EditorGUI.EndChangeCheck()) {
                            // 用户发生了一次拖拽
                            Undo.RecordObject(shape, "Move Point");

                            // —— ③ 初始化 dragStart[i] —— 
                            if (!_dragStart.ContainsKey(i))
                                _dragStart[i] = worldPoint;  // 仅在第一次拖拽时记录原始位置

                            Vector3 orig = _dragStart[i];

                            // —— ④ 计算“累计”向量 delta = currentDrag - dragStart —— 
                            Vector3 delta = newWorld - orig;
                            float len = delta.magnitude;

                            // —— ⑤ 如果启用了角度 Grid，就用 orig 作为起点贴合 —— 
                            if (useAngleGrid && angleDivisions > 0 && len > Mathf.Epsilon) {
                                // 当前角度（度）
                                float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                                // 步长 = 90° / divisions
                                float step = 90f / angleDivisions;
                                // 四舍五入贴合
                                float snapped = Mathf.Round(angle / step) * step;
                                // 重建方向
                                float rad = snapped * Mathf.Deg2Rad;
                                Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                                // 贴合后的位置：orig + dir * 累计长度
                                newWorld = orig + dir * len;
                            }

                            // —— ⑥ 写回新的本地坐标 —— 
                            Vector3 local = shape.transform.InverseTransformPoint(newWorld);
                            points.items[i] = local;
                            UpdateMeshAndCollider(shape);

                            // —— ⑦ 拖拽结束时清除记录 —— 
                            if (Event.current.type == EventType.MouseUp)
                                _dragStart.Remove(i);
                        }
                    }

                }
            }

            //=========移动中心点=========
            Vector3 worldCenter = shape.transform.TransformPoint(Vector3.zero);
            EditorGUI.BeginChangeCheck();
            Handles.color = UnityEngine.Color.whiteSmoke;
            Vector3 centerNewWorld = Handles.FreeMoveHandle(
                worldCenter,
                HandleUtility.GetHandleSize(worldCenter) * 0.2f,
                Vector3.zero,
                Handles.SphereHandleCap
            );

            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(shape.transform, "Move Shape Center");
                Undo.RecordObject(shape, "Move Shape Center");
                // 转回本地坐标
                Vector3 newCenter = shape.transform.InverseTransformPoint(centerNewWorld);
                //这里帮我直接修改shape的数据结构，并把shape的坐标移动，保持整个shape静止。别忘了加Undo 
                //对每个 region、每个顶点，减去这个本地偏移
                for (int r = 0; r < shape.regions.Count; r++) {
                    var pts = shape.regions[r];
                    for (int i = 0; i < pts.Count; i++) {
                        pts.items[i] -= newCenter;
                    }
                }
                shape.transform.position += newCenter;
                UpdateMeshAndCollider(shape);
            }

            //=========多点移动=========
            if (selected.Count > 1 && Event.current.control) {
                // 3. 如果选中了多个点，则绘制一个组拖拽手柄
                // 计算质心
                Vector3 center = Vector3.zero;
                foreach (int handleId in selected) {
                    int r = handleId / 10000;
                    int idx = handleId % 10000;
                    center += shape.transform.TransformPoint(shape.regions[r][idx]);
                }
                center /= selected.Count;

                EditorGUI.BeginChangeCheck();
                Vector3 newCenter = Handles.FreeMoveHandle(
                    center, HandleUtility.GetHandleSize(center) * 0.15f, Vector3.zero, Handles.RectangleHandleCap);

                if (EditorGUI.EndChangeCheck()) {
                    // 第一次拖拽：记录起始中心和原始本地点
                    if (!isGroupDragging) {
                        isGroupDragging = true;
                        groupDragStartCenter = center;
                        groupOriginalLocal.Clear();
                        foreach (var handleId in selected) {
                            int r = handleId / 10000;
                            int idx = handleId % 10000;
                            groupOriginalLocal[handleId] = shape.regions[r][idx];
                        }
                    }

                    Undo.RecordObject(shape, "Move Multiple Points");

                    // 1) 计算累计偏移量 Δworld
                    Vector3 deltaWorld = newCenter - groupDragStartCenter;

                    // 2) 如果开启角度 Grid，就把偏移方向贴合到最近格点
                    if (useAngleGrid && angleDivisions > 0) {
                        float len = deltaWorld.magnitude;
                        if (len > Mathf.Epsilon) {
                            float ang = Mathf.Atan2(deltaWorld.y, deltaWorld.x) * Mathf.Rad2Deg;
                            float step = 90f / angleDivisions;
                            float snapped = Mathf.Round(ang / step) * step;
                            float rad = snapped * Mathf.Deg2Rad;
                            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                            deltaWorld = dir * len;
                        }
                    }

                    // 3) 把 Δworld 转本地偏移，然后应用到所有选中点
                    Vector3 deltaLocal = shape.transform.InverseTransformVector(deltaWorld);
                    foreach (var handleId in selected) {
                        int r = handleId / 10000;
                        int idx = handleId % 10000;
                        var orig = groupOriginalLocal[handleId];
                        shape.regions[r].items[idx] = orig + deltaLocal;
                    }

                    // 更新 mesh + collider
                    UpdateMeshAndCollider(shape);
                }

                // 鼠标松开时结束拖拽，重置状态
                if (Event.current.type == EventType.MouseUp && isGroupDragging) {
                    isGroupDragging = false;
                    groupOriginalLocal.Clear();
                }
            }


            // Draw lines
            for (int r = 0; r < shape.regions.Count; r++) {
                for (int i = 0; i < shape.regions[r].Count; i++) {
                    Vector3 a = shape.transform.TransformPoint(shape.regions[r][i]);
                    Vector3 b = shape.transform.TransformPoint(shape.regions[r][(i + 1) % shape.regions[r].Count]);
                    Handles.DrawLine(a, b);
                }
            }

            // Add point with shift-click
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.shift && e.button == 0) {
                Vector3 mouseWorld = HandleUtility.GUIPointToWorldRay(e.mousePosition).origin;
                mouseWorld.z = shape.transform.position.z;
                Vector3 localPos = shape.transform.InverseTransformPoint(mouseWorld);

                // 计算最近的边（线段）
                int bestRegion = -1, bestIndex = -1;
                float bestDist = float.MaxValue;

                // 遍历所有区域和它们的线段，找最近的那条
                for (int r = 0; r < shape.regions.Count; r++) {
                    var pts = shape.regions[r];
                    for (int i = 0; i < pts.Count; i++) {
                        Vector3 a = pts[i];
                        Vector3 b = pts[(i + 1) % pts.Count];
                        Vector3 proj = ProjectPointToSegment(localPos, a, b);
                        float d = (localPos - proj).sqrMagnitude;
                        if (d < bestDist) {
                            bestDist = d;
                            bestRegion = r;
                            bestIndex = i;
                        }
                    }
                }

                if (bestRegion >= 0) {
                    var targetPts = shape.regions[bestRegion];
                    Undo.RecordObject(shape, "Insert Point");
                    targetPts.items.Insert(bestIndex + 1, localPos);
                    UpdateMeshAndCollider(shape);
                    e.Use();
                }
            }
        } else if (shape.editMode == TamShape.EditMode.ModeA) {

        }

    }

    private void ApplyAndMerge(TamShape shape) {
        // 支持 Undo
        Undo.RecordObject(shape, "Apply Rotation Symmetry");

        int split = Mathf.Max(1, shape.rotationSplit);
        float angleStep = 360f / split;

        // 1) 先生成旋转对称后的所有多边形
        var allRegions2D = new List<List<Vector2>>();
        foreach (var region3 in shape.regions.items) {
            var base2D = region3.items.Select(v => new Vector2(v.x, v.y)).ToList();
            for (int i = 0; i < split; i++) {
                float rad = Mathf.Deg2Rad * angleStep * i;
                float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
                allRegions2D.Add(base2D
                    .Select(p => new Vector2(p.x * c - p.y * s, p.x * s + p.y * c))
                    .ToList());
            }
        }

        // 1.5) 镜像对称扩展
        if (shape.mirrorX || shape.mirrorY) {
            var mirrorList = new List<List<Vector2>>();
            foreach (var poly in allRegions2D) {
                if (shape.mirrorX)
                    mirrorList.Add(poly.Select(p => new Vector2(-p.x, p.y)).ToList());
                if (shape.mirrorY)
                    mirrorList.Add(poly.Select(p => new Vector2(p.x, -p.y)).ToList());
                if (shape.mirrorX && shape.mirrorY)
                    mirrorList.Add(poly.Select(p => new Vector2(-p.x, -p.y)).ToList());
            }
            allRegions2D.AddRange(mirrorList);
        }

        // —— 2. 用 Clipper 把它们合并 —— 
        Paths64 subj = getPaths64(allRegions2D);
        var solution = Clipper.Union(
            subj,
            Clipper2Lib.FillRule.NonZero  // 或者 FillRule.EvenOdd，看你需要的填充规则
        );
        // —— 3. 转回 Vector2，再转回 Vector3 —— 
        var merged2D = getVectorFromPaths64(solution);
        merged2D = MakeSlitPolygons(merged2D);

        // —— 4. 应用到 shape，并重置 split —— 
        shape.SetLocalPaths(merged2D);
        shape.rotationSplit = 1;
        EditorUtility.SetDirty(shape);
    }


    private void UpdateMeshIfNeeded() {
        var shape = (TamShape)target;
        UpdateMeshAndCollider(shape);
    }

    private Vector3 ProjectPointToSegment(Vector3 p, Vector3 a, Vector3 b) {
        Vector3 ap = p - a;
        Vector3 ab = b - a;
        float t = Vector3.Dot(ap, ab) / ab.sqrMagnitude;
        t = Mathf.Clamp01(t);
        return a + t * ab;
    }

    private void OnUndoRedo() {
        // 重新更新 Mesh 和 Collider 数据
        UpdateMeshAndCollider(shape);
        // 标记场景为已修改（可选，但推荐）
        EditorUtility.SetDirty(shape);
        if (!Application.isPlaying)
            EditorSceneManager.MarkSceneDirty(shape.gameObject.scene);

        // 强制重绘 Scene 视图
        SceneView.RepaintAll();
    }

    private void UpdateMeshAndCollider(TamShape shape) {
        // —— 1. 生成或获取原始 Mesh —— 
        var mf = shape.GetComponent<MeshFilter>();
        Mesh baseMesh = GenerateMesh(shape);  // 只生成一份原始形状

        // —— 1.1 准备镜像轴列表 —— 
        // 默认 (1,1) 表示不镜像，
        // (-1,1) 左右镜像，(1,-1) 上下镜像，(-1,-1) 同时镜像
        var mirrorAxes = new List<Vector2> { new Vector2(1, 1) };
        if (shape.mirrorX) mirrorAxes.Add(new Vector2(-1, 1));
        if (shape.mirrorY) mirrorAxes.Add(new Vector2(1, -1));
        if (shape.mirrorX && shape.mirrorY) mirrorAxes.Add(new Vector2(-1, -1));
        int mCount = mirrorAxes.Count;

        // —— 2. 构建旋转 + 镜像 对称后的顶点／三角形 —— 
        int split = Mathf.Max(1, shape.rotationSplit);

        // 如果既没有旋转也没有镜像，就退回到原始
        if (split == 1 && mCount == 1) {
            mf.sharedMesh = baseMesh;
        } else {
            var baseVerts = baseMesh.vertices;
            var baseTris = baseMesh.triangles;
            float angleStep = 360f / split;
            Vector3 center = Vector3.zero; // 或者用 shape.center

            var allVerts = new List<Vector3>(baseVerts.Length * split * mCount);
            var allTris = new List<int>(baseTris.Length * split * mCount);

            // 对每一个旋转份 + 每一个镜像轴，生成新顶点和三角索引
            for (int i = 0; i < split; i++) {
                float ang = angleStep * i;
                Quaternion rot = Quaternion.Euler(0, 0, ang);

                foreach (var m in mirrorAxes) {
                    int vertOffset = allVerts.Count;

                    // 顶点：先旋转再镜像
                    foreach (var v in baseVerts) {
                        Vector3 vRot = rot * (v - center) + center;
                        float x = center.x + m.x * (vRot.x - center.x);
                        float y = center.y + m.y * (vRot.y - center.y);
                        allVerts.Add(new Vector3(x, y, vRot.z));
                    }

                    // 三角：偏移索引
                    for (int t = 0; t < baseTris.Length; t++)
                        allTris.Add(baseTris[t] + vertOffset);
                }
            }

            // 赋值新 Mesh
            var symMesh = new Mesh();
            symMesh.SetVertices(allVerts);
            symMesh.SetTriangles(allTris, 0);
            symMesh.RecalculateNormals();
            mf.sharedMesh = symMesh;
        }

        // —— 3. 构建旋转 + 镜像 对称后的 Collider 路径 —— 
        var poly = shape.GetComponent<PolygonCollider2D>();
        int regionCount = shape.regions.Count;
        poly.pathCount = regionCount * split * mCount;

        float stepRad = Mathf.Deg2Rad * (split >= 2 ? (360f / split) : 360f);
        Vector2 center2D = Vector2.zero;
        int pathIdx = 0;

        for (int i = 0; i < split; i++) {
            float a = stepRad * i;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);

            for (int r = 0; r < regionCount; r++) {
                // 先生成旋转后的路径
                var region = shape.regions[r];
                var basePath = new Vector2[region.Count];
                for (int j = 0; j < region.Count; j++) {
                    Vector2 p = (Vector2)region[j] - center2D;
                    basePath[j] = new Vector2(
                        p.x * ca - p.y * sa,
                        p.x * sa + p.y * ca
                    ) + center2D;
                }

                // 再对每个镜像轴生成实际路径
                foreach (var m in mirrorAxes) {
                    var path = new Vector2[basePath.Length];
                    for (int k = 0; k < basePath.Length; k++) {
                        Vector2 q = basePath[k];
                        float x = center2D.x + m.x * (q.x - center2D.x);
                        float y = center2D.y + m.y * (q.y - center2D.y);
                        path[k] = new Vector2(x, y);
                    }
                    poly.SetPath(pathIdx++, path);
                }
            }
        }

        // —— 4. 材质/颜色 逻辑不变 —— 
        var renderer = shape.GetComponent<MeshRenderer>();
        if (renderer.sharedMaterial == null
         || renderer.sharedMaterial.name == "Default-Material") {
            var mat = new Material(Shader.Find("Sprites/Default")) {
                name = "TamShape-Material",
                color = shape.fillColor
            };
            renderer.sharedMaterial = mat;
        } else {
            renderer.sharedMaterial.color = shape.fillColor;
        }

        shape.ApplyFillColor();  // 刷新 PropertyBlock
    }


    private Mesh GenerateMesh(TamShape shape) {
        var mesh = new Mesh();

        // 1. 扁平化所有区域的顶点到一个数组里
        var allVerts = new List<Vector3>();
        foreach (var region in shape.regions.items)
            allVerts.AddRange(region.items);
        mesh.SetVertices(allVerts);

        // 2. 分别对每个区域三角化，并把索引合并（加上偏移）
        var allTris = new List<int>();
        int vertOffset = 0;
        foreach (var region in shape.regions.items) {
            // 把当前 region 转成 2D 点列表
            var pts2D = new List<Vector2>(region.Count);
            foreach (var p in region.items)
                pts2D.Add(new Vector2(p.x, p.y));

            // Triangulator 返回局部索引 [0..region.Count)
            var tris = Triangulator.Triangulate(pts2D);

            // 加上 vertOffset，合并到总列表
            for (int i = 0; i < tris.Count; i++)
                allTris.Add(tris[i] + vertOffset);

            vertOffset += region.Count;
        }

        mesh.SetTriangles(allTris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }


    private void DoChamfer(HashSet<int> sel, float R, int segments) {
        for (int r = 0; r < shape.regions.Count; r++) {
            // 原始顶点
            TamShapeRegion oldPts = new TamShapeRegion(shape.regions[r]);
            int n = oldPts.Count;
            if (n < 3) return;

            // 计算多边形方向（正 = CCW）
            float area = 0;
            for (int i = 0; i < n; i++) {
                Vector2 a = oldPts[i], b = oldPts[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            bool isCCW = area > 0f;

            TamShapeRegion newPts = new TamShapeRegion(null);

            for (int i = 0; i < n; i++) {
                Vector2 P1 = oldPts[i];

                // 只有被选中才倒角
                int handleId = r * 10000 + i;
                if (!sel.Contains(handleId)) {
                    newPts.Add(P1);
                    continue;
                }

                // 前后点
                int prev = (i - 1 + n) % n;
                int next = (i + 1) % n;
                Vector2 P0 = oldPts[prev], P2 = oldPts[next];

                // 1. 边向量
                Vector2 e1 = (P0 - P1).normalized;  // P1->P0
                Vector2 e2 = (P2 - P1).normalized;  // P1->P2

                // 2. 外法线
                Vector2 n1 = isCCW ? new Vector2(-e1.y, e1.x) : new Vector2(e1.y, -e1.x);
                Vector2 n2 = isCCW ? new Vector2(e2.y, -e2.x) : new Vector2(-e2.y, e2.x);

                // 3. 计算偏移线交点 I 作为圆心
                Vector2 A1 = P0 + n1 * R, B1 = P1 + n1 * R;
                Vector2 A2 = P1 + n2 * R, B2 = P2 + n2 * R;
                Vector2 dir1 = (B1 - A1).normalized;
                Vector2 dir2 = (B2 - A2).normalized;
                Vector2 I = LineIntersection(A1, dir1, A2, dir2);

                float normalSigned = Vector2.SignedAngle(n1, n2); // 取值范围 [-180,180]
                                                                  // 2) 根据多边形是逆时针还是顺时针排列，决定哪个符号代表“凸角”
                                                                  //    - 对于 CCW 排列，外法线从 n1 → n2 顺时针（signed<0）表示凸角  
                                                                  //    - 对于 CW 排列，外法线从 n1 → n2 逆时针（signed>0）表示凸角  
                bool isConvex = !isCCW
                    ? (normalSigned < 0f)
                    : (normalSigned > 0f);
                if (isConvex && !float.IsInfinity(I.x)) {
                    I = 2f * P1 - I;
                }
                //newPts.Add(I);

                // 4. 圆与直线(P1->P0)和(P1->P2)的交点
                float sign = isConvex ? 1f : -1f;
                Vector2 cutA = I + n1 * (R * sign);
                Vector2 cutB = I + n2 * (R * sign);

                newPts.Add(cutA);

                // 5. 计算起止角度并插值圆弧
                float angA = Mathf.Atan2(cutA.y - I.y, cutA.x - I.x) * Mathf.Rad2Deg;
                float angB = Mathf.Atan2(cutB.y - I.y, cutB.x - I.x) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(angA, angB);

                // 选择短弧（总是内部圆角）
                if (Mathf.Abs(delta) > 180f)
                    delta = delta > 0 ? delta - 360f : delta + 360f;

                for (int s = 1; s <= segments; s++) {
                    float t = s / (float)(segments + 1);
                    float ang = angA + delta * t;
                    float rad = ang * Mathf.Deg2Rad;
                    newPts.Add(I + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * R);
                }

                newPts.Add(cutB);
                // 原顶点 P1 不再保留
            }

            // 6. 应用新顶点
            shape.regions[r].Assign(newPts);
        }
        UpdateMeshAndCollider(shape);
    }

    /// <summary>
    /// 两条无限直线 p1+d1*t 与 p2+d2*u 的交点（或正无穷）
    /// </summary>
    private Vector2 LineIntersection(Vector2 p1, Vector2 d1, Vector2 p2, Vector2 d2) {
        float denom = d1.x * d2.y - d1.y * d2.x;
        if (Mathf.Abs(denom) < 1e-6f) return Vector2.positiveInfinity;
        Vector2 dp = p2 - p1;
        float t = (dp.x * d2.y - dp.y * d2.x) / denom;
        return p1 + d1 * t;
    }

    /// <summary>
    /// 计算圆心 I、半径 R，与直线 (P + dir*t) 的交点：
    /// 解 |(P+dir t) - I|^2 = R^2，取 t>0 的那个解
    /// </summary>
    private Vector2 CircleLineIntersect(Vector2 I, float R, Vector2 P, Vector2 dir) {
        //  t^2 + 2*b*t + c = 0
        Vector2 PI = P - I;
        float b = Vector2.Dot(dir, PI);
        float c = PI.sqrMagnitude - R * R;
        float disc = b * b - c;
        if (disc < 0f) return Vector2.positiveInfinity;
        float sqrtD = Mathf.Sqrt(disc);
        float t1 = -b + sqrtD;
        float t2 = -b - sqrtD;
        float t = (t1 > 0f) ? t1 : ((t2 > 0f) ? t2 : float.NaN);
        if (float.IsNaN(t)) return Vector2.positiveInfinity;
        return P + dir * t;
    }

    /// <summary>
    /// 按照 alignDivisions 拆分 90°，以第一个被选中顶点为基准，对所有选中点做水平/垂直对齐
    /// </summary>
    private void AlignSelectedPoints(int divisions) {
        foreach (TamShapeRegion points in shape.regions.items) {
            // 1. 把当前 shape.points 转成 2D 列表
            var pts2D = new List<Vector2>();
            foreach (var v in points.items) pts2D.Add(new Vector2(v.x, v.y));

            // 2. 选中顶点的索引列表
            var selList = new List<int>(selected);

            // 3. 基准点 = selList[0]
            int baseIdx = selList[0];
            Vector2 basePos = pts2D[baseIdx];

            // 4. 找“最远点”来决定方向
            int farIdx = baseIdx;
            float maxD = -1f;
            foreach (int idx in selList) {
                float d = Vector2.Distance(basePos, pts2D[idx]);
                if (d > maxD) { maxD = d; farIdx = idx; }
            }
            Vector2 dir = (pts2D[farIdx] - basePos).normalized;
            float angle = Mathf.Repeat(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 360f, 360f);

            // 5. 生成候选角度列表：0, step, 2*step, ... ,360
            float step = 90f / divisions;
            float bestAng = 0f, bestDiff = float.MaxValue;
            for (float a = 0f; a < 360f; a += step) {
                float diff = Mathf.Abs(Mathf.DeltaAngle(angle, a));
                if (diff < bestDiff) {
                    bestDiff = diff;
                    bestAng = a;
                }
            }

            // 6. 决定是“水平对齐” 还是 “垂直对齐”
            //    根据 bestAng 对 180° 取模，再看是否在 [-45,45]
            float mod180 = Mathf.Repeat(bestAng, 180f);
            bool doHorizontal = mod180 <= 45f || mod180 >= 135f;

            // 7. 对 selList 中除 baseIdx 外的每个点做对齐
            Undo.RecordObject(shape, "Align Points");
            for (int i = 1; i < selList.Count; i++) {
                int idx = selList[i];
                Vector3 p = points[idx];
                if (doHorizontal)
                    p.y = basePos.y;    // 只改 Y 
                else
                    p.x = basePos.x;    // 只改 X
                points.items[idx] = p;
            }
        }
    }

    const double scale = 1000;
    Paths64 getPaths64(List<List<Vector2>> regions) {
        Paths64 result = new Paths64();
        foreach (List<Vector2> region in regions) {
            Path64 path = new Path64();
            result.Add(path);
            foreach (Vector2 point in region) {
                path.Add(new Point64((long)(point.x * scale), (long)(point.y * scale)));
            }
        }
        return result;
    }
    List<List<Vector2>> getVectorFromPaths64(Paths64 paths) {
        List<List<Vector2>> result = new List<List<Vector2>>();
        foreach (var path in paths) {
            var region = new List<Vector2>(path.Count);
            foreach (var pt in path)
                region.Add(new Vector2((float)(pt.X / scale), (float)(pt.Y / scale)));
            result.Add(region);
        }
        return result;
    }

    void DoBoolean(BooleanOp op) {
        if (otherShape == null) {
            Debug.LogWarning("请先在 “Boolean Target” 填入另一个 TamShape");
            return;
        }

        // 2. 转成 Path64（整型精度）

        Paths64 subj = getPaths64(shape.GetWorldPaths());
        Paths64 clip = getPaths64(otherShape.GetWorldPaths());
        // 3. 根据选项
        Clipper2Lib.ClipType clipperOp = Clipper2Lib.ClipType.Difference;
        switch (op) {
            case BooleanOp.Difference: clipperOp = Clipper2Lib.ClipType.Difference; break;
            case BooleanOp.Union: clipperOp = Clipper2Lib.ClipType.Union; break;
            case BooleanOp.Intersection: clipperOp = Clipper2Lib.ClipType.Intersection; break;
            case BooleanOp.Xor: clipperOp = Clipper2Lib.ClipType.Xor; break;
            default:
                return;
        }
        var solutionTree = new PolyPath64();

        // 3) 调用 BooleanOp（或具体的 Difference/Union 等方法的重载）
        //    下面以 Difference 为例，NonZero 填充规则，precision=1
        var solution = new PolyTree64();
        Clipper.BooleanOp(
            Clipper2Lib.ClipType.Difference,
            subj,
            clip,
            solution,  // ← 传进去，这里就会填充 Tree 而不是返回扁平列表
            Clipper2Lib.FillRule.NonZero
        );

        // 2) 遍历 PolyTree，提取所有环（外环 + 洞环）
        var merged = new List<List<Vector2>>();
        float invScale = 1f / (float)scale;

        void Traverse(PolyPath64 node) {
            // **use Polygon, not Contour** :contentReference[oaicite:0]{index=0}
            var poly = node.Polygon;
            if (poly != null && poly.Count > 0) {
                var path = poly
                  .Select(p => new Vector2(p.X * invScale, p.Y * invScale))
                  .ToList();
                // **holes must be reversed** so Unity/Collider sees them as holes
                //if (node.IsHole) path.Reverse(); //这里不需要反转，因为Clipper2Lib已经反转过了
                Debug.Log($"isHole={node.IsHole}");
                merged.Add(path);
            }
            // **recurse into children** (these are the hole‑islands, etc.)
            for (int i = 0; i < node.Count; i++) {
                Traverse(node[i]);
            }
        }

        // 根节点的每个直接子节点都是一个外环（会带它的洞作为 Childs）
        for (int i = 0; i < solution.Count; i++) {
            Traverse(solution[i]);
        }

        if (merged.Count == 0) {
            Debug.LogWarning("布尔运算结果为空");
            return;
        }

        var newMerged = MakeSlitPolygons(merged);

        // 5. 写回 TamShape 并标记脏
        Undo.RecordObject(shape, "Boolean Operation");
        shape.SetPaths(newMerged);
        EditorUtility.SetDirty(shape);
        UpdateMeshAndCollider(shape);
    }

    // 辅助结构：把一个洞连到某个外环的哪个顶点上
    class Connection {
        public List<Vector2> hole;    // 洞的顶点
        public int outerIdx;          // 外环上一条顶点索引
        public int holeIdx;           // 洞环上一条顶点索引
    }

    List<List<Vector2>> MakeSlitPolygons(List<List<Vector2>> regions) {
        // 1) 分离：正面积是外环，负面积是洞环
        var outers = new List<List<Vector2>>();
        var holes = new List<List<Vector2>>();
        foreach (var r in regions)
            if (SignedArea(r) > 0) outers.Add(r);
            else holes.Add(r);

        var results = new List<List<Vector2>>();

        // 2) 针对每个外环，收集属于它的洞
        foreach (var outer in outers) {
            // centroid 用来判断点-in-poly
            Vector2 oCent = ComputeCentroid(outer);

            // 2.1) 找出在 outer 内部的洞环
            var myHoles = holes
                .Where(h => PointInPolygon(ComputeCentroid(h), outer))
                .ToList();

            // 没洞就直接当孤环
            if (myHoles.Count == 0) {
                results.Add(new List<Vector2>(outer));
                continue;
            }

            // 3) 对每个洞，找出最短连线对 (outerIdx, holeIdx)
            var conns = new List<Connection>();
            for (int hi = 0; hi < myHoles.Count; hi++) {
                var hole = myHoles[hi];
                float best = float.MaxValue;
                int bo = 0, bh = 0;
                for (int i = 0; i < outer.Count; i++)
                    for (int j = 0; j < hole.Count; j++) {
                        float d = Vector2.SqrMagnitude(outer[i] - hole[j]);
                        if (d < best) { best = d; bo = i; bh = j; }
                    }
                conns.Add(new Connection {
                    hole = hole,
                    outerIdx = bo,
                    holeIdx = bh
                });
            }

            // 4) 把这些洞按照在 outer 上的索引从小到大排个序
            conns.Sort((a, b) => a.outerIdx.CompareTo(b.outerIdx));

            // 5) 生成一个“多缝”环
            var slitLoop = new List<Vector2>();
            int oCount = outer.Count;
            int start = conns[0].outerIdx;
            // 从 start 开始，绕 outer 走一圈
            for (int step = 0; step < oCount; step++) {
                int oi = (start + step) % oCount;
                // ---- 这次是外环的正常添加 ----
                slitLoop.Add(outer[oi]);

                // 如果这条外环顶点上正好有洞要连，就插入那个洞的缝
                foreach (var c in conns.Where(x => x.outerIdx == oi)) {
                    // 顺时针把洞环绕一圈
                    for (int k = 0; k < c.hole.Count; k++) {
                        int hi = (c.holeIdx + k) % c.hole.Count;
                        slitLoop.Add(c.hole[hi]);
                    }
                    // 再回到洞的连接点
                    slitLoop.Add(c.hole[c.holeIdx]);

                    // 最后回到外环顶点，继续外环
                    slitLoop.Add(outer[oi]);
                }
            }

            // —— 6) 扫描重复点，把后续的重复点沿边缘方向退让 gap —— 
            const float gap = 0.0001f;
            int n = slitLoop.Count;
            // 6.1) 收集每个坐标出现的索引列表
            var indexMap = new Dictionary<Vector2, List<int>>();
            for (int i = 0; i < n; i++) {
                var pt = slitLoop[i];
                if (!indexMap.TryGetValue(pt, out var list)) {
                    list = new List<int>();
                    indexMap[pt] = list;
                }
                list.Add(i);
            }
            // 6.2) 对出现次数>1的坐标，从第2个开始做退让
            foreach (var kv in indexMap) {
                var ids = kv.Value;
                if (ids.Count <= 1) continue;

                // 对每个重复点（跳过 ids[0]，保留一个原位）
                for (int k = 1; k < ids.Count; k++) {
                    int idx = ids[k];
                    // 找前后邻居
                    int prev = (idx - 1 + n) % n;
                    int next = (idx + 1) % n;

                    // 计算两条边的方向向量并平均
                    Vector2 inDir = (slitLoop[idx] - slitLoop[prev]).normalized;
                    Vector2 outDir = (slitLoop[next] - slitLoop[idx]).normalized;
                    Vector2 dir = (inDir + outDir).normalized;

                    // 如果 inDir + outDir 几乎抵消，则用 inDir 的法线
                    if (dir.sqrMagnitude < 1e-6f)
                        dir = new Vector2(-inDir.y, inDir.x);

                    // 退让
                    slitLoop[idx] += dir * gap;
                }
            }
            results.Add(slitLoop);
        }

        return results;
    }

    // ——— 以下是两个小工具 ———

    // 有向面积 (>0 CCW, <0 CW)
    double SignedArea(List<Vector2> pts) {
        double a = 0;
        for (int i = 0, n = pts.Count; i < n; i++) {
            var p = pts[i];
            var q = pts[(i + 1) % n];
            a += p.x * q.y - q.x * p.y;
        }
        return a * 0.5;
    }

    // 多边形质心
    Vector3 ComputeCentroid(List<Vector2> poly) {
        double A = 0, Cx = 0, Cy = 0;
        for (int i = 0, n = poly.Count; i < n; i++) {
            var p = poly[i];
            var q = poly[(i + 1) % n];
            double cross = p.x * q.y - q.x * p.y;
            A += cross;
            Cx += (p.x + q.x) * cross;
            Cy += (p.y + q.y) * cross;
        }
        A *= 0.5;
        if (Mathf.Abs((float)A) < 1e-9f)
            return poly.Aggregate(Vector2.zero, (s, p) => s + p) / poly.Count;
        Cx /= (6 * A); Cy /= (6 * A);
        return new Vector3((float)Cx, (float)Cy, 0);
    }

    // 点-in-多边形（射线法）
    bool PointInPolygon(Vector2 pt, List<Vector2> poly) {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++) {
            var pi = poly[i]; var pj = poly[j];
            bool intersect = ((pi.y > pt.y) != (pj.y > pt.y))
                          && (pt.x < (pj.x - pi.x) * (pt.y - pi.y) / (pj.y - pi.y) + pi.x);
            if (intersect) inside = !inside;
        }
        return inside;
    }



}














/// <summary>
/// -------------------------------- 封闭区域填充算法 --------------------------------
/// </summary>
public static class Triangulator {
    public static List<int> Triangulate(List<Vector2> points) {
        List<int> indices = new List<int>();

        int n = points.Count;
        if (n < 3) return indices;

        int[] V = new int[n];
        if (Area(points) > 0) {
            for (int v = 0; v < n; v++) V[v] = v;
        } else {
            for (int v = 0; v < n; v++) V[v] = (n - 1) - v;
        }

        int nv = n;
        int count = 2 * nv;
        for (int v = nv - 1; nv > 2;) {
            if ((count--) <= 0) return indices; // Prevent infinite loop

            int u = v; if (nv <= u) u = 0;
            v = u + 1; if (nv <= v) v = 0;
            int w = v + 1; if (nv <= w) w = 0;

            if (Snip(points, u, v, w, nv, V)) {
                int a = V[u], b = V[v], c = V[w];
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                for (int s = v, t = v + 1; t < nv; s++, t++) V[s] = V[t];
                nv--;
                count = 2 * nv;
            }
        }

        return indices;
    }

    private static float Area(List<Vector2> points) {
        int n = points.Count;
        float A = 0.0f;
        for (int p = n - 1, q = 0; q < n; p = q++) {
            Vector2 pval = points[p];
            Vector2 qval = points[q];
            A += pval.x * qval.y - qval.x * pval.y;
        }
        return A * 0.5f;
    }

    private static bool Snip(List<Vector2> points, int u, int v, int w, int n, int[] V) {
        Vector2 A = points[V[u]];
        Vector2 B = points[V[v]];
        Vector2 C = points[V[w]];

        if (Vector3.Cross(B - A, C - B).z <= Mathf.Epsilon) return false;

        for (int p = 0; p < n; p++) {
            if (p == u || p == v || p == w) continue;
            Vector2 P = points[V[p]];
            if (PointInTriangle(P, A, B, C)) return false;
        }

        return true;
    }

    private static bool PointInTriangle(Vector2 P, Vector2 A, Vector2 B, Vector2 C) {
        float ax = C.x - B.x; float ay = C.y - B.y;
        float bx = A.x - C.x; float by = A.y - C.y;
        float cx = B.x - A.x; float cy = B.y - A.y;
        float apx = P.x - A.x; float apy = P.y - A.y;
        float bpx = P.x - B.x; float bpy = P.y - B.y;
        float cpx = P.x - C.x; float cpy = P.y - C.y;

        float aCROSSbp = ax * bpy - ay * bpx;
        float cCROSSap = cx * apy - cy * apx;
        float bCROSScp = bx * cpy - by * cpx;

        return (aCROSSbp >= 0.0f) && (bCROSScp >= 0.0f) && (cCROSSap >= 0.0f);
    }
}
