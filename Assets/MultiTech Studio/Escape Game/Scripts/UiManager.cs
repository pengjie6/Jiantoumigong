using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System;
using System.Collections;
using OPS.Obfuscator.Attribute;
#if MT_DOTWEEN
using DG.Tweening;
#endif

namespace MultiTechStudio.EscapeGame
{
    /// <summary>
    /// Handles all user interface states for menus, gameplay HUD, and result screens.
    /// </summary>
    public class UiManager : MonoBehaviour
    {
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private GameObject playUI;
        [SerializeField] private GameObject levelCompleteUI;
        [SerializeField] private GameObject levelFailedUI;
        [SerializeField] private GameObject shopUI;
        [SerializeField] private SettingsUIManager settingsUI;

        [Header("Main Menu UI")]
        [SerializeField] private TextMeshProUGUI levelNoText;
        [SerializeField] private TextMeshProUGUI levelDifficultyText;
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private Button playButton;
        [SerializeField] private Button closeShopButton;
        [SerializeField] private Button[] settingsButtons;
        [SerializeField] private Button[] shopButtons;

        [Header("Play UI")]
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI difficultyText;
        [SerializeField] private TextMeshProUGUI coinsTotalText;
        [SerializeField] private GameObject[] livesIcons;
        [SerializeField] private GameObject liveLoseAnim;
        [SerializeField] private Button mainMenuPlayButton;

        [Header("Level Complete UI")]
        [SerializeField] private TextMeshProUGUI coinsEarnedText;
        [SerializeField] private Button levelCompleteRvButton;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button mainMenuCompleteButton;

        [SerializeField] private GameObject confity;

        [Header("Coin Animation UI")]
        [SerializeField] private GameObject coinsEarnedAnim;
        [SerializeField] private RectTransform startRectTransform;
        [SerializeField] private float spreadRadius = 200f;// Calculate spread radius for initial positions
        [SerializeField] private float animationDuration = 1.5f;
        [SerializeField] private float delayBetweenCoins = 0.1f;


        [Header("Level Failed UI")]
        [SerializeField] private Button mainMenuFailedButton;
        [SerializeField] private Button retryByAdsButton;
        [SerializeField] private Button retryByCoinsButton;
        [SerializeField] private TextMeshProUGUI coinsRequiredText;

        [Header("Rewarded Ads")]
        [Tooltip("主界面「看广告领奖励」按钮")]
        [SerializeField] private Button rewardedCoinsButton;
        [Tooltip("看完激励广告后发放的金币数量（当前经济：过关 +10、复活 -50、主题 -100）")]
        [SerializeField] private int rewardedAdCoinReward = 50;

        [Header("Interstitial Ads")]
        [Tooltip("通关结算离开时是否播放插屏（受抖音 SDK 自身的 30 秒间隔限制）")]
        [SerializeField] private bool showInterstitialOnLevelComplete = true;
        [Tooltip("点击设置按钮时是否播放插屏（受抖音 SDK 自身的 30 秒间隔限制）")]
        [SerializeField] private bool showInterstitialOnSettings = true;

        private int lives;

        private LevelManager levelManager;

        public event Action<int> OnCoinsChanged;

        // coins 由 PlayerPrefs 支撑，是属性而非字段；[Header] 只能标记字段，标在属性上会报 CS0592。
        public int coins
        {
            get => PlayerPrefs.GetInt("Coins", 0);
            private set => PlayerPrefs.SetInt("Coins", value);
        }
        public void AddCoins(int amount)
        {
            coins += amount;
            OnCoinsChanged?.Invoke(coins);
        }
        public void SpendCoins(int amount)
        {
            coins -= amount;
            OnCoinsChanged?.Invoke(coins);
        }

        void Start()
        {
            levelManager = LevelManager.Instance;

            // 商店按钮在未接入 IAP 时直接隐藏（按钮监听统一在 BindButtons 里注册）。
#if !MT_IAP
            if (shopButtons != null)
            {
                foreach (var button in shopButtons)
                {
                    if (button != null) button.gameObject.SetActive(false);
                }
            }
            if (closeShopButton != null) closeShopButton.gameObject.SetActive(false);
#endif
            UpdateLevelText();
            UpdateCoinsText();
            if (confity != null) confity.SetActive(false);
            UpdateLives();
            SoundManager.Instance.PlayMusic("music1", loop: true, fadeInDuration: 1f);
        }

