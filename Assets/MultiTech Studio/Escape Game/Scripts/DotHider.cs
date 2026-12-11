using UnityEngine;

namespace MultiTechStudio.EscapeGame
{
    /// <summary>
    /// 新增独立组件（不改任何现有脚本）：
    /// 挂在 Dot prefab 上，持续隐藏网格点的视觉渲染。
    /// Dot 物体本身仍是 GridManager / ArrowLine 的逻辑锚点（占位、寻路判定不受影响），
    /// 只是画面上不再显示那些沿线的小圆点。
    /// 每帧 LateUpdate 兜底：无论 ShowDot()、主题换图还是动画，都无法把点重新显示出来。
    /// 编辑器非播放状态下不生效，关卡编辑时仍能看到网格点。
    /// </summary>
    [DisallowMultipleComponent]
    public class DotHider : MonoBehaviour
    {
        private SpriteRenderer sr;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        void LateUpdate()
        {
            if (sr != null && sr.enabled) sr.enabled = false;
        }
    }
}
