using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Audio;
using Worlzz.GameModes;
using Worlzz.Progression;

namespace Worlzz.UI
{
    /// <summary>
    /// Giao diện Hồ sơ Tay đua (Player Profile), Chỉnh biệt danh đồng bộ Multiplayer,
    /// Thành tích Giải Cúp & Bảng Kỷ lục 10 Đường đua (Best Lap Leaderboard).
    /// </summary>
    public class ProfileAndLeaderboardUI : MonoBehaviour
    {
        public static ProfileAndLeaderboardUI Instance { get; private set; }

        [SerializeField] private GameObject modalRoot;

        private TMP_InputField playerNameInput;
        private Button saveNameBtn;
        private TextMeshProUGUI nameFeedbackText;
        private TextMeshProUGUI careerSummaryText;
        private TextMeshProUGUI trophySummaryText;

        private readonly TextMeshProUGUI[] trackNameLabels = new TextMeshProUGUI[10];
        private readonly TextMeshProUGUI[] trackDiffLabels = new TextMeshProUGUI[10];
        private readonly TextMeshProUGUI[] trackTimeLabels = new TextMeshProUGUI[10];
        private readonly TextMeshProUGUI[] trackDateLabels = new TextMeshProUGUI[10];

        private bool isInitialized = false;
        private float feedbackHideTime = 0f;

        public bool IsOpen => modalRoot != null && modalRoot.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (feedbackHideTime > 0f && Time.unscaledTime >= feedbackHideTime)
            {
                feedbackHideTime = 0f;
                if (nameFeedbackText != null) nameFeedbackText.text = string.Empty;
            }
        }

        public void OpenProfile()
        {
            EnsureRuntimeUI();
            if (GarageUI.Instance != null && GarageUI.Instance.IsOpen) GarageUI.Instance.CloseGarage();
            if (GameModeSelectUI.Instance != null && GameModeSelectUI.Instance.IsOpen) GameModeSelectUI.Instance.CloseModal();
            if (SettingsMenuUI.Instance != null && SettingsMenuUI.Instance.IsOpen()) SettingsMenuUI.Instance.Close();

            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
                modalRoot.transform.SetAsLastSibling();
            }

