using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[ExecuteAlways]
public class TrayGroupV2 : MonoBehaviour {
    public enum LayoutMode {
        Line,   //一条直线
        Arc,    //圆弧
        Circle, //整圆
    }

    public enum TrackMode {
        LayoutLine,     //沿排列线移动
        Pan,            //平移
    }

    public enum MoveMode {
        LineLoop,   //线性循环
        SinShake,   //正弦波动
        Disabled,   //不控制移动
    }

    public IndependentClock clock = new IndependentClock();

    public float maxJumpDistance = 1f;    // 跳变阈值，单位世界坐标
    
    public GameObject trayPrefab;
    [Header("模式选择")]
    [Tooltip("排列模式")] public LayoutMode layoutMode = LayoutMode.Line;
    [Tooltip("运动轨迹")] public TrackMode trackMode = TrackMode.LayoutLine;
    [Tooltip("运动模式")] public MoveMode moveMode = MoveMode.LineLoop;

    [Header("排列参数")]
    public int count = 10;
    public float spacing = 1.5f;
    [Range(0, 360)] public float layoutAngle = 90f;
    public float radius = 2f;
    public int startColorIndex = -1;

    [Header("运动参数")]
    public float speed = 1f;
    public float shakeDist = 2f;

    float loopDistance => count * spacing;
    float pingPongDist => (count - 1) * spacing * 2f;

    // 编辑器中参数更新时自动重建
    void OnValidate() {
        EditorApplication.delayCall -= RebuildTrays;
        EditorApplication.delayCall += RebuildTrays;
    }

    void RebuildTrays() {
        if (!Application.isEditor || Application.isPlaying || trayPrefab == null) return;

        // 1. 清空旧的
        var olds = new List<Transform>();
        foreach (Transform t in transform) olds.Add(t);
        foreach (var t in olds) DestroyImmediate(t.gameObject);

        // 3. 生成新 Tray 并记录它们的基准偏移
        for (int i = 0; i < count; i++) {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(trayPrefab, transform);
            go.name = $"{trayPrefab.name}_{i:D2}";
            go.transform.localPosition = getOriginalPos(i);
            if (startColorIndex>=0) {
                //在这里查颜色字典，根据i获得颜色值并修改go的颜色，查询go是否有子物体，如果有则赋予第一个子物体"配色"
                // —— 从颜色库拿到主色/配色和名称 —— 
                var entry = ColorLibrary.GetEntry(startColorIndex + i);

                // —— 把“主色”应用到 go 本体 —— 
                var primary = entry.Primary;
                if (go.TryGetComponent<SpriteRenderer>(out var sr)) {
                    sr.color = primary;
                } else if (go.TryGetComponent<MeshRenderer>(out var mr) && mr.material.HasProperty("_Color")) {
                    mr.material.color = primary;
                }

                // —— 如果有子物体，就把“配色”赋给第一个子物体 —— 
                if (go.transform.childCount > 0) {
                    var child = go.transform.GetChild(0).gameObject;
                    var secondary = entry.Secondary;

                    if (child.TryGetComponent<SpriteRenderer>(out var csr)) {
                        csr.color = secondary;
                    } else if (child.TryGetComponent<MeshRenderer>(out var cmr) && cmr.material.HasProperty("_Color")) {
                        cmr.material.color = secondary;
                    }
                }
            }
        }

        EditorApplication.delayCall -= RebuildTrays;
    }

    void FixedUpdate() {
        if (Application.isPlaying && moveMode != MoveMode.Disabled) {
            int i = 0;
            foreach (Transform child in transform) {
                // 1) 计算本地坐标
                float dist = getCurrentDist(i);
                Vector3 localPos = getPositionByDist(dist);

                // 2) 把本地坐标转换成世界坐标
                Vector2 worldPos = transform.TransformPoint(localPos);

                // 3) 尝试用 Rigidbody2D 物理移动
                var rb2d = child.GetComponent<Rigidbody2D>();
                if (rb2d != null) {
                    // 当前刚体世界坐标
                    Vector2 curr = rb2d.position;
                    float delta = Vector2.Distance(curr, worldPos);

                    if (delta <= maxJumpDistance) {
                        // 小位移走物理，保证正常碰撞
                        rb2d.MovePosition(worldPos);
                    } else {
                        // 跳变太大，绕过物理直接定位
                        child.localPosition = localPos;
                    }
                } else {
                    // 回退：没有刚体就直接改 Transform
                    child.localPosition = localPos;
                }
                i++;
            }
        }
    }

    private Vector3 getPositionByDist(float dist) {
        if (trackMode == TrackMode.LayoutLine) {
            if (layoutMode == LayoutMode.Line) {
                float rad = layoutAngle * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                return dir * dist;
            } else if (layoutMode == LayoutMode.Arc) {
                Vector3 result = Vector3.zero;
                float ang = layoutAngle * Mathf.Deg2Rad + dist / radius;
                result.x = radius * MathF.Cos(ang);
                result.y = radius * MathF.Sin(ang);
                return result;
            } else if (layoutMode == LayoutMode.Circle) {
                Vector3 result = Vector3.zero;
                float ang = layoutAngle * Mathf.Deg2Rad + dist / radius;
                result.x = radius * MathF.Cos(ang);
                result.y = radius * MathF.Sin(ang);
                return result;
            }
        } else if (trackMode == TrackMode.Pan) {
        }
        return Vector3.zero;
    }

    private float getCurrentDist(int index) {
        float dist = getOriginalDist(index);
        if (moveMode == MoveMode.LineLoop) {
            dist += clock.time * speed;
        } else if (moveMode == MoveMode.SinShake) {
            dist += Mathf.Cos(clock.time * speed) * shakeDist;
        }
        dist = getFinalDist(dist);
        return dist;
    }

    private float getFinalDist(float dist) {
        if (moveMode == MoveMode.LineLoop) {
            float loopDistance;
            if (layoutMode == LayoutMode.Line) {
                loopDistance = count * spacing;
            } else if (layoutMode == LayoutMode.Arc) {
                loopDistance = count * spacing;
            } else if (layoutMode == LayoutMode.Circle) {
                loopDistance = radius * 2 * MathF.PI;
            } else {
                loopDistance = count * spacing;
            }
            float offset = dist % loopDistance;
            return offset;
        } else if (moveMode == MoveMode.SinShake) {
            return dist;
        } else return dist;
    }

    private float getOriginalDist(int index) {
        if (layoutMode == LayoutMode.Line) {
            return index * spacing;
        } else if (layoutMode == LayoutMode.Arc) {
            return index * spacing;
        } else if (layoutMode == LayoutMode.Circle) {
            if (count < 1) return 0;
            float step = 360f / count;
            float ang = (index * step) * Mathf.Deg2Rad;
            return ang * radius;
        } else return 0;
    }

    private Vector3 getOriginalPos(int index) {
        if (layoutMode == LayoutMode.Line) {
            float rad = layoutAngle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            return dir * (index * spacing);
        } else if (layoutMode == LayoutMode.Arc) {
            float startRad = layoutAngle * Mathf.Deg2Rad;
            float deltaRad = (index * spacing) / radius;
            float rad = startRad + deltaRad;
            return new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * radius;
        } else if (layoutMode == LayoutMode.Circle) {
            if (count < 1) return Vector3.zero;
            float step = 360f / count;
            float ang = layoutAngle + index * step;
            float rad = ang * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * radius;
        } else return Vector3.zero;
    }
}

