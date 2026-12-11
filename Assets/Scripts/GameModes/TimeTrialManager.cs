using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Worlzz.Audio;
using Worlzz.Car;
using Worlzz.Network;
using Worlzz.Progression;
using Worlzz.Race;
using Worlzz.Sprites;

namespace Worlzz.GameModes
{
    /// <summary>
    /// Singleton quản lý Chế độ Đua tính giờ (Time Trial Mode):
    /// - Đua solo 1 mình trên đường đua, tắt hoàn toàn xe AI và vật phẩm vũ khí gây nhiễu.
    /// - Đồng hồ bấm giờ chuẩn xác từng mili-giây (00:00.000).
    /// - So sánh chênh lệch thời gian tại từng Checkpoint (Sector Splits Delta).
    /// - Ghi hình Ghost Car kỷ lục & phát lại Xe Ma Hologram xanh dương theo thời gian thực!
    /// </summary>
    public class TimeTrialManager : MonoBehaviour
    {
        [Serializable]
        public struct GhostFrame
        {
            public float t;
            public float x;
            public float y;
            public float zRot;
        }

        [Serializable]
        private class GhostRecordingData
        {
            public string trackId;
            public float lapTime;
            public int carVariant;
            public List<GhostFrame> frames = new List<GhostFrame>();
        }

        public static TimeTrialManager Instance { get; private set; }

        [Header("State")]
        public bool IsTimeTrialActive { get; private set; } = false;
        public string CurrentTrackId { get; private set; } = string.Empty;
        public float CurrentLapTime { get; private set; } = 0f;
        public float BestLapTime { get; private set; } = 0f;
        public float LastSplitDelta { get; private set; } = 0f; // < 0 là nhanh hơn, > 0 là chậm hơn

        private bool isTimerRunning = false;
        private int currentCheckpointIdx = 0;
        private readonly Dictionary<int, float> recordSplitTimes = new Dictionary<int, float>();

        // Ghost Car System
        private const float GHOST_SAMPLE_INTERVAL = 0.06f;
        private readonly List<GhostFrame> activeRecording = new List<GhostFrame>(1024);
        private GhostRecordingData bestGhostData;
        private float nextGhostSampleTime = 0f;
        private int ghostPlaybackCursor = 0;
        private Transform cachedLocalCarTransform;
        private CarVisuals cachedLocalCarVisuals;
        private Transform ghostTransform;
        private SpriteRenderer ghostRenderer;

