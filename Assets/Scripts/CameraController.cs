using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraController : MonoBehaviour {
    [Header("—— 引用设置 ——")]
    [Tooltip("要控制的正交相机")]
    public Camera cam;

    [Tooltip("挂载所有 CameraArea 的父物体")]
    public Transform areasParent;

    [Header("—— 切换设置 ——")]
    [Tooltip("默认过渡时长（秒），当不传或 <= 0 时使用此值")]
    public float transitionDuration = 1f;

    // 内部字典，areaName → CameraArea
    private Dictionary<string, CameraArea> areas = new Dictionary<string, CameraArea>();

    /// <summary>
    /// 过渡算法枚举
    /// </summary>
    public enum MoveAlgorithm {
        EaseInOut,  // 中间快两头慢
        Instant,    // 闪现
        EaseOut     // 先快后慢
    }

    void Awake() {
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (areasParent == null) {
            areasParent = transform.Find("Areas");
            if (areasParent == null)
                Debug.LogError("找不到名为 \"Areas\" 的子物体，请检查层级结构！");
        }

        // 收集所有区域
        foreach (var area in areasParent.GetComponentsInChildren<CameraArea>()) {
            string key = area.AreaName;
            if (string.IsNullOrEmpty(key)) {
                Debug.LogWarning(area.name + " 的 AreaName 为空，跳过注册");
                continue;
            }
            if (areas.ContainsKey(key))
                Debug.LogWarning("重复的 AreaName: " + key);
            else
                areas[key] = area;
        }
    }

    /// <summary>
    /// 切换到指定区域：位置 & 大小根据算法 & 时间过渡
    /// </summary>
    /// <param name="areaName">区域名称</param>
    /// <param name="algorithm">过渡算法</param>
    /// <param name="duration">过渡时长（秒），<=0 时使用默认 transitionDuration</param>
    public void MoveToArea(string areaName, MoveAlgorithm algorithm = MoveAlgorithm.EaseInOut, float duration = -1f) {
        if (!areas.TryGetValue(areaName, out var area)) {
            Debug.LogWarning($"不存在名为 “{areaName}” 的 CameraArea");
            return;
        }

        Vector3 targetPos = new Vector3(
            area.transform.position.x,
            area.transform.position.y,
            cam.transform.position.z
        );
        float targetSize = CalculateOrthographicSize(area.regionSize);

        float moveTime = (duration > 0f) ? duration : transitionDuration;

        // Instant 或无时长情况下直接跳转
        if (algorithm == MoveAlgorithm.Instant || moveTime <= 0f) {
            cam.transform.position = targetPos;
            cam.orthographicSize = targetSize;
            return;
        }

        StopAllCoroutines();
        StartCoroutine(TransitionRoutine(targetPos, targetSize, moveTime, algorithm));
    }

    /// <summary>
    /// 协程版切换区域：可在协程中顺序执行，并等待过渡完成
    /// </summary>
    public IEnumerator MoveToAreaRoutine(string areaName, MoveAlgorithm algorithm = MoveAlgorithm.EaseInOut, float duration = -1f) {
        if (!areas.TryGetValue(areaName, out var area)) {
            Debug.LogWarning($"不存在名为 “{areaName}” 的 CameraArea");
            yield break;
        }

        Vector3 targetPos = new Vector3(
            area.transform.position.x,
            area.transform.position.y,
            cam.transform.position.z
        );
        float targetSize = CalculateOrthographicSize(area.regionSize);

        float moveTime = (duration > 0f) ? duration : transitionDuration;

        if (algorithm == MoveAlgorithm.Instant || moveTime <= 0f) {
            cam.transform.position = targetPos;
            cam.orthographicSize = targetSize;
            yield break;
        }

        yield return StartCoroutine(TransitionRoutine(targetPos, targetSize, moveTime, algorithm));
    }

    // 根据区域大小 & 相机宽高比，计算 orthographicSize
    float CalculateOrthographicSize(Vector2 region) {
        float halfH = region.y * 0.5f;
        float halfW = (region.x * 0.5f) / cam.aspect;
        return Mathf.Max(halfH, halfW);
    }

    IEnumerator TransitionRoutine(Vector3 targetPos, float targetSize, float duration, MoveAlgorithm algorithm) {
        Vector3 startPos = cam.transform.position;
        float startSize = cam.orthographicSize;
        float t = 0f;

        while (t < 1f) {
            t += Time.deltaTime / duration;
            float tClamped = Mathf.Clamp01(t);
            float tSmooth;

            switch (algorithm) {
                case MoveAlgorithm.EaseInOut:
                    tSmooth = Mathf.SmoothStep(0f, 1f, tClamped);
                    break;
                case MoveAlgorithm.EaseOut:
                    tSmooth = Mathf.Sin(tClamped * Mathf.PI * 0.5f);
                    break;
                default:
                    tSmooth = tClamped;
                    break;
            }

            cam.transform.position = Vector3.Lerp(startPos, targetPos, tSmooth);
            cam.orthographicSize = Mathf.Lerp(startSize, targetSize, tSmooth);
            yield return null;
        }

        cam.transform.position = targetPos;
        cam.orthographicSize = targetSize;
    }
}