            RefreshData();
            AudioManager.Instance?.PlayRouletteTick();
        }

        public void CloseProfile()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
            AudioManager.Instance?.PlayRouletteTick();
        }

        private void EnsureRuntimeUI()
        {
            if (isInitialized && modalRoot != null) return;
            isInitialized = true;

            Transform existing = transform.Find("ProfileLeaderboardModal");
            if (existing != null)
            {
                modalRoot = existing.gameObject;
                return;
            }

            TMP_FontAsset font = ModernUITheme.ResolveFont(transform);

            modalRoot = new GameObject("ProfileLeaderboardModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform rt = modalRoot.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1140, 700);
            ModernUITheme.CreateFullScreenScrim(modalRoot.transform, "ScrimBackdrop", 0.90f)
                .GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);

            GameObject frame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frame.transform.SetParent(modalRoot.transform, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(frame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.58f), false, true);

            // Header
            ModernUITheme.CreateTMP(modalRoot.transform, "ModalTitle", "HỒ SƠ TAY ĐUA & BẢNG KỶ LỤC",
                new Vector2(-45, 304), new Vector2(920, 42), 25, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(modalRoot.transform, "ModalSub", "Tùy chỉnh biệt danh đồng bộ Multiplayer, xem thành tích Giải Cúp & kỷ lục Best Lap 10 đường đua",
                new Vector2(-45, 270), new Vector2(920, 26), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            ModernUITheme.CreateAccentDivider(modalRoot.transform, "HeaderDiv", new Vector2(0, 244), new Vector2(1060, 2), ModernUITheme.BorderSubtle);
            ModernUITheme.CreateIconCloseButton(modalRoot.transform, "CloseProfileBtn", new Vector2(525, 304), 40f)
                .onClick.AddListener(CloseProfile);

            // Left Column: Nickname + Career + Cup Trophies
            GameObject leftCard = new GameObject("ProfileLeftCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            leftCard.transform.SetParent(modalRoot.transform, false);
            RectTransform lrt = leftCard.GetComponent<RectTransform>();
            lrt.anchoredPosition = new Vector2(-310, -24);
            lrt.sizeDelta = new Vector2(440, 492);
            ModernUITheme.ApplyGlassCard(leftCard, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.45f), false, true);

            ModernUITheme.CreateTMP(leftCard.transform, "NickTitle", "BIỆT DANH TAY ĐUA (TỐI ĐA 20 KÝ TỰ)",
                new Vector2(0, 206), new Vector2(400, 28), 14, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);

            playerNameInput = ModernUITheme.CreateModernInputField(leftCard.transform, "PlayerNameInput", "Nhập biệt danh của bạn...",
                new Vector2(-62, 162), new Vector2(278, 44), font);
            playerNameInput.characterLimit = 20;

            saveNameBtn = ModernUITheme.CreateModernButton(leftCard.transform, "SaveNameBtn", "LƯU TÊN",
                new Vector2(142, 162), new Vector2(114, 44), ModernUITheme.AccentEmerald, font, 14f, true);
            saveNameBtn.onClick.AddListener(OnSaveNameClicked);

            nameFeedbackText = ModernUITheme.CreateTMP(leftCard.transform, "NameFeedback", string.Empty,
                new Vector2(0, 124), new Vector2(400, 24), 13, ModernUITheme.AccentEmerald, font, TextAlignmentOptions.MidlineLeft);

            GameObject careerBox = new GameObject("CareerCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            careerBox.transform.SetParent(leftCard.transform, false);
            careerBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 24);
            careerBox.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 152);
            ModernUITheme.ApplyGlassCard(careerBox, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            ModernUITheme.CreateTMP(careerBox.transform, "CareerHdr", "THỐNG KÊ SỰ NGHIỆP",
                new Vector2(0, 52), new Vector2(370, 26), 14, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            careerSummaryText = ModernUITheme.CreateTMP(careerBox.transform, "CareerBody", string.Empty,
                new Vector2(0, -14), new Vector2(370, 104), 14, ModernUITheme.TextPrimary, font, TextAlignmentOptions.TopLeft, FontStyles.Normal);

            GameObject trophyBox = new GameObject("TrophyCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            trophyBox.transform.SetParent(leftCard.transform, false);
            trophyBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -146);
            trophyBox.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 156);
            ModernUITheme.ApplyGlassCard(trophyBox, ModernUITheme.GlassRowBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.35f), false, false);

            ModernUITheme.CreateTMP(trophyBox.transform, "TrophyHdr", "DANH HIỆU GIẢI CÚP (GRAND PRIX CUPS)",
                new Vector2(0, 56), new Vector2(370, 26), 14, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            trophySummaryText = ModernUITheme.CreateTMP(trophyBox.transform, "TrophyBody", string.Empty,
                new Vector2(0, -14), new Vector2(370, 108), 14, ModernUITheme.TextPrimary, font, TextAlignmentOptions.TopLeft, FontStyles.Normal);

            // Right Column: 10-Track Leaderboard
            GameObject rightCard = new GameObject("LeaderboardRightCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rightCard.transform.SetParent(modalRoot.transform, false);
            RectTransform rrt = rightCard.GetComponent<RectTransform>();
            rrt.anchoredPosition = new Vector2(235, -24);
            rrt.sizeDelta = new Vector2(610, 492);
            ModernUITheme.ApplyGlassCard(rightCard, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.45f), false, true);

            ModernUITheme.CreateTMP(rightCard.transform, "RecordsHeader", "BẢNG KỶ LỤC 10 ĐƯỜNG ĐUA (BEST LAP RECORDS)",
                new Vector2(0, 218), new Vector2(570, 32), 17, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);

            // Column labels
            ModernUITheme.CreateTMP(rightCard.transform, "ColTrack", "ĐƯỜNG ĐUA", new Vector2(-150, 186), new Vector2(250, 22), 12, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(rightCard.transform, "ColDiff", "ĐỘ KHÓ", new Vector2(35, 186), new Vector2(90, 22), 12, ModernUITheme.TextSecondary, font);
            ModernUITheme.CreateTMP(rightCard.transform, "ColTime", "KỶ LỤC", new Vector2(140, 186), new Vector2(100, 22), 12, ModernUITheme.TextSecondary, font);
            ModernUITheme.CreateTMP(rightCard.transform, "ColDate", "NGÀY ĐẠT", new Vector2(236, 186), new Vector2(96, 22), 12, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineRight);

            for (int i = 0; i < 10; i++)
            {
                float rowY = 152f - i * 38.5f;
                GameObject row = new GameObject($"RecordRow_{i:D2}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                row.transform.SetParent(rightCard.transform, false);
                RectTransform rowRt = row.GetComponent<RectTransform>();
                rowRt.anchoredPosition = new Vector2(0f, rowY);
                rowRt.sizeDelta = new Vector2(574f, 34f);
                ModernUITheme.ApplyGlassCard(row, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, true, false);

                var tName = ModernUITheme.CreateTMP(row.transform, "TrackName", string.Empty, new Vector2(-148, 0), new Vector2(250, 28), 13, Color.white, font, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                tName.textWrappingMode = TextWrappingModes.NoWrap;
                tName.overflowMode = TextOverflowModes.Ellipsis;
                trackNameLabels[i] = tName;

                trackDiffLabels[i] = ModernUITheme.CreateTMP(row.transform, "TrackDiff", string.Empty, new Vector2(35, 0), new Vector2(90, 28), 12, ModernUITheme.AccentCyan, font);
                trackTimeLabels[i] = ModernUITheme.CreateTMP(row.transform, "TrackTime", "--:--.--", new Vector2(140, 0), new Vector2(100, 28), 13, ModernUITheme.TextMuted, font);
                trackDateLabels[i] = ModernUITheme.CreateTMP(row.transform, "TrackDate", "--", new Vector2(232, 0), new Vector2(92, 28), 11, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
            }

            ModernUITheme.CreateModernButton(modalRoot.transform, "CloseProfileFooterBtn", "ĐÓNG / QUAY LẠI",
                new Vector2(0, -304), new Vector2(320, 46), ModernUITheme.AccentCoral, font, 16f)
                .onClick.AddListener(CloseProfile);

            modalRoot.SetActive(false);
        }

        public void RefreshData()
        {
            var prog = ProgressionManager.Instance;
            if (prog == null) return;

            if (playerNameInput != null)
            {
                playerNameInput.text = prog.PlayerName;
            }

            int totalRaces = prog.TotalRaces;
            int winRate = totalRaces > 0 ? Mathf.RoundToInt(prog.TotalWins * 100f / totalRaces) : 0;
            int achCount = prog.UnlockedAchievements != null ? prog.UnlockedAchievements.Count : 0;

            if (careerSummaryText != null)
            {
                careerSummaryText.text =
                    $"• Cấp độ: <color=#1EDBFF><b>Cấp {prog.PlayerLevel}</b></color> ({prog.XP:N0} XP)  •  Coins: <color=#FFCE2E><b>{prog.Coins:N0}</b></color>\n" +
                    $"• Số trận đã đua: <b>{totalRaces}</b>  •  Vô địch (Hạng 1): <color=#28EB82><b>{prog.TotalWins}</b></color> ({winRate}%)\n" +
                    $"• Tổng hạ gục (Kills): <color=#FF785A><b>{prog.TotalKills}</b></color>\n" +
                    $"• Thành tựu sự nghiệp: <color=#FFCE2E><b>{achCount} / {ProgressionManager.CareerMilestones.Length}</b></color>";
            }

            if (trophySummaryText != null)
            {
                string bCup = FormatCupStatus(prog.GetCupRecord(CupType.MushroomCup.ToString()));
                string sCup = FormatCupStatus(prog.GetCupRecord(CupType.FlowerCup.ToString()));
                string gCup = FormatCupStatus(prog.GetCupRecord(CupType.StarCup.ToString()));
                trophySummaryText.text =
                    $"• Cúp Khởi Động (Bronze): {bCup}\n" +
                    $"• Cúp Thử Thách (Silver): {sCup}\n" +
                    $"• Cúp Vô Địch (Gold): {gCup}";
            }

            var tracks = TrackDatabase.Tracks;
            for (int i = 0; i < 10; i++)
            {
                if (tracks == null || i >= tracks.Count) continue;
                var tr = tracks[i];
                if (trackNameLabels[i] != null) trackNameLabels[i].text = $"{i + 1}. {tr.displayName}";
                if (trackDiffLabels[i] != null) trackDiffLabels[i].text = tr.difficulty;

                BestLapRecord rec = prog.GetBestLapRecord(tr.trackId);
                if (rec != null && rec.bestLapSeconds > 0f)
                {
                    if (trackTimeLabels[i] != null)
                    {
                        trackTimeLabels[i].text = FormatLapTime(rec.bestLapSeconds);
                        trackTimeLabels[i].color = ModernUITheme.AccentGold;
                    }
                    if (trackDateLabels[i] != null)
                    {
                        trackDateLabels[i].text = string.IsNullOrEmpty(rec.achievedDate) ? "Hôm nay" : rec.achievedDate;
                    }
                }
                else
                {
                    if (trackTimeLabels[i] != null)
                    {
                        trackTimeLabels[i].text = "--:--.--";
                        trackTimeLabels[i].color = ModernUITheme.TextMuted;
                    }
                    if (trackDateLabels[i] != null) trackDateLabels[i].text = "--";
                }
            }
        }

        private static string FormatCupStatus(CupRecord rec)
        {
            if (rec == null || rec.bestRank <= 0) return "<color=#6F809E>Chưa chinh phục</color>";
            string medal = rec.bestRank switch
            {
                1 => "<color=#FFCE2E><b>CÚP VÀNG (1ST)</b></color>",
                2 => "<color=#DCE6F5><b>CÚP BẠC (2ND)</b></color>",
                3 => "<color=#FF9955><b>CÚP ĐỒNG (3RD)</b></color>",
                _ => $"Hạng {rec.bestRank}"
            };
            return $"{medal} ({rec.totalPoints}đ)";
        }

        private static string FormatLapTime(float sec)
        {
            int min = Mathf.FloorToInt(sec / 60f);
            float rem = sec % 60f;
            return $"{min:00}:{rem:00.00}";
        }

        private void OnSaveNameClicked()
        {
            string raw = playerNameInput != null ? playerNameInput.text : string.Empty;
            if (ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.SetPlayerName(raw);
                if (playerNameInput != null) playerNameInput.text = ProgressionManager.Instance.PlayerName;
            }
            if (nameFeedbackText != null)
            {
                nameFeedbackText.text = "[V] Đã lưu biệt danh tay đua!";
                feedbackHideTime = Time.unscaledTime + 2.5f;
            }
            AudioManager.Instance?.PlayItemFanfare();
        }
    }
}