        public bool HasGhostRecording => bestGhostData != null && bestGhostData.frames != null && bestGhostData.frames.Count > 1;
        public int GhostFrameCount => bestGhostData != null && bestGhostData.frames != null ? bestGhostData.frames.Count : 0;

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
                UpdateGhostRecorderAndPlayback();
            }
        }

        private void OnDisable()
        {
            DestroyGhostVisual();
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

            recordSplitTimes.Clear();
            activeRecording.Clear();
            nextGhostSampleTime = 0f;
            ghostPlaybackCursor = 0;
            cachedLocalCarTransform = null;
            cachedLocalCarVisuals = null;
            DestroyGhostVisual();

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

            LoadGhostForTrack(trackId);
            Debug.Log($"[TimeTrialManager] ⏱️ Bắt đầu Chế độ Time Trial trên bản đồ {trackId}! Kỷ lục: {(BestLapTime > 0 ? FormatTime(BestLapTime) : "Chưa có")} | Ghost frames: {GhostFrameCount}");
        }

        public void OnCountdownGo()
        {
            if (!IsTimeTrialActive) return;
            isTimerRunning = true;
            CurrentLapTime = 0f;
            activeRecording.Clear();
            nextGhostSampleTime = 0f;
            ghostPlaybackCursor = 0;
            RecordCurrentCarSample(0f);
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

            RecordCurrentCarSample(lapTime);
            bool isNewRecord = (BestLapTime <= 0f || lapTime < BestLapTime);

            if (isNewRecord)
            {
                float oldBest = BestLapTime;
                BestLapTime = lapTime;
                Debug.Log($"[TimeTrialManager] 🏆 PHÁ KỶ LỤC VÒNG CHẠY! Thành tích mới: {FormatTime(lapTime)} (Kỷ lục cũ: {FormatTime(oldBest)})");

                if (activeRecording.Count >= 2)
                {
                    int carVar = cachedLocalCarVisuals != null ? cachedLocalCarVisuals.CurrentVariantIndex : 0;
                    bestGhostData = new GhostRecordingData
                    {
                        trackId = CurrentTrackId,
                        lapTime = lapTime,
                        carVariant = carVar,
                        frames = new List<GhostFrame>(activeRecording)
                    };
                    SaveGhostForTrack(CurrentTrackId, bestGhostData);
                }

                // Thưởng phá kỷ lục
                if (ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.AddCoins(300, "Thưởng Phá Kỷ Lục Best Lap");
                    ProgressionManager.Instance.AddXP(200);
                    ProgressionManager.Instance.RecordBestLapTime(CurrentTrackId, lapTime, true);
                }

                AudioManager.Instance?.PlayItemFanfare();
                OnBestLapBeaten?.Invoke(lapTime);
            }

            CurrentLapTime = 0f;
            activeRecording.Clear();
            nextGhostSampleTime = 0f;
            ghostPlaybackCursor = 0;
        }

        public void EndTimeTrial()
        {
            IsTimeTrialActive = false;
            isTimerRunning = false;
            activeRecording.Clear();
            DestroyGhostVisual();
        }

        private void UpdateGhostRecorderAndPlayback()
        {
            if (cachedLocalCarTransform == null)
            {
                var cars = CarHealthAndCombat.AllCars;
                for (int i = 0; i < cars.Count; i++)
                {
                    if (cars[i] != null && !cars[i].IsAIBot)
                    {
                        cachedLocalCarTransform = cars[i].transform;
                        cachedLocalCarVisuals = cars[i].GetComponent<CarVisuals>();
                        break;
                    }
                }
            }

            if (cachedLocalCarTransform != null && CurrentLapTime >= nextGhostSampleTime)
            {
                RecordCurrentCarSample(CurrentLapTime);
                nextGhostSampleTime = CurrentLapTime + GHOST_SAMPLE_INTERVAL;
            }

            if (HasGhostRecording && TrySampleGhostPose(CurrentLapTime, out Vector3 gPos, out float gRot))
            {
                EnsureGhostVisual();
                if (ghostTransform != null)
                {
                    ghostTransform.position = gPos;
                    ghostTransform.rotation = Quaternion.Euler(0f, 0f, gRot);
                }
                if (ghostRenderer != null)
                {
                    float pulse = 0.36f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f);
                    ghostRenderer.color = new Color(0.22f, 0.94f, 1f, pulse);
                }
            }
        }

        private void RecordCurrentCarSample(float timeStamp)
        {
            if (cachedLocalCarTransform == null) return;
            activeRecording.Add(new GhostFrame
            {
                t = timeStamp,
                x = cachedLocalCarTransform.position.x,
                y = cachedLocalCarTransform.position.y,
                zRot = cachedLocalCarTransform.eulerAngles.z
            });
        }

        public bool TrySampleGhostPose(float lapTime, out Vector3 position, out float zRotation)
        {
            position = Vector3.zero;
            zRotation = 0f;
            if (!HasGhostRecording) return false;

            List<GhostFrame> frames = bestGhostData.frames;
            if (lapTime <= frames[0].t)
            {
                position = new Vector3(frames[0].x, frames[0].y, 0f);
                zRotation = frames[0].zRot;
                return true;
            }

            int lastIdx = frames.Count - 1;
            if (lapTime >= frames[lastIdx].t)
            {
                position = new Vector3(frames[lastIdx].x, frames[lastIdx].y, 0f);
                zRotation = frames[lastIdx].zRot;
                return true;
            }

            if (ghostPlaybackCursor >= lastIdx || frames[ghostPlaybackCursor].t > lapTime)
            {
                ghostPlaybackCursor = 0;
            }
            while (ghostPlaybackCursor + 1 < lastIdx && frames[ghostPlaybackCursor + 1].t < lapTime)
            {
                ghostPlaybackCursor++;
            }

            GhostFrame a = frames[ghostPlaybackCursor];
            GhostFrame b = frames[ghostPlaybackCursor + 1];
            float span = Mathf.Max(0.0001f, b.t - a.t);
            float frac = Mathf.Clamp01((lapTime - a.t) / span);

            position = new Vector3(Mathf.Lerp(a.x, b.x, frac), Mathf.Lerp(a.y, b.y, frac), 0f);
            zRotation = Mathf.LerpAngle(a.zRot, b.zRot, frac);
            return true;
        }

        private void EnsureGhostVisual()
        {
            if (ghostTransform != null) return;
            GameObject go = new GameObject("GhostRacer_Hologram");
            ghostTransform = go.transform;
            ghostTransform.localScale = cachedLocalCarTransform != null ? cachedLocalCarTransform.localScale : Vector3.one * 2.4f;

            ghostRenderer = go.AddComponent<SpriteRenderer>();
            SpriteDatabase.EnsureLoaded();
            int variant = bestGhostData != null ? bestGhostData.carVariant : 0;
            ghostRenderer.sprite = SpriteDatabase.GetCarSprite(variant);
            ghostRenderer.sortingOrder = 4;
            ghostRenderer.color = new Color(0.22f, 0.94f, 1f, 0.42f);
        }

        private void DestroyGhostVisual()
        {
            if (ghostTransform != null)
            {
                Destroy(ghostTransform.gameObject);
                ghostTransform = null;
                ghostRenderer = null;
            }
        }

        private static string GetGhostFilePath(string trackId)
        {
            string safe = string.IsNullOrEmpty(trackId) ? "default" : trackId.Replace("/", "_").Replace("\\", "_");
            return Path.Combine(Application.persistentDataPath, $"worlzz_ghost_{safe}.json");
        }

        private void LoadGhostForTrack(string trackId)
        {
            bestGhostData = null;
            try
            {
                string path = GetGhostFilePath(trackId);
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path);
                if (!string.IsNullOrEmpty(json))
                {
                    bestGhostData = JsonUtility.FromJson<GhostRecordingData>(json);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TimeTrialManager] Could not load ghost file: {e.Message}");
            }
        }

        private static void SaveGhostForTrack(string trackId, GhostRecordingData data)
        {
            try
            {
                string path = GetGhostFilePath(trackId);
                string json = JsonUtility.ToJson(data);
                File.WriteAllText(path, json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TimeTrialManager] Could not save ghost file: {e.Message}");
            }
        }

        public void SetGhostFramesForTest(string trackId, float lapTime, int variant, List<GhostFrame> frames, bool persist = true)
        {
            CurrentTrackId = trackId;
            bestGhostData = new GhostRecordingData
            {
                trackId = trackId,
                lapTime = lapTime,
                carVariant = variant,
                frames = frames ?? new List<GhostFrame>()
            };
            ghostPlaybackCursor = 0;
            if (persist) SaveGhostForTrack(trackId, bestGhostData);
        }

        public void ClearGhostDataForTrack(string trackId)
        {
            bestGhostData = null;
            ghostPlaybackCursor = 0;
            try
            {
                string path = GetGhostFilePath(trackId);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception) { }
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

