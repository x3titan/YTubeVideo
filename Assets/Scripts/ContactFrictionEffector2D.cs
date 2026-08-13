using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ContactFrictionEffector2D : MonoBehaviour {
    [Tooltip("传送带表面线速度 (m/s)")]
    public float beltSpeed = 2f;
    [Tooltip("摩擦系数 (0–1)")]
    public float frictionCoeff = 0.5f;

    private void OnCollisionStay2D(Collision2D coll) {
        Rigidbody2D rb = coll.rigidbody;
        if (rb == null) return;

        foreach (ContactPoint2D cp in coll.contacts) {
            Vector2 normal = cp.normal;
            Vector2 tangent = new Vector2(-normal.y, normal.x);

            // 获取接触点处的速度
            Vector2 pointVel = rb.GetPointVelocity(cp.point);
            float vAlongT = Vector2.Dot(pointVel, tangent);

            // 计算滑移差和摩擦力大小
            float slip = beltSpeed * 1.12f - vAlongT; //速度需要修正x1.12
            float F = slip * frictionCoeff * rb.mass / Time.fixedDeltaTime;

            // 在接触点施加切向力，产生扭矩和滚动
            rb.AddForceAtPosition(tangent * F, cp.point, ForceMode2D.Force);
        }
    }
}
