using UnityEngine;

[CreateAssetMenu(menuName = "Tray/TrayModeBase/TrayModeLiner")]
public class  TrayModeLiner : TrayModeBase {
    public float speed = 1f;
    public float angle = 0f;
    public float space = 1f;

    public override Vector2 getPosition(int index, float time) {
        return Vector2.zero;
    }
}
