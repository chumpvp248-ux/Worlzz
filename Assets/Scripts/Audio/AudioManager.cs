using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Worlzz.Race;
using Worlzz.SceneManagement;

namespace Worlzz.Audio
{
    /// <summary>
    /// Singleton quản lý toàn bộ hệ thống âm thanh (SFX & BGM) trong game:
    /// - Quản lý SFX phát 1 lần (Crash, Pickup, Rocket, Nitro, Explosion).
    /// - Tính toán khoảng cách (Spatial 2D Attenuation) giảm âm lượng nếu vị trí phát ra xa xe người chơi.
    /// - Nhạc nền BGM chuyển bài linh hoạt với hiệu ứng Cross-Fade (Chill ở Lobby, Rock/DnB dồn dập khi đua).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Background Music (BGM)")]
        [Tooltip("Nhạc nền êm dịu phong cách Synthwave/Chill ở phòng chờ Lobby.")]
        [SerializeField] private AudioClip lobbyMusicClip;

        [Tooltip("Nhạc nền Rock / Drum & Bass dồn dập, kích thích khi vào cuộc đua.")]
        [SerializeField] private AudioClip raceMusicClip;

        [Range(0f, 1f)]
        [SerializeField] private float bgmVolume = 0.75f;

        [Header("Sound Effects (SFX Clips)")]
        [SerializeField] private AudioClip crashSoftClip;
        [SerializeField] private AudioClip crashHardClip;
        [SerializeField] private AudioClip itemPickupClip;
        [SerializeField] private AudioClip rocketLaunchClip;
        [SerializeField] private AudioClip nitroBoostClip;
        [SerializeField] private AudioClip explosionClip;
        [SerializeField] private AudioClip oilSlipClip;
        [SerializeField] private AudioClip crateBreakClip;
        [SerializeField] private AudioClip countdownBeepClip;
        [SerializeField] private AudioClip countdownGoClip;
        [SerializeField] private AudioClip rouletteTickClip;
        [SerializeField] private AudioClip itemFanfareClip;
        [SerializeField] private AudioClip starPowerClip;

        [Header("Spatial Attenuation Settings")]
        [Tooltip("Khoảng cách tối đa (mét) có thể nghe thấy âm thanh từ các xe khác.")]
        [SerializeField] private float maxAudibleDistance = 32f;

        [Range(0f, 1f)]
        [SerializeField] private float sfxMasterVolume = 1.0f;

        public float BGMVolume
        {
            get => bgmVolume;
            set
            {
                bgmVolume = Mathf.Clamp01(value);
                if (bgmSourceA != null && isSourceAPlaying) bgmSourceA.volume = bgmVolume;
                if (bgmSourceB != null && !isSourceAPlaying) bgmSourceB.volume = bgmVolume;
            }
        }

        public float SFXMasterVolume
        {
            get => sfxMasterVolume;
            set => sfxMasterVolume = Mathf.Clamp01(value);
        }

        // Dual AudioSources cho hiệu ứng Cross-Fade mượt mà
        private AudioSource bgmSourceA;
        private AudioSource bgmSourceB;
        private bool isSourceAPlaying = false;
        private Coroutine crossFadeCoroutine;

        // AudioSource phát SFX toàn cục không phụ thuộc vị trí
        private AudioSource globalSfxSource;
        private readonly Dictionary<string, AudioClip> proceduralClipCache = new Dictionary<string, AudioClip>();

        public AudioClip LobbyMusicClip => lobbyMusicClip;
        public AudioClip RaceMusicClip => raceMusicClip;

        public void EnsureAudioInitialized()
        {
            if (globalSfxSource == null && gameObject != null)
            {
                InitializeAudioSources();
            }
            GenerateProceduralClipsIfNeeded();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            InitializeAudioSources();
        }