        /// <summary>
        /// 监听改在 OnEnable 注册：OnDisable 会解绑，只靠 Start 注册的话，
        /// 对象被禁用再启用一次（切场景/面板重开）后所有按钮都会永久失灵。
        /// </summary>
        void OnEnable()
        {
            OnCoinsChanged -= OnCoinsChangedHandler;
            OnCoinsChanged += OnCoinsChangedHandler;

            // 先解绑再绑定，保证 OnEnable 多次触发不会重复回调。
            UnbindButtons();
            BindButtons();
        }

        void OnDisable()
        {
            OnCoinsChanged -= OnCoinsChangedHandler;
            UnbindButtons();
        }

        void BindButtons()
        {
            // 这里不能用 button?.onClick：Unity 销毁的对象对 ?. 来说并不是 null，
            // 界面上删掉某个按钮后会抛 MissingReferenceException，必须用 Unity 的 == null 判断。
            if (playButton != null) playButton.onClick.AddListener(PlayButtonClicked);
            if (levelCompleteRvButton != null) levelCompleteRvButton.onClick.AddListener(LevelCompleteRvButtonClicked);
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(NextLevelButtonClicked);
            if (rewardedCoinsButton != null) rewardedCoinsButton.onClick.AddListener(RewardedCoinsButtonClicked);

            if (retryByCoinsButton != null) retryByCoinsButton.onClick.AddListener(RetryByCoinsButtonClicked);
            if (retryByAdsButton != null) retryByAdsButton.onClick.AddListener(RetryByAdsButtonClicked);

            if (mainMenuFailedButton != null) mainMenuFailedButton.onClick.AddListener(MainMenuButtonClicked);
            if (mainMenuPlayButton != null) mainMenuPlayButton.onClick.AddListener(MainMenuButtonClicked);
            if (mainMenuCompleteButton != null) mainMenuCompleteButton.onClick.AddListener(MainMenuFromResultClicked);

            if (settingsButtons != null)
            {
                foreach (var button in settingsButtons)
                {
                    if (button != null) button.onClick.AddListener(OpenSettingsUI);
                }
            }
#if MT_IAP
            if (shopButtons != null)
            {
                foreach (var button in shopButtons)
                {
                    if (button != null) button.onClick.AddListener(OpenShopUI);
                }
            }
            if (closeShopButton != null) closeShopButton.onClick.AddListener(CloseShopUI);
#endif
        }

        void UnbindButtons()
        {
            if (playButton != null) playButton.onClick.RemoveListener(PlayButtonClicked);
            if (levelCompleteRvButton != null) levelCompleteRvButton.onClick.RemoveListener(LevelCompleteRvButtonClicked);
            if (nextLevelButton != null) nextLevelButton.onClick.RemoveListener(NextLevelButtonClicked);
            if (rewardedCoinsButton != null) rewardedCoinsButton.onClick.RemoveListener(RewardedCoinsButtonClicked);
            if (settingsButtons != null)
            {
                foreach (var button in settingsButtons)
                {
                    if (button != null) button.onClick.RemoveListener(OpenSettingsUI);
                }
            }

            if (retryByCoinsButton != null) retryByCoinsButton.onClick.RemoveListener(RetryByCoinsButtonClicked);
            if (retryByAdsButton != null) retryByAdsButton.onClick.RemoveListener(RetryByAdsButtonClicked);

            if (mainMenuFailedButton != null) mainMenuFailedButton.onClick.RemoveListener(MainMenuButtonClicked);
            if (mainMenuPlayButton != null) mainMenuPlayButton.onClick.RemoveListener(MainMenuButtonClicked);
            if (mainMenuCompleteButton != null) mainMenuCompleteButton.onClick.RemoveListener(MainMenuFromResultClicked);
#if MT_IAP
            if (shopButtons != null)
            {
                foreach (var button in shopButtons)
                {
                    if (button != null) button.onClick.RemoveListener(OpenShopUI);
                }
            }
            if (closeShopButton != null) closeShopButton.onClick.RemoveListener(CloseShopUI);
#endif
        }

        void OnCoinsChangedHandler(int coins)
        {
            UpdateCoinsText();
        }

