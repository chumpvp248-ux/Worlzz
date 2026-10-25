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
        [SerializeField] private Color localPlayerHighlightColor = new Color(1f, 0.9f, 0.2f, 0.35f);
        [SerializeField] private Color defaultRowColor = new Color(0.1f, 0.1f, 0.15f, 0.5f);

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
                    1 => new Color(1f, 0.84f, 0f),
                    2 => new Color(0.85f, 0.85f, 0.9f),
                    3 => new Color(0.8f, 0.5f, 0.2f),
                    _ => Color.white
                };
            }

            if (playerNameText != null)
            {
                playerNameText.text = isLocalPlayer ? $"<color=yellow><b>{playerName} (Bạn)</b></color>" : playerName;
            }

            if (totalTimeText != null)
            {
                totalTimeText.text = totalTime;
            }

            if (takedownsText != null)
            {
                takedownsText.text = $"{kills} KILLS";
            }

            if (rowBackgroundImage != null)
            {
                rowBackgroundImage.color = isLocalPlayer ? localPlayerHighlightColor : defaultRowColor;
            }
        }
    }
}
