using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Worlzz.UI
{
    /// <summary>
    /// Hiển thị một hàng thông tin người chơi trên Bảng tổng kết kết quả (Post-Race Results Table).
    /// </summary>
    public class PostRaceRowUI : MonoBehaviour
    {
        [Header("UI Text References")]
        [SerializeField] private TextMeshProUGUI rankText;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI totalTimeText;
        [SerializeField] private TextMeshProUGUI takedownsText;

        [Header("Styling")]
        [SerializeField] private Image rowBackgroundImage;
        [SerializeField] private Color localPlayerHighlightColor = new Color(0.14f, 0.16f, 0.26f, 0.96f);
        [SerializeField] private Color defaultRowColor = new Color(0.07f, 0.10f, 0.18f, 0.90f);

        public void BindData(int rank, string playerName, string totalTime, int kills, bool isLocalPlayer)
        {
            if (rankText != null)
            {
                rankText.text = rank switch
                {
                    1 => "1ST",
                    2 => "2ND",
                    3 => "3RD",
                    _ => $"{rank}TH"
                };

                rankText.color = rank switch
                {
                    1 => ModernUITheme.AccentGold,
                    2 => new Color(0.86f, 0.90f, 0.96f),
                    3 => new Color(0.92f, 0.58f, 0.26f),
                    _ => ModernUITheme.TextPrimary
                };
            }

            if (playerNameText != null)
            {
                playerNameText.text = isLocalPlayer
                    ? $"<color=#FFCE2E><b>{playerName}</b></color>"
                    : playerName;
            }

            if (totalTimeText != null)
            {
                totalTimeText.text = totalTime;
            }

            if (takedownsText != null)
            {
                takedownsText.text = $"{kills} KILLS";
                takedownsText.color = kills > 0 ? new Color(1f, 0.48f, 0.52f) : ModernUITheme.TextMuted;
            }

            Color borderCol = isLocalPlayer
                ? new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.72f)
                : (rank <= 3
                    ? new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.35f)
                    : ModernUITheme.BorderSubtle);

            Color fillCol = isLocalPlayer ? localPlayerHighlightColor : defaultRowColor;
            ModernUITheme.ApplyGlassCard(gameObject, fillCol, borderCol, false, false);
        }
    }
}