        void PlayButtonClicked()
        {
            if (confity != null) confity.SetActive(false);
            levelManager.firebaseManager?.SendLevelData();
            levelManager.ShowTutorial();

            if (mainMenu != null) mainMenu.SetActive(false);
            if (playUI != null) playUI.SetActive(true);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
            if (shopUI != null) shopUI.SetActive(false);

            UpdateLevelText();
            UpdateCoinsText();
            UpdateLives();
            GridManager.I?.AnimateDotsOnLevelStart();
            levelManager.levelState = LevelState.Playing;
            SoundManager.Instance.PlaySound("button");
        }

        public void UpdateCoinsText()
        {
            if (coinsText != null) coinsText.text = coins.ToString();
            if (coinsTotalText != null) coinsTotalText.text = coins.ToString();
        }

        /// <summary>
        /// Refreshes the life indicator icons, optionally overriding the current value.
        /// </summary>
        public void UpdateLives(int livesOverride = -1)
        {
            if (livesIcons == null) return;

            if (livesOverride <= -1)
            {
                lives = levelManager != null ? levelManager.startLives : livesIcons.Length;
            }
            else
            {
                lives = livesOverride;
            }

            lives = Mathf.Clamp(lives, 0, livesIcons.Length);

            for (int i = 0; i < livesIcons.Length; i++)
            {
                if (livesIcons[i] != null)
                {
                    livesIcons[i].SetActive(i < lives);
                }
            }
        }

        public void RemoveLife()
        {
            ShowLiveLoseAnim();
            lives = Mathf.Max(0, lives - 1);

            if (livesIcons != null && livesIcons.Length > 0)
            {
                int index = Mathf.Clamp(lives, 0, livesIcons.Length - 1);
                if (livesIcons[index] != null) livesIcons[index].SetActive(false);
            }

            if (lives <= 0)
            {
                if (levelManager != null) levelManager.levelState = LevelState.Failed;
                Invoke(nameof(LevelFailed), 2f);
            }
        }

        public void ShowLiveLoseAnim()
        {
            if (liveLoseAnim == null) return;

            liveLoseAnim.SetActive(true);
            var animationComponent = liveLoseAnim.GetComponent<Animation>();
            if (animationComponent != null) animationComponent.Play();
            Invoke(nameof(HideLiveLoseAnim), 2f);
        }
        private void OpenSettingsUI()
        {
            // 点设置时插屏（抖音 SDK 内部限制：启动 15 秒内不出、两次插屏间隔 ≥30 秒）
            if (showInterstitialOnSettings) TryShowInterstitial();

            settingsUI.OpenSettings();
        }

        // Name must stay stable: scheduled via Invoke(nameof(...)).
        [DoNotRename]
        private void HideLiveLoseAnim()
        {
            if (liveLoseAnim != null) liveLoseAnim.SetActive(false);
        }

        #region 广告通道（抖音小游戏 AdSDK）

        private static bool NoAdsPurchased => PlayerPrefs.GetInt("NoAdsPurchase", 0) == 1;

        /// <summary>
        /// 播放激励视频：先弹「看广告获得奖励」确认框，看完才回调发奖。
        /// coinAmount 会显示在弹窗上（-1 表示不发金币，例如看广告复活），保证弹窗数字和实际发放一致。
        /// 编辑器里 AdConfirm 会直接回调，方便调试发奖逻辑。
        /// </summary>
        private static void ShowRewardedAd(int coinAmount, Action onRewarded)
        {
            AdConfirm.Show(coinAmount, onRewarded);
        }

        /// <summary>播放插屏；已购买去广告时直接跳过。</summary>
        private static void TryShowInterstitial()
        {
            if (NoAdsPurchased) return;

            if (AdManager.Instance == null)
            {
                Debug.LogWarning("[广告] 场景里没有 AdManager，插屏跳过");
                return;
            }

            AdManager.Instance.ShowInterstitialAd();
        }

        #endregion

        void LevelCompleteRvButtonClicked()
        {
            Debug.Log("[UI] 点击「双倍领取」");
            SoundManager.Instance.PlaySound("button");

            ShowRewardedAd(levelManager != null ? levelManager.winCoinAmount * 2 : -1, () =>
            {
                if (levelManager != null)
                {
                    AddCoins(levelManager.winCoinAmount * 2);
                    levelManager.LoadNextLevel();
                }
                PlayButtonClicked();
            });
        }

