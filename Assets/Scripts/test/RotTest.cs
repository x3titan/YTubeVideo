using UnityEngine;

public class RotTest : MonoBehaviour {
    [SerializeField] public float speed = 1f;
    private Rigidbody2D _rb;

    void Awake() {
        _rb = GetComponent<Rigidbody2D>();
        // 确保是 Kinematic 模式
        _rb.bodyType = RigidbodyType2D.Kinematic;
    }

    void FixedUpdate() {
        Vector2 nextPos = _rb.position + Vector2.right * speed * Time.fixedDeltaTime;
        // 用物理接口平滑移动
        _rb.MovePosition(nextPos);
    }
}