using UnityEngine;

public class DeleteActor : MonoBehaviour {

    [SerializeField] public int threshold = 3;

    private BoxCollider2D _detector;

    void Awake() {
        _detector = GetComponent<BoxCollider2D>();
        // 确保它是 Trigger，否则会卡住物理引擎
        _detector.isTrigger = true;
    }

    void Update() {
        // 用区域的 world bounds 来做 OverlapBoxAll
        Vector2 center = _detector.bounds.center;
        Vector2 size = _detector.bounds.size;
        // 0f 表示不旋转；如果你的区域有旋转，需要传 _detector.transform.eulerAngles.z
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f);

        // 过滤掉自己
        int count = 0;
        foreach (var c in hits)
            if (c.gameObject != gameObject)
                count++;

        // 超出阈值，就逐个删
        if (count > threshold) {
            foreach (var c in hits)
                if (c.gameObject != gameObject)
                    Destroy(c.gameObject);
        }
    }

    // Scene 视图里画出检测框，方便调试
    void OnDrawGizmosSelected() {
        var c = GetComponent<BoxCollider2D>();
        if (c == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}