        /// <summary>
        /// 主界面「看广告领奖励」：看完激励视频发金币。
        /// 金币在项目里是真实消耗货币（复活 -50、主题 -100），所以这里发金币而不是别的东西。
        /// </summary>
        void RewardedCoinsButtonClicked()
        {
            SoundManager.Instance.PlaySound("button");

            ShowRewardedAd(rewardedAdCoinReward, () =>
            {
                AddCoins(rewardedAdCoinReward);
                UpdateCoinsText();
                SoundManager.Instance.PlaySound("level_complete");
            });
        }

        void NextLevelButtonClicked()
        {
            TryShowLevelEndInterstitial();

            if (levelManager != null)
            {
                AddCoins(levelManager.winCoinAmount);
                levelManager.LoadNextLevel();
            }
            PlayButtonClicked();
        }

        /// <summary>通关结算页的「回主页」，同样算一次旅途结束，可以出插屏。</summary>
        void MainMenuFromResultClicked()
        {
            TryShowLevelEndInterstitial();
            MainMenuButtonClicked();
        }

        /// <summary>
        /// 通关离开结算页时播插屏。抖音 SDK 内部已做 15 秒启动限制与 30 秒间隔限制，这里不再重复冷却。
        /// 走激励视频的「双倍领取」不叠插屏，避免连续两个全屏广告。
        /// </summary>
        private void TryShowLevelEndInterstitial()
        {
            if (!showInterstitialOnLevelComplete) return;
            TryShowInterstitial();
        }
        public void LevelComplete()
        {
            if (confity != null)
            {
                confity.SetActive(true);
                var particles = confity.GetComponent<ParticleSystem>();
                if (particles != null) particles.Play();
            }

            GridManager.I?.AnimateDotsOnLevelComplete();
            levelManager?.IncreaseLevelNumber();
            SoundManager.Instance.PlaySound("level_complete");
            Invoke(nameof(ShowLevelCompleteUI), 1f);
        }

        // Name must stay stable: scheduled via Invoke(nameof(...)).
        [DoNotRename]
        private void ShowLevelCompleteUI()
        {
            if (coinsEarnedText != null && levelManager != null)
                coinsEarnedText.text = $"+{levelManager.winCoinAmount}";

            // 激励视频由 AdConfirm 负责可用性判断（看不了广告会给出错误提示），这里不再按预加载状态禁用按钮。
            // 另外每次打开结算面板都重新挂一遍监听（先移除再加，幂等），
            // 这样即使中途因为面板禁用/启用导致监听丢过一次，打开面板时也会自动恢复。
            if (levelCompleteRvButton != null)
            {
                levelCompleteRvButton.interactable = true;
                levelCompleteRvButton.onClick.RemoveListener(LevelCompleteRvButtonClicked);
                levelCompleteRvButton.onClick.AddListener(LevelCompleteRvButtonClicked);
            }
            if (nextLevelButton != null)
            {
                nextLevelButton.onClick.RemoveListener(NextLevelButtonClicked);
                nextLevelButton.onClick.AddListener(NextLevelButtonClicked);
            }
            if (mainMenuCompleteButton != null)
            {
                mainMenuCompleteButton.onClick.RemoveListener(MainMenuFromResultClicked);
                mainMenuCompleteButton.onClick.AddListener(MainMenuFromResultClicked);
            }
            StartCoinAnimation(levelManager.winCoinAmount);

            if (levelCompleteUI != null) levelCompleteUI.SetActive(true);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
            if (mainMenu != null) mainMenu.SetActive(false);
            if (shopUI != null) shopUI.SetActive(false);
        }

