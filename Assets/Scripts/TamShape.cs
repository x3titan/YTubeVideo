using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单一闭合区域定义（外轮廓或孔洞）
/// </summary>
[System.Serializable]
public class TamShapeRegion {
    [Tooltip("所有独立闭合区域")]
    public List<Vector3> items = new List<Vector3>();

    // 可选：为了方便访问，提供索引器、Count 等
    public int Count => items.Count;
    public Vector3 this[int i] => items[i];
    public void Add(Vector3 r) => items.Add(r);
    public void Clear() => items.Clear();


    public TamShapeRegion() : base() {
    }

    public TamShapeRegion(TamShapeRegion src) {
        if (src == null) {
            Clear();
        } else {
            Assign(src);
        }
    }

    public void Assign(TamShapeRegion src) {
        Clear();
        items.Capacity = src.Count;
        foreach (Vector3 v in src.items) {
            Add(v);
        }
    }
}


/// <summary>
/// 多区域容器，便于后续扩展
/// </summary>
[System.Serializable]
public class TamShapeRegions {
    [Tooltip("所有独立闭合区域")]
    public List<TamShapeRegion> items = new List<TamShapeRegion>();

    // 可选：为了方便访问，提供索引器、Count 等
    public int Count => items.Count;
    public TamShapeRegion this[int i] => items[i];
    public void Add(TamShapeRegion r) => items.Add(r);
    public void Clear() => items.Clear();

    public void assign(TamShapeRegions src) {
        Clear();
        items.Capacity = src.Count;
        foreach (TamShapeRegion v in src.items) {
            Add(new TamShapeRegion(v));
        }
    }
}

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(PolygonCollider2D))]
public class TamShape : MonoBehaviour {
    [HideInInspector] public Color fillColor = new Color(1f, 1f, 1f, 0.3f); // 默认半透明白色
    public bool isEditing = false;
    public enum EditMode {
        PointEdit, // 顶点编辑模式
        ModeA      // 你自定义的模式A
    }

    [HideInInspector]
    public EditMode editMode = EditMode.PointEdit;

    [Header("区域列表 (多闭合曲线)")]
    [Tooltip("每个 TamShapeRegion 定义一个闭合顶点环，可作为外轮廓或孔洞")]
    public TamShapeRegions regions = new TamShapeRegions();

    [Range(1, 128)]
    [HideInInspector] public int rotationSplit = 1;  // 1 或 0 当作不生效，>=2 时才做旋转对称
    [HideInInspector] public bool mirrorX = false;   // 启用左右镜像
    [HideInInspector] public bool mirrorY = false;   // 启用上下镜像

    private MaterialPropertyBlock _mpb;
    private Renderer _renderer;
    private MeshFilter _mf;
    private PolygonCollider2D _pc2;

    private void OnEnable() { ApplyFillColor(); }
    private void Start() { ApplyFillColor(); }
    private void OnValidate() { ApplyFillColor(); }

    public void ApplyFillColor() {
        if (_renderer == null) _renderer = GetComponent<Renderer>();
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_Color", fillColor); // 注意 "_Color" 必须是材质支持的属性
        _renderer.SetPropertyBlock(_mpb);
    }

    /// <summary>
    /// 返回所有区域在世界坐标下的顶点列表，用于布尔运算。外轮廓和孔洞次序由列表顺序决定。
    /// </summary>
    public List<List<Vector2>> GetWorldPaths() {
        var all = new List<List<Vector2>>(regions.Count);
        foreach (var region in regions.items) {
            var list = new List<Vector2>(region.Count);
            foreach (var p in region.items)
                list.Add(transform.TransformPoint(p));
            all.Add(list);
        }
        return all;
    }

    /// <summary>
    /// 批量设置所有区域，并重建 Mesh 与 Collider
    /// </summary>
    public void SetPaths(List<List<Vector2>> worldPaths) {
        regions.Clear();
        foreach (var wp in worldPaths) {
            var region = new TamShapeRegion();
            foreach (var w in wp)
                region.Add(transform.InverseTransformPoint(w));
            regions.Add(region);
        }
    }

    public void SetLocalPaths(List<List<Vector2>> localPaths) {
        regions.Clear();
        foreach (var wp in localPaths) {
            var region = new TamShapeRegion();
            foreach (var w in wp)
                region.Add(w);
            regions.Add(region);
        }
    }
}
