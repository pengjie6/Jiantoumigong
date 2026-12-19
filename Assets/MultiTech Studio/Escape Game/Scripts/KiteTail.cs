using System.Collections.Generic;
using UnityEngine;

namespace MultiTechStudio.EscapeGame
{
    /// <summary>
    /// 独立新增组件（不改任何现有脚本）：
    /// （旧版）在尾部挂装饰物；新主题已默认关闭，仅保留网格点压制。
    /// ArrowLine 每走一步都是"丢尾、头前伸"，线尾点随之沿路径前移，
    /// 本组件每帧把风筝贴到线尾上 → 点击后线走起来，风筝就像被拉着走。
    ///
    /// 寻迹冲破迷关换皮：新主题改为线头箭头，不再挂尾部风筝。
    /// 新增 showKite 开关（默认 false），关闭时风筝不创建/不渲染，
    /// 但网格点压制（SuppressGridDots）仍保留，玩法与颜色语义不变。
    ///
    /// 注意：本项目 LineRenderer 为世界空间模式（m_UseWorldSpace: 1），
    /// GetPosition 返回的坐标已是世界坐标，不能再做 TransformPoint（会二次变换导致风筝飞出线外）。
    /// </summary>
    [DisallowMultipleComponent]
    public class KiteTail : MonoBehaviour
    {
        [Header("Kite")]
        [Tooltip("新主题默认关闭：不再显示尾部风筝，只保留网格点压制。")]
        public bool showKite = false;             // 寻迹冲破迷关：默认不显示风筝
        public Sprite kiteSprite;                 // 留空则尝试 Resources.Load("Kite Tail")
        [Min(0.5f)] public float kiteScale = 12f; // 风筝宽度 = 线宽 × 该倍数（世界单位）
        public float kiteZ = -1.1f;               // 与线(z=-1)同层略靠前，保证完整可见
        [Min(0f)] public float rotateSpeed = 14f; // 转向平滑度（0 = 瞬时）
        [Range(0f, 1f)] public float trailBack = 0.35f; // 风筝中心拖在线尾后方的比例

        private LineRenderer lr;
        private Transform kite;
        private SpriteRenderer kiteSr;

        // —— 网格点压制 ——
        // GridManager 会复用已实例化的 Dot（重建网格时不重新生成），
        // 所以 Play 中途给 Dot prefab 加组件对旧实例无效。
        // 本组件跟着每条线（每次加载关卡都会新建）一起跑，顺手把旧实例的点也关掉。
        private float dotScanTimer;
        private readonly List<SpriteRenderer> dotRenderers = new List<SpriteRenderer>();

        void Awake()
        {
            lr = GetComponent<LineRenderer>();
            if (lr == null) lr = GetComponentInParent<LineRenderer>();
            if (lr == null) lr = GetComponentInChildren<LineRenderer>();

            if (!showKite) return; // 新主题：不创建风筝

            EnsureKite();

            if (kiteSprite == null)
                kiteSprite = Resources.Load<Sprite>("Kite Tail");
            if (kiteSr != null && kiteSprite != null)
                kiteSr.sprite = kiteSprite;
        }

        void EnsureKite()
        {
            if (kite != null) return;

            var found = transform.Find("KiteTailVisual");
            if (found != null)
            {
                kite = found;
                kiteSr = kite.GetComponentInChildren<SpriteRenderer>();
                return;
            }

            var go = new GameObject("KiteTailVisual");
            kite = go.transform;
            kite.SetParent(transform, false);
            kiteSr = go.AddComponent<SpriteRenderer>();
        }

        void LateUpdate()
        {
            SuppressGridDots();

            if (!showKite) return; // 新主题：不渲染风筝（网格点压制已在上方执行）

            if (lr == null || kite == null) return;
            int n = lr.positionCount;
            if (n < 2) return;

            // 世界空间模式下 GetPosition 已是世界坐标；仅本地空间模式才需要 TransformPoint
            Vector3 tail = lr.GetPosition(0);
            Vector3 next = lr.GetPosition(1);
            if (!lr.useWorldSpace)
            {
                tail = lr.transform.TransformPoint(tail);
                next = lr.transform.TransformPoint(next);
            }
            Vector3 dir = next - tail;
            if (dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize();

            float lineWidth = Mathf.Max(lr.startWidth, lr.endWidth);

            // 尺寸：目标世界宽度 = 线宽 × 倍数；补偿父级缩放
            if (kiteSr != null && kiteSr.sprite != null)
            {
                float bw = Mathf.Max(0.0001f, kiteSr.sprite.bounds.size.x);
                float parentScale = Mathf.Max(0.0001f, Mathf.Abs(lr.transform.lossyScale.x));
                float s = lineWidth * kiteScale / (bw * parentScale);
                kite.localScale = new Vector3(s, s, 1f);
            }

            // 风筝中心拖在线尾后方一点：尖端恰好搭在线端点上，像被牵着
            Vector3 pos = tail - dir * (lineWidth * kiteScale * trailBack);
            pos.z = kiteZ;
            kite.position = pos;

            // 风筝尖端朝拉力方向（线前进方向），飘带向后拖
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Quaternion target = Quaternion.Euler(0f, 0f, ang);
            if (rotateSpeed <= 0f || Time.deltaTime <= 0f)
                kite.rotation = target;
            else
                kite.rotation = Quaternion.Slerp(kite.rotation, target,
                    1f - Mathf.Exp(-rotateSpeed * Time.deltaTime));
        }

        /// <summary>
        /// 关闭 GridManager 下所有网格点的 SpriteRenderer（Dot 仍是逻辑锚点，仅不显示）。
        /// 每 0.25 秒兜底一次，子物体数量变化（网格重建）时重新收集；
        /// 这样即使 Dot 是上一轮 Play 复用下来的旧实例（没带 DotHider），也能被压掉。
        /// </summary>
        void SuppressGridDots()
        {
            dotScanTimer -= Time.deltaTime;
            if (dotScanTimer > 0f) return;
            dotScanTimer = 0.25f;

            var gm = GridManager.I;
            var parent = gm != null ? gm.dotsParent : null;
            if (parent == null) return;

            if (dotRenderers.Count != parent.childCount)
            {
                dotRenderers.Clear();
                foreach (Transform child in parent)
                {
                    var sr = child.GetComponent<SpriteRenderer>();
                    if (sr != null) dotRenderers.Add(sr);
                }
            }

            for (int i = 0; i < dotRenderers.Count; i++)
            {
                var sr = dotRenderers[i];
                if (sr != null && sr.enabled) sr.enabled = false;
            }
        }
    }
}