        private void UpdateLevelText()
        {
            if (levelManager == null || levelManager.levels == null || levelManager.levels.Count == 0) return;

            int levelNumber = levelManager.currentLevelIndex + 1;
            var levelAsset = levelManager.levels[levelManager.currentLevelIndex];
            LevelDifficulty difficulty = levelAsset.levelDifficulty;
            string difficultyString = GetDifficultyName(difficulty);
            Color difficultyColor = GetDifficultyColor(difficulty);

            if (levelNoText != null)
                levelNoText.text = $"第 {levelNumber} 程 · {GetLevelSceneName(levelNumber)}";

            if (levelDifficultyText != null)
            {
                levelDifficultyText.text = difficultyString;
                // 胶囊底色用难度色，文字统一米白，避免同色叠在一起看不清
                levelDifficultyText.color = new Color(1f, 0.97f, 0.92f);
                var parentImage = levelDifficultyText.transform.parent.GetComponent<Image>();
                if (parentImage != null) parentImage.color = difficultyColor;
            }

            if (levelText != null) levelText.text = $"第 {levelNumber} 程";
            if (difficultyText != null)
            {
                difficultyText.text = difficultyString;
                difficultyText.color = new Color(1f, 0.97f, 0.92f);
            }
        }

        // Name must stay stable: scheduled via Invoke(nameof(...)).
        [DoNotRename]
        private void LevelFailed()
        {
            if (levelManager != null && coinsRequiredText != null)
                coinsRequiredText.text = $"{levelManager.coinsRequiredToRetry} 纸鸢币";

            if (retryByCoinsButton != null && levelManager != null)
                retryByCoinsButton.interactable = coins >= levelManager.coinsRequiredToRetry;

            if (retryByAdsButton != null)
                retryByAdsButton.interactable = true;

            if (levelFailedUI != null) levelFailedUI.SetActive(true);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (mainMenu != null) mainMenu.SetActive(false);
            if (playUI != null) playUI.SetActive(false);
            if (shopUI != null) shopUI.SetActive(false);
        }

        private void RetryByCoinsButtonClicked()
        {
            if (levelManager == null) return;

            if (coins < levelManager.coinsRequiredToRetry) return;
            SpendCoins(levelManager.coinsRequiredToRetry);
            LoadLevel(levelManager.startLives);
            SoundManager.Instance.PlaySound("button");

            if (mainMenu != null) mainMenu.SetActive(false);
            if (playUI != null) playUI.SetActive(true);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
            if (shopUI != null) shopUI.SetActive(false);
            levelManager.levelState = LevelState.Playing;
        }

        private void RetryByAdsButtonClicked()
        {
            SoundManager.Instance.PlaySound("button");

            if (levelManager == null) return;

            // 看广告复活：奖励是 1 条命，不发金币，弹窗上不显示数量
            ShowRewardedAd(-1, () =>
            {
                LoadLevel(1);
                if (mainMenu != null) mainMenu.SetActive(false);
                if (playUI != null) playUI.SetActive(true);
                if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
                if (levelFailedUI != null) levelFailedUI.SetActive(false);
                if (shopUI != null) shopUI.SetActive(false);
                levelManager.levelState = LevelState.Playing;
            });
        }

        private void MainMenuButtonClicked()
        {
            SoundManager.Instance.PlaySound("button");
            levelManager?.ReloadLevel();
            LoadLevel();
            if (mainMenu != null) mainMenu.SetActive(true);
            if (playUI != null) playUI.SetActive(false);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
            if (levelManager != null) levelManager.levelState = LevelState.NotStarted;
            if (shopUI != null) shopUI.SetActive(false);
        }

        public void LoadLevel(int setLives = -1)
        {
            UpdateLevelText();
            UpdateCoinsText();
            if (confity != null) confity.SetActive(false);
            UpdateLives(setLives);


            if (levelManager != null) levelManager.levelState = LevelState.Playing;
        }

        private void OpenShopUI()
        {
            SoundManager.Instance.PlaySound("button");
            if (shopUI != null) shopUI.SetActive(true);
            if (mainMenu != null) mainMenu.SetActive(false);
            if (playUI != null) playUI.SetActive(false);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
        }

        private void CloseShopUI()
        {
            SoundManager.Instance.PlaySound("close");
            if (shopUI != null) shopUI.SetActive(false);
            if (mainMenu != null) mainMenu.SetActive(true);
            if (playUI != null) playUI.SetActive(false);
            if (levelCompleteUI != null) levelCompleteUI.SetActive(false);
            if (levelFailedUI != null) levelFailedUI.SetActive(false);
        }
        /// <summary>
        /// 广告按钮已从界面移除（原本也无实际作用），保留该方法只是为了
        /// AdsManager.SetNoAdsPurchase 的调用不报编译错误。
        /// </summary>
        public void SetAdsButtonActive(bool isActive)
        {
        }

