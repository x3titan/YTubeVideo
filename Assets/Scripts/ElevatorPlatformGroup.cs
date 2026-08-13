#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

[ExecuteAlways]
public class ElevatorPlatformGroup : MonoBehaviour {
    [Header("平台配置")]
    [Tooltip("单个平台 Prefab (请挂上 PlatformMover)")]
    public GameObject platformPrefab;
    [Tooltip("平台数量")]
    public int count = 5;
    [Tooltip("相邻平台沿排列方向的间距")]
    public float spacing = 2f;
    [Tooltip("排列方向角度 (度)，0°=向右，90°=向上")]
    [Range(0f, 360f)]
    public float layoutAngle = 90f;

    [Header("运动参数 (将传给每个 PlatformMover)")]
    [Tooltip("运动速度")]
    public float speed = 1f;

    // 循环距离 = spacing * count
    float travelDistance => spacing * count;

    void OnValidate() {
        // 确保只有一个延迟调用
        EditorApplication.delayCall -= RefreshTrays;
        EditorApplication.delayCall += RefreshTrays;
    }

    void RefreshTrays() {
        if (!Application.isEditor || Application.isPlaying || platformPrefab == null)
            return;

        // —— 1. 删除旧的所有子平台 ——
        var olds = new List<Transform>();
        foreach (Transform t in transform) olds.Add(t);
        foreach (var t in olds) DestroyImmediate(t.gameObject);

        // —— 2. 计算排列方向向量 ——
        float rad = layoutAngle * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);

        // —— 3. 生成新的平台实例 ——
        for (int i = 0; i < count; i++) {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(platformPrefab, transform);
            go.name = $"{platformPrefab.name}_{i:D2}";

            // 计算并设置局部位置
            float offset = i * spacing;
            Vector3 localPos = dir * offset;
            go.transform.localPosition = localPos;

            // 拿到 TrayMover，赋运动参数 & 初始位置
            var mover = go.GetComponent<TrayMover>();
            if (mover != null) {
                mover.speed = speed;
                mover.angle = layoutAngle;
                mover.travelDistance = travelDistance;
                mover.startPos = Vector3.zero;
            }
        }

        // 完成后移除延迟调用，避免重复
        EditorApplication.delayCall -= RefreshTrays;
    }
}
#endif