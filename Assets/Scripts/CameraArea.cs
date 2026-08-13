using UnityEngine;

[DisallowMultipleComponent]
public class CameraArea : MonoBehaviour {
    [Header("Area Name Settings")]
    [Tooltip("是否使用物体名称作为区域名称，若勾选则忽略 Custom Name 字段")]
    public bool useObjectName = true;

    [Tooltip("当 UseObjectName 为 false 时，使用此自定义名称")]
    public string customName;

    [Header("Region Size")]
    [Tooltip("此区域在世界坐标系下的宽度和高度（单位：世界单位），Camera 会完整地框住它")]
    public Vector2 regionSize;

    [Header("Aspect Ratio Settings")]
    [Tooltip("是否锁定区域的宽高比，启用后根据所选比例自动调整尺寸")]
    public bool lockAspectRatio = false;

    [Tooltip("常用宽高比预设")]
    public AspectRatioType aspectRatioPreset = AspectRatioType.AR_16_9;

    [Tooltip("自定义宽高比，仅在预设选择 Custom 时生效 (Width : Height)")]
    public Vector2 customAspectRatio = new Vector2(16, 9);

    [Header("Gizmo Settings")]
    [Tooltip("在编辑器中是否绘制区域边框")]
    public bool showGizmo = true;

    /// <summary>
    /// 只读区域名称，供外部调用
    /// </summary>
    public string AreaName {
        get {
            if (useObjectName)
                return gameObject.name;
            return !string.IsNullOrEmpty(customName) ? customName : gameObject.name;
        }
    }

#if UNITY_EDITOR
    private void OnValidate() {
        // 名称字段逻辑
        if (useObjectName) {
            customName = string.Empty;
        }

        // 锁定宽高比逻辑
        if (lockAspectRatio) {
            Vector2 ratio = GetAspectRatioVector();
            if (ratio.x > 0 && ratio.y > 0) {
                // 以宽度为基准，自动计算高度
                regionSize.y = regionSize.x * ratio.y / ratio.x;
            }
        }
    }
#endif

    // 根据预设或自定义返回宽高比向量
    private Vector2 GetAspectRatioVector() {
        switch (aspectRatioPreset) {
            case AspectRatioType.AR_4_3:
                return new Vector2(4, 3);
            case AspectRatioType.AR_1_1:
                return new Vector2(1, 1);
            case AspectRatioType.AR_21_9:
                return new Vector2(21, 9);
            case AspectRatioType.Custom:
                return customAspectRatio;
            case AspectRatioType.AR_16_9:
            default:
                return new Vector2(16, 9);
        }
    }

    // 在编辑器中绘制区域边框，方便场景布局
    private void OnDrawGizmos() {
        if (!showGizmo)
            return;

        Gizmos.color = Color.yellow;
        Vector3 center = transform.position;
        Vector3 size = new Vector3(regionSize.x, regionSize.y, 0f);
        Gizmos.DrawWireCube(center, size);
    }

    // 常用宽高比枚举
    public enum AspectRatioType {
        AR_16_9,
        AR_4_3,
        AR_1_1,
        AR_21_9,
        Custom
    }
}
