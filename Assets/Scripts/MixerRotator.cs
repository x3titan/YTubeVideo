using UnityEngine;

[RequireComponent(typeof(Transform))]
public class MixerRotator : MonoBehaviour {
    public enum RotationMode {
        Continuous,
        Oscillate
    }

    [Header("旋转模式")]
    public RotationMode mode = RotationMode.Continuous;

    [Header("共同参数")]
    [Tooltip("旋转轴 (本地坐标)，例如 Z 轴为 (0,0,1)")]
    public Vector3 rotationAxis = Vector3.forward;

    [Header("连续旋转")]
    [Tooltip("旋转速度，单位：度/秒")]
    public float speed = 90f;

    [Header("往返摆动")]
    [Tooltip("最大摆动角度 (±)")]
    public float amplitude = 45f;
    [Tooltip("摆动频率，单位：Hz（每秒来回次数）")]
    public float frequency = 1f;

    // 记录初始旋转，用于 Oscillate 模式
    private Quaternion _initialRot;
    Rigidbody2D _rb;
    float _initialAngle;

    void Awake() {
        _rb = GetComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;          // 确保是 Kinematic
        _initialAngle = _rb.rotation;                      // 记录初始角度（Z 轴度数）
    }

    void Start() {
        _initialRot = transform.localRotation;
    }

    void FixedUpdate() {
        switch (mode) {
            case RotationMode.Continuous:
                // 每帧累加角度
                float next = _rb.rotation + speed * Time.fixedDeltaTime;
                _rb.MoveRotation(next);
                break;

            case RotationMode.Oscillate:
                // 计算当前摆角，+sin 曲线
                float angle = amplitude * Mathf.Sin(Time.time * frequency * 2f * Mathf.PI);
                _rb.MoveRotation(_initialAngle + angle);
                break;
        }
    }
}
