using UnityEngine;

public class TrayMover : MonoBehaviour {
    [Tooltip("运动速度")]
    public float speed = 1f;
    [Tooltip("运动方向角度 (度)，0°=向右，90°=向上")]
    [Range(0f, 360f)]
    public float angle = 90f;
    [Tooltip("循环距离，单位同 spacing")]
    public float travelDistance = 10f;

    // **由外部设置的初始位置**
    [HideInInspector] public Vector3 startPos;

    // 运行时计算好的方向向量
    Vector3 _dir;

    void Start() {
        // 根据 angle 计算方向向量
        float rad = angle * Mathf.Deg2Rad;
        _dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f).normalized;
    }

    void Update() {
        // 1. 沿方向运动
        Vector3 p = transform.localPosition + _dir * speed * Time.deltaTime;

        // 2. 计算“已走距离”
        float moved = Vector3.Dot(p - startPos, _dir);

        // 3. 到达循环距离就回到 startPos
        if (moved >= travelDistance)
            p = startPos;

        transform.localPosition = p;
    }
}