        private void InitializeAudioSources()
        {
            bgmSourceA = gameObject.AddComponent<AudioSource>();
            bgmSourceB = gameObject.AddComponent<AudioSource>();
            globalSfxSource = gameObject.AddComponent<AudioSource>();

            bgmSourceA.loop = true;
            bgmSourceB.loop = true;
            bgmSourceA.playOnAwake = false;
            bgmSourceB.playOnAwake = false;
            bgmSourceA.spatialBlend = 0f;
            bgmSourceB.spatialBlend = 0f;

            globalSfxSource.spatialBlend = 0f;
            globalSfxSource.playOnAwake = false;

            GenerateProceduralClipsIfNeeded();
        }

        private void Start()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;

            // Khởi động phát nhạc Lobby ban đầu
            PlayLobbyMusic();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                foreach (var kvp in proceduralClipCache)
                {
                    if (kvp.Value != null)
                    {
                        Destroy(kvp.Value);
                    }
                }
                proceduralClipCache.Clear();
            }
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Tự động nhận diện Scene để chuyển bài BGM phù hợp
            if (scene.name == GameSceneLoader.SCENE_MAIN_MENU)
            {
                PlayLobbyMusic();
            }
            else if (scene.name == GameSceneLoader.SCENE_CITY_CIRCUIT || scene.name == GameSceneLoader.SCENE_INDUSTRIAL || scene.name == GameSceneLoader.SCENE_GRAND_PRIX)
            {
                PlayRaceMusic();
            }
        }

        #region BGM Cross-Fade System
        public void PlayLobbyMusic(float fadeDuration = 1.5f)
        {
            if (lobbyMusicClip != null)
            {
                CrossFadeBGM(lobbyMusicClip, fadeDuration);
            }
        }

        public void PlayRaceMusic(float fadeDuration = 1.2f)
        {
            if (raceMusicClip != null)
            {
                CrossFadeBGM(raceMusicClip, fadeDuration);
            }
        }

        /// <summary>
        /// Chuyển đổi nhạc nền mượt mà giữa bài cũ và bài mới (Cross-Fade).
        /// </summary>
        public void CrossFadeBGM(AudioClip newClip, float duration = 1.5f)
        {
            if (newClip == null) return;

            AudioSource activeSource = isSourceAPlaying ? bgmSourceA : bgmSourceB;
            AudioSource newSource = isSourceAPlaying ? bgmSourceB : bgmSourceA;

            if (activeSource.clip == newClip && activeSource.isPlaying) return;

            if (crossFadeCoroutine != null) StopCoroutine(crossFadeCoroutine);
            crossFadeCoroutine = StartCoroutine(CrossFadeRoutine(activeSource, newSource, newClip, duration));
            isSourceAPlaying = !isSourceAPlaying;
        }

        private IEnumerator CrossFadeRoutine(AudioSource fromSource, AudioSource toSource, AudioClip newClip, float duration)
        {
            toSource.clip = newClip;
            toSource.volume = 0f;
            toSource.Play();

            float elapsed = 0f;
            float startVol = fromSource.isPlaying ? fromSource.volume : 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / duration;

                fromSource.volume = Mathf.Lerp(startVol, 0f, t);
                toSource.volume = Mathf.Lerp(0f, bgmVolume, t);
                yield return null;
            }

            fromSource.Stop();
            fromSource.volume = 0f;
            toSource.volume = bgmVolume;
            crossFadeCoroutine = null;
        }
        #endregion

        #region Spatial 2D SFX System
        /// <summary>
        /// Phát âm thanh hiệu ứng tại một tọa độ thế giới (World Position),
        /// tự động giảm âm lượng theo khoảng cách đến Camera của người chơi.
        /// </summary>
        public void PlaySFXAtPosition(AudioClip clip, Vector3 worldPosition, float volume = 1f)
        {
            if (!Application.isPlaying || clip == null) return;

            Vector3 listenerPos = UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.position : Vector3.zero;
            float distance = Vector2.Distance(worldPosition, listenerPos);

            // Nếu âm thanh xảy ra quá xa ngoài màn hình thì bỏ qua
            if (distance > maxAudibleDistance) return;

            // Tính toán suy hao âm lượng theo cự ly (0 đến 1)
            float attenuation = Mathf.Clamp01(1f - (distance / maxAudibleDistance));
            float finalVolume = volume * attenuation * sfxMasterVolume;

            // Tính toán cân bằng loa trái/phải (Stereo Pan) theo vị trí X
            float pan = Mathf.Clamp((worldPosition.x - listenerPos.x) / 18f, -0.85f, 0.85f);

            // Tạo GameObject tạm thời dưới AudioManager để phát âm thanh
            GameObject tempAudioObj = new GameObject($"SFX_{clip.name}");
            tempAudioObj.transform.SetParent(this.transform);
            tempAudioObj.transform.position = worldPosition;

            AudioSource tempSource = tempAudioObj.AddComponent<AudioSource>();
            tempSource.clip = clip;
            tempSource.volume = finalVolume;
            tempSource.panStereo = pan;
            tempSource.spatialBlend = 0f; // Đã tự tính attenuation và panStereo chính xác
            tempSource.Play();

            Destroy(tempAudioObj, clip.length + 0.1f);
        }

        public void PlayGlobalSFX(AudioClip clip, float volume = 1f)
        {
            if (clip != null && globalSfxSource != null)
            {
                globalSfxSource.PlayOneShot(clip, volume * sfxMasterVolume);
            }
        }
        #endregion

        #region Convenience SFX Methods
        public void PlayCrash(Vector3 pos, float impactVelocity)
        {
            AudioClip clip = (impactVelocity > 10f) ? crashHardClip : crashSoftClip;
            float vol = Mathf.Clamp01(impactVelocity / 15f);
            PlaySFXAtPosition(clip, pos, vol);
        }

        public void PlayPickup(Vector3 pos) => PlaySFXAtPosition(itemPickupClip, pos, 0.9f);
        public void PlayRocketLaunch(Vector3 pos) => PlaySFXAtPosition(rocketLaunchClip, pos, 1.0f);
        public void PlayNitro(Vector3 pos) => PlaySFXAtPosition(nitroBoostClip, pos, 1.0f);
        public void PlayExplosion(Vector3 pos) => PlaySFXAtPosition(explosionClip, pos, 1.2f);
        public void PlayOilSlip(Vector3 pos) => PlaySFXAtPosition(oilSlipClip, pos, 0.85f);
        public void PlayCrateBreak(Vector3 pos) => PlaySFXAtPosition(crateBreakClip, pos, 0.8f);
        public void PlayCountdownBeep() => PlayGlobalSFX(countdownBeepClip, 0.9f);
        public void PlayCountdownGo() => PlayGlobalSFX(countdownGoClip, 1.1f);
        public void PlayRouletteTick() => PlayGlobalSFX(rouletteTickClip, 0.85f);
        public void PlayItemFanfare() => PlayGlobalSFX(itemFanfareClip, 1.0f);
        public void PlayStarman(Vector3 pos) => PlaySFXAtPosition(starPowerClip, pos, 1.0f);

        // Các hiệu ứng âm thanh kỹ năng đua xe mới (Drift Mini-Turbo, Start Dash, Drafting, Missile Alert, Final Lap, Train Horn)
        private AudioClip GetOrCreateCachedClip(string key, Func<AudioClip> factory)
        {
            if (proceduralClipCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }
            AudioClip created = factory();
            if (created != null) proceduralClipCache[key] = created;
            return created;
        }

        public void PlayMiniTurboSpark(Vector3 pos, int tier)
        {
            float freq = tier == 1 ? 880f : (tier == 2 ? 1174.66f : 1567.98f);
            string key = $"TurboSpark_{tier}";
            AudioClip clip = GetOrCreateCachedClip(key, () => CreateToneClip(key, freq, 0.08f));
            PlaySFXAtPosition(clip, pos, 0.75f);
        }

        public void PlayMiniTurboRelease(Vector3 pos, int tier)
        {
            float endFreq = tier == 1 ? 1200f : (tier == 2 ? 1600f : 2000f);
            string key = $"TurboRelease_{tier}";
            AudioClip clip = GetOrCreateCachedClip(key, () => CreateSweepClip(key, 400f, endFreq, 0.35f + tier * 0.1f));
            PlaySFXAtPosition(clip, pos, 1.0f + tier * 0.15f);
        }

        public void PlayRocketStart(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("RocketStart", () => CreateSweepClip("RocketStart", 350f, 1800f, 0.7f));
            PlaySFXAtPosition(clip, pos, 1.3f);
        }

        public void PlayEngineStall(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("EngineStall", () => CreateSweepClip("EngineStall", 300f, 100f, 0.5f));
            PlaySFXAtPosition(clip, pos, 0.9f);
        }

        public void PlayDraftingWhoosh(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("DraftingWhoosh", () => CreateSweepClip("DraftingWhoosh", 500f, 1300f, 0.45f));
            PlaySFXAtPosition(clip, pos, 0.85f);
        }

        public void PlayMissileWarning()
        {
            AudioClip clip = GetOrCreateCachedClip("MissileAlert", () => CreateToneClip("MissileAlert", 1318.5f, 0.1f));
            PlayGlobalSFX(clip, 0.9f);
        }

        public void PlayFinalLapFanfare()
        {
            AudioClip clip = GetOrCreateCachedClip("FinalLapFanfare", () => CreateFanfareClip("FinalLapFanfare", 0.65f));
            PlayGlobalSFX(clip, 1.15f);
        }

        public void PlayTrainHorn(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("TrainHorn", () => CreateTrainHornClip("TrainHorn", 0.9f));
            PlaySFXAtPosition(clip, pos, 1.25f);
        }

        public void PlayCoinPickup(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("CoinPickup", () => CreateCoinChimeClip("CoinPickup", 0.22f));
            PlaySFXAtPosition(clip, pos, 0.9f);
        }

        public void PlayShieldActivate(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("ShieldActivate", () => CreateSweepClip("ShieldActivate", 360f, 960f, 0.28f));
            PlaySFXAtPosition(clip, pos, 0.9f);
        }

        public void PlayShieldBlock(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("ShieldBlock", () => CreateSweepClip("ShieldBlock", 1200f, 380f, 0.30f));
            PlaySFXAtPosition(clip, pos, 1.05f);
        }

        public void PlayEmpShockwave(Vector3 pos)
        {
            AudioClip clip = GetOrCreateCachedClip("EmpShockwave", () => CreateSweepClip("EmpShockwave", 1450f, 160f, 0.45f));
            PlaySFXAtPosition(clip, pos, 1.15f);
        }

        public void PlayComboUp(int comboCount)
        {
            int tier = Mathf.Clamp(comboCount, 1, 6);
            string key = $"ComboUp_{tier}";
            float baseFreq = 523.25f * Mathf.Pow(1.12246f, tier - 1);
            AudioClip clip = GetOrCreateCachedClip(key, () => CreateToneClip(key, baseFreq, 0.12f));
            PlayGlobalSFX(clip, 0.72f);
        }

        public void PlayAchievementUnlock()
        {
            AudioClip clip = GetOrCreateCachedClip("AchievementFanfare", () => CreateFanfareClip("AchievementFanfare", 0.75f));
            PlayGlobalSFX(clip, 1.1f);
        }

        private AudioClip CreateCoinChimeClip(string name, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float progress = (float)i / samples;
                float freq = progress < 0.35f ? 987.77f : 1318.51f; // B5 -> E6 Arcade Coin chime
                float env = 1f - progress * 0.8f;
                float t = (float)i / sampleRate;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.55f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Đẩy nhanh nhịp điệu (BPM / Pitch) của nhạc nền khi bước vào vòng đua quyết định (Final Lap).
        /// </summary>
        public void SetBgmPitch(float pitch)
        {
            if (bgmSourceA != null) bgmSourceA.pitch = pitch;
            if (bgmSourceB != null) bgmSourceB.pitch = pitch;
        }

        public void ResetBgmPitch()
        {
            if (bgmSourceA != null) bgmSourceA.pitch = 1.0f;
            if (bgmSourceB != null) bgmSourceB.pitch = 1.0f;
        }
        #endregion

        #region Procedural Audio Synthesis Fallback
        private void ResolveAudioClip(ref AudioClip target, string resourceName, string fallbackKey, Func<AudioClip> fallbackFactory)
        {
            if (target == null && !string.IsNullOrEmpty(resourceName))
            {
                target = Resources.Load<AudioClip>($"Audio/{resourceName}");
            }
            if (target == null && fallbackFactory != null)
            {
                target = GetOrCreateCachedClip(fallbackKey, fallbackFactory);
            }
        }

        private void GenerateProceduralClipsIfNeeded()
        {
            ResolveAudioClip(ref lobbyMusicClip, "LobbyBGM", "SynthLobbyBGM", CreateSynthwaveLobbyBgmClip);
            ResolveAudioClip(ref raceMusicClip, "RaceBGM", "SynthRaceBGM", CreateArcadeRaceBgmClip);
            ResolveAudioClip(ref countdownBeepClip, "CountdownBeep", "SynthBeep", () => CreateToneClip("SynthBeep", 880f, 0.15f));
            ResolveAudioClip(ref countdownGoClip, "CountdownGo", "SynthGo", () => CreateToneClip("SynthGo", 1760f, 0.45f));
            ResolveAudioClip(ref itemPickupClip, "ItemPickup", "SynthPickup", () => CreateArpeggioClip("SynthPickup", 0.25f));
            ResolveAudioClip(ref rouletteTickClip, "RouletteTick", "SynthTick", () => CreateToneClip("SynthTick", 1046.5f, 0.05f));
            ResolveAudioClip(ref itemFanfareClip, "ItemFanfare", "SynthFanfare", () => CreateFanfareClip("SynthFanfare", 0.4f));
            ResolveAudioClip(ref starPowerClip, "StarPower", "SynthStar", () => CreateSweepClip("SynthStar", 600f, 1500f, 0.5f));
            ResolveAudioClip(ref crashSoftClip, "CrashSoft", "SynthCrashSoft", () => CreateNoiseClip("SynthCrashSoft", 0.2f, 0.6f));
            ResolveAudioClip(ref crashHardClip, "CrashHard", "SynthCrashHard", () => CreateNoiseClip("SynthCrashHard", 0.5f, 1.0f));
            ResolveAudioClip(ref explosionClip, "Explosion", "SynthExplosion", () => CreateExplosionClip("SynthExplosion", 0.8f));
            ResolveAudioClip(ref rocketLaunchClip, "RocketLaunch", "SynthRocket", () => CreateSweepClip("SynthRocket", 200f, 900f, 0.35f));
            ResolveAudioClip(ref nitroBoostClip, "NitroBoost", "SynthNitro", () => CreateSweepClip("SynthNitro", 400f, 1200f, 0.6f));
            ResolveAudioClip(ref oilSlipClip, "OilSlip", "SynthSlip", () => CreateSweepClip("SynthSlip", 800f, 300f, 0.3f));
            ResolveAudioClip(ref crateBreakClip, "CrateBreak", "SynthCrate", () => CreateNoiseClip("SynthCrate", 0.25f, 0.8f));
        }

        private AudioClip CreateSynthwaveLobbyBgmClip()
        {
            int sampleRate = 22050;
            float duration = 8.0f; // 4 bars @ 120 BPM seamless loop
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float[] bassRoots = { 65.41f, 55.00f, 49.00f, 55.00f }; // C2 -> A1 -> G1 -> A1
            float[] arpNotes = { 261.63f, 329.63f, 392.00f, 523.25f }; // C4 E4 G4 C5

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                int bar = (int)(t / 2.0f) % 4;
                float bassFreq = bassRoots[bar];
                float pad = (Mathf.Sin(2f * Mathf.PI * bassFreq * t) + 0.4f * Mathf.Sin(4f * Mathf.PI * bassFreq * t)) * 0.16f;

                int step = (int)(t * 4.0f) % 4;
                float stepPos = (t * 4.0f) % 1.0f;
                float arpEnv = Mathf.Exp(-3.5f * stepPos);
                float arpFreq = arpNotes[(step + bar) % arpNotes.Length];
                float arp = Mathf.Sin(2f * Mathf.PI * arpFreq * t) * arpEnv * 0.10f;

                data[i] = Mathf.Clamp(pad + arp, -0.45f, 0.45f);
            }

            AudioClip clip = AudioClip.Create("SynthLobbyBGM", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateArcadeRaceBgmClip()
        {
            int sampleRate = 22050;
            float duration = 4.0f; // High-tempo seamless loop (~150 BPM feel)
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float[] bassNotes = { 73.42f, 73.42f, 87.31f, 98.00f }; // D2, D2, F2, G2
            float[] leadNotes = { 293.66f, 349.23f, 440.00f, 587.33f, 523.25f, 440.00f, 392.00f, 440.00f };

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                int bar = (int)t % 4;
                float beatPos = (t * 2.5f) % 1.0f;
                float kickEnv = Mathf.Exp(-14f * beatPos);
                float kick = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 42f, beatPos) * beatPos) * kickEnv * 0.22f;

                float eighthPos = (t * 5.0f) % 1.0f;
                float bassEnv = Mathf.Exp(-4.5f * eighthPos);
                float bassF = bassNotes[bar];
                float bass = (Mathf.Sin(2f * Mathf.PI * bassF * t) * 0.7f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * bassF * t)) * 0.15f) * bassEnv * 0.15f;

                int leadIdx = (int)(t * 4.0f) % leadNotes.Length;
                float leadPos = (t * 4.0f) % 1.0f;
                float leadEnv = Mathf.Exp(-3.0f * leadPos);
                float lead = Mathf.Sin(2f * Mathf.PI * leadNotes[leadIdx] * t) * leadEnv * 0.09f;

                data[i] = Mathf.Clamp(kick + bass + lead, -0.55f, 0.55f);
            }

            AudioClip clip = AudioClip.Create("SynthRaceBGM", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateTrainHornClip(string name, float duration)
        {
            int sampleRate = 22050;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin(Mathf.Clamp01((float)i / samples) * Mathf.PI);
                // Hợp âm còi tàu 2 tông (311Hz + 392Hz)
                float s = Mathf.Sin(2f * Mathf.PI * 311.13f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 392.00f * t) * 0.5f;
                data[i] = s * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateFanfareClip(string name, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = (t < duration * 0.33f) ? 523.25f : ((t < duration * 0.66f) ? 659.25f : 783.99f); // C5 - E5 - G5
                float env = 1f - ((float)i / samples);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.6f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateToneClip(string name, float freq, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin(Mathf.Clamp01((float)i / samples) * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateArpeggioClip(string name, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = (t < duration * 0.5f) ? 587.33f : 880f;
                float env = 1f - ((float)i / samples);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateNoiseClip(string name, float duration, float intensity)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float env = Mathf.Exp(-5f * ((float)i / samples));
                data[i] = (UnityEngine.Random.value * 2f - 1f) * env * intensity * 0.5f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateSweepClip(string name, float startFreq, float endFreq, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateExplosionClip(string name, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float progress = (float)i / samples;
                float env = Mathf.Exp(-3.5f * progress);
                float noise = UnityEngine.Random.value * 2f - 1f;
                float subBass = Mathf.Sin(2f * Mathf.PI * 65f * t);
                data[i] = (noise * 0.6f + subBass * 0.4f) * env * 0.65f;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
        #endregion
    }
}
