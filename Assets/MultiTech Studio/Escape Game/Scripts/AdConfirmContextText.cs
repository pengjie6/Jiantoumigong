using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.EscapeGame
{
    /// <summary>
    /// 独立新增组件（不改 AdConfirm / UiManager 任何现有脚本）：
    /// 挂在 AdConfirm 弹窗根节点上，每次弹窗打开（OnEnable）时按当前所在界面切换标题和说明文案：
    ///   1) 关卡失败页「看广告复活」→ 复活文案；
    ///   2) 结算页「双倍领取」→ 双倍奖励文案；
    ///   3) 主页「看广告领纸鸢币」→ 普通领取文案。
    /// 金币数量仍由 AdConfirm 自己写入，本组件只负责文案。
    /// </summary>
    [DisallowMultipleComponent]
    public class AdConfirmContextText : MonoBehaviour
    {
        [Header("文案组件（由预制体序列化绑定）")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text tipsText;

        private const string TitleDouble = "看广告领奖励";
        private const string TipsDouble = "观看视频广告即可领取双倍奖励";
        private const string TitleHome = "看广告领纸鸢币";
        private const string TipsHome = "观看视频广告即可领取纸鸢币";
        private const string TitleRevive = "看广告复活";
        private const string TipsRevive = "观看视频广告即可复活继续本程";

        // 场景里三个界面根节点的名字（只读查询，不持有引用）
        private const string CompletePanelName = "Play_Result";
        private const string FailedPanelName = "Play_Fail";
        private const string MainMenuName = "Main Screen";

        private void OnEnable()
        {
            Refresh();
        }

        /// <summary>按当前界面状态刷新弹窗文案（每次显示都会自动调用）。</summary>
        public void Refresh()
        {
            if (titleText == null || tipsText == null) return;

            var lm = LevelManager.Instance;
            bool failed = IsPanelActive(FailedPanelName) ||
                          (lm != null && lm.levelState == LevelState.Failed);
            bool result = IsPanelActive(CompletePanelName);
            bool home = IsPanelActive(MainMenuName);

            if (failed)
            {
                titleText.text = TitleRevive;
                tipsText.text = TipsRevive;
                return;
            }

            if (result)
            {
                titleText.text = TitleDouble;
                tipsText.text = TipsDouble;
                return;
            }

            if (home)
            {
                titleText.text = TitleHome;
                tipsText.text = TipsHome;
                return;
            }

            // 兜底：面板名字没找到时按关卡状态判断
            if (lm != null && lm.levelState == LevelState.NotStarted)
            {
                titleText.text = TitleHome;
                tipsText.text = TipsHome;
            }
            else
            {
                titleText.text = TitleDouble;
                tipsText.text = TipsDouble;
            }
        }

        private static bool IsPanelActive(string objectName)
        {
            // GameObject.Find 只会返回激活中的物体；返回非空即说明该界面正显示
            var go = GameObject.Find(objectName);
            return go != null && go.activeInHierarchy;
        }
    }
}