        private void StartCoinAnimation(int amount)
        {
            if (startRectTransform == null || coinsEarnedAnim == null || levelCompleteUI == null || coinsText == null)
                return;

            RectTransform targetRectTransform = coinsText.rectTransform;
            Canvas canvas = levelCompleteUI.GetComponentInParent<Canvas>();
            if (canvas == null) return;

            // Get world positions
            Vector3 startWorldPos = startRectTransform.position;
            Vector3 targetWorldPos = targetRectTransform.position;

            for (int i = 0; i < amount; i++)
            {
                // Instantiate coin
                GameObject coinInstance = Instantiate(coinsEarnedAnim, levelCompleteUI.transform);
                coinInstance.SetActive(true);

                RectTransform coinRect = coinInstance.GetComponent<RectTransform>();
                if (coinRect == null) continue;

                // Calculate spread offset
                float angle = (360f / amount) * i * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * spreadRadius;
                Vector3 spreadPosition = startWorldPos + offset;
                Vector3 scale = coinRect.transform.localScale;
                // coinRect.transform.localScale = Vector3.zero;

                // Set initial position at startWorldPos (no offset)
                coinRect.position = startWorldPos;

                // Add some random delay for staggered effect
                float delay = i * delayBetweenCoins + UnityEngine.Random.Range(0f, 0.1f);

                // First: Move from startWorldPos to spread position
                // Then: Continue to target position
#if MT_DOTWEEN
                Sequence coinSequence = DOTween.Sequence();
                coinSequence.AppendInterval(delay);
                coinSequence.Append(coinRect.DOMove(spreadPosition, animationDuration * 0.3f).SetEase(Ease.OutQuad)).Join(
                    coinRect.DOScale(scale, animationDuration * 0.3f).From(Vector3.zero)
                        .SetEase(Ease.OutQuad));
                coinSequence.Append(coinRect.DOMove(targetWorldPos, animationDuration).SetEase(Ease.InBack));
                coinSequence.OnComplete(() =>
                {
                    // Destroy coin after reaching target
                    if (coinInstance != null)
                        Destroy(coinInstance);
                });
#else
                // Fallback: simple instant move without tween
                coinRect.position = targetWorldPos;
                coinRect.localScale = scale;
                StartCoroutine(DestroyCoinAfterDelay(coinInstance, delay + animationDuration));
#endif
            }
        }

        private Color GetDifficultyColor(LevelDifficulty difficulty)
        {
            return difficulty switch
            {
                LevelDifficulty.Easy => new Color(0.35f, 0.47f, 0.36f),     // 苔绿
                LevelDifficulty.Medium => new Color(0.64f, 0.49f, 0.28f),   // 麦色
                LevelDifficulty.Hard => new Color(0.68f, 0.36f, 0.28f),     // 陶土
                LevelDifficulty.VeryHard => new Color(0.45f, 0.27f, 0.27f), // 暮褐
                _ => new Color(0.35f, 0.47f, 0.36f)
            };
        }

        /// <summary>难度显示名称（治愈系：慢节奏的说法）</summary>
        private string GetDifficultyName(LevelDifficulty difficulty)
        {
            return difficulty switch
            {
                LevelDifficulty.Easy => "徐风",
                LevelDifficulty.Medium => "闲庭",
                LevelDifficulty.Hard => "小追逐",
                LevelDifficulty.VeryHard => "深呼吸",
                _ => "随风走走"
            };
        }

        /// <summary>旅途场景名（与游戏「晚风轻放纸鸢」的云海漫游主题一致）</summary>
        private static readonly string[] LevelSceneNames =
        {
            "纸鸢·初暮", "纸鸢·流霞", "栖云坡", "流云湾", "镜霞湖", "风铃谷", "木云栈", "落霞湾",
            "月影堤", "松云径", "绒云坪", "灯芯庭", "藤云桥", "晴云野", "归云林", "炊烟暮"
        };

        private static string GetLevelSceneName(int levelNumber)
        {
            int i = Mathf.Max(0, levelNumber - 1) % LevelSceneNames.Length;
            return LevelSceneNames[i];
        }

#if !MT_DOTWEEN
        private System.Collections.IEnumerator DestroyCoinAfterDelay(GameObject coin, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (coin != null)
                Destroy(coin);
        }
#endif
    }
}
