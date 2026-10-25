using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Worlzz.UI
{
    /// <summary>
    /// Hiển thị một dòng thông báo hạ gục (Kill Feed) và tự động mờ dần rồi biến mất sau vài giây.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class KillFeedItem : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI textMessage;
        private CanvasGroup canvasGroup;

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (textMessage == null)
            {
                textMessage = GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        public void SetMessage(string message, float duration = 3.5f)
        {
            if (textMessage != null)
            {
                textMessage.text = message;
            }
            StartCoroutine(FadeOutRoutine(duration));
        }

        private IEnumerator FadeOutRoutine(float duration)
        {
            if (canvasGroup != null) canvasGroup.alpha = 1f;

            // Chờ thời gian hiển thị
            yield return new WaitForSeconds(duration - 0.8f);

            // Hiệu ứng mờ dần trong 0.8 giây
            float elapsed = 0f;
            while (elapsed < 0.8f)
            {
                elapsed += Time.deltaTime;
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / 0.8f);
                }
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
