using System;
using UnityEngine;
using Worlzz.Audio;
using Worlzz.Progression;
using Worlzz.Race;

namespace Worlzz.GameModes
{
    /// <summary>
    /// Singleton quản lý Chế độ Đua tính giờ (Time Trial Mode):
    /// - Đua solo 1 mình trên đường đua, tắt hoàn toàn xe AI và vật phẩm vũ khí gây nhiễu.
    /// - Đồng hồ bấm giờ chuẩn xác từng mili-giây (00:00.000).
    /// - So sánh chênh lệch thời gian tại từng Checkpoint (Sector Splits Delta: Xanh lá nếu nhanh hơn kỷ lục, Đỏ nếu chậm hơn).
    /// - Tự động ghi nhận và vinh danh kỷ lục Best Lap vào hệ thống Save Data.
    /// </summary>
    public class TimeTrialManager : MonoBehaviour
    {
        public static TimeTrialManager Instance { get; private set; }

        [Header("State")]
        public bool IsTimeTrialActive { get; private set; } = false;
        public string CurrentTrackId { get; private set; } = string.Empty;
        public float CurrentLapTime { get; private set; } = 0f;
        public float BestLapTime { get; private set; } = 0f;
        public float LastSplitDelta { get; private set; } = 0f; // < 0 là nhanh hơn, > 0 là chậm hơn

        private bool isTimerRunning = false;
        private int currentCheckpointIdx = 0;
        private readonly System.Collections.Generic.Dictionary<int, float> recordSplitTimes = new System.Collections.Generic.Dictionary<int, float>();

        // Events
        public static event Action<float> OnBestLapBeaten; // newBestTime
        public static event Action<float> OnSplitPassed; // deltaSeconds

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (IsTimeTrialActive && isTimerRunning)
            {
                CurrentLapTime += Time.deltaTime;
            }
        }

        public void StartTimeTrial(string trackId)
        {
            IsTimeTrialActive = true;
            CurrentTrackId = trackId;
            TrackDatabase.ActiveTrackId = trackId;
            CurrentLapTime = 0f;
            currentCheckpointIdx = 0;
            LastSplitDelta = 0f;
            isTimerRunning = false;

            // Nạp kỷ lục Best Lap từ ProgressionManager
            BestLapTime = 0f;
            if (ProgressionManager.Instance != null)
            {
                var rec = ProgressionManager.Instance.Data.bestLaps.Find(b => b.trackId == trackId);
                if (rec != null)
                {
                    BestLapTime = rec.bestLapSeconds;
                }
            }

            Debug.Log($"[TimeTrialManager] ⏱️ Bắt đầu Chế độ Time Trial trên bản đồ {trackId}! Kỷ lục hiện tại: {(BestLapTime > 0 ? FormatTime(BestLapTime) : "Chưa có")}");
        }

        public void OnCountdownGo()
        {
            if (!IsTimeTrialActive) return;
            isTimerRunning = true;
            CurrentLapTime = 0f;
        }

        public void OnCheckpointHit(int checkpointIndex)
        {
            if (!IsTimeTrialActive || !isTimerRunning) return;

            currentCheckpointIdx = checkpointIndex;

            // So sánh Sector Split
            if (recordSplitTimes.TryGetValue(checkpointIndex, out float prevSplit))
            {
                LastSplitDelta = CurrentLapTime - prevSplit;
                OnSplitPassed?.Invoke(LastSplitDelta);
            }
            else
            {
                recordSplitTimes[checkpointIndex] = CurrentLapTime;
            }
        }

        public void OnLapCompleted(float lapTime)
        {
            if (!IsTimeTrialActive) return;

            bool isNewRecord = (BestLapTime <= 0f || lapTime < BestLapTime);

            if (isNewRecord)
            {
                float oldBest = BestLapTime;
                BestLapTime = lapTime;
                Debug.Log($"[TimeTrialManager] 🏆 PHÁ KỶ LỤC VÒNG CHẠY! Thành tích mới: {FormatTime(lapTime)} (Kỷ lục cũ: {FormatTime(oldBest)})");

                // Thưởng phá kỷ lục
                if (ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.AddCoins(300, "Thưởng Phá Kỷ Lục Best Lap");
                    ProgressionManager.Instance.AddXP(200);

                    var rec = ProgressionManager.Instance.Data.bestLaps.Find(b => b.trackId == CurrentTrackId);
                    if (rec == null)
                    {
                        ProgressionManager.Instance.Data.bestLaps.Add(new BestLapRecord
                        {
                            trackId = CurrentTrackId,
                            bestLapSeconds = lapTime,
                            achievedDate = DateTime.UtcNow.ToString("d")
                        });
                    }
                    else
                    {
                        rec.bestLapSeconds = lapTime;
                    }
                    ProgressionManager.Instance.Save();
                }

                AudioManager.Instance?.PlayItemFanfare();
                OnBestLapBeaten?.Invoke(lapTime);
            }

            CurrentLapTime = 0f;
        }

        public void EndTimeTrial()
        {
            IsTimeTrialActive = false;
            isTimerRunning = false;
        }

        public static string FormatTime(float seconds)
        {
            if (seconds <= 0f) return "--:--.---";
            int min = Mathf.FloorToInt(seconds / 60f);
            float sec = seconds % 60f;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:00}:{1:00.000}", min, sec);
        }
    }
}

