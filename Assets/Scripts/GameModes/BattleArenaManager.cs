using System;
using System.Collections.Generic;
using UnityEngine;
using Worlzz.Audio;
using Worlzz.Combat;
using Worlzz.Network;
using Worlzz.Progression;

namespace Worlzz.GameModes
{
    [Serializable]
    public class ArenaCombatant
    {
        public ulong clientId;
        public string racerName;
        public int livesLeft = 3;
        public int kills = 0;
        public bool isEliminated = false;
        public bool isPlayer = false;

        public ArenaCombatant(ulong id, string name, bool player)
        {
            clientId = id;
            racerName = name;
            livesLeft = 3;
            kills = 0;
            isEliminated = false;
            isPlayer = player;
        }
    }

    /// <summary>
    /// Singleton quản lý Chế độ Đấu trường Sinh tử (Battle Arena Deathmatch):
    /// - Không có vạch đích hay vòng đua! 8 xe tham chiến trong đấu trường khép kín.
    /// - Hệ thống 3 Mạng (Lives / Balloons) hoặc tính điểm hạ gục (Frags / Kills).
    /// - Đồng hồ đếm ngược 180 giây (3 phút).
    /// - Hộp quà Item Box hồi sinh liên tục sau 3 giây để giao tranh không ngừng nghỉ.
    /// - Xác định kẻ sống sót cuối cùng (Last Car Standing) hoặc người có nhiều mạng hạ gục nhất.
    /// </summary>
    public class BattleArenaManager : MonoBehaviour
    {
        public static BattleArenaManager Instance { get; private set; }

        public const float MATCH_DURATION = 180f; // 3 phút
        public const int INITIAL_LIVES = 3;

        [Header("Arena State")]
        public bool IsArenaActive { get; private set; } = false;
        public float TimeRemaining { get; private set; } = MATCH_DURATION;
        public bool IsMatchFinished { get; private set; } = false;

        private readonly List<ArenaCombatant> combatants = new List<ArenaCombatant>();
        public IReadOnlyList<ArenaCombatant> Combatants => combatants;

        // Events
        public static event Action<ulong, int> OnCombatantLivesChanged; // (clientId, livesLeft)
        public static event Action<ulong, string> OnCombatantEliminated; // (clientId, name)
        public static event Action<ArenaCombatant> OnArenaVictory; // winner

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
            if (IsArenaActive && !IsMatchFinished)
            {
                if (Worlzz.Race.RaceManager.Instance == null || Worlzz.Race.RaceManager.Instance.CanDrive)
                {
                    TimeRemaining -= Time.deltaTime;
                    if (TimeRemaining <= 0f)
                    {
                        TimeRemaining = 0f;
                        FinishArenaMatch();
                    }
                }
            }
        }

        public void StartArenaMatch()
        {
            IsArenaActive = true;
            IsMatchFinished = false;
            TimeRemaining = MATCH_DURATION;
            TrackDatabase.ActiveTrackId = "arena_01_colosseum";

            combatants.Clear();
            combatants.Add(new ArenaCombatant(0UL, "Bạn (Người chơi)", true));
            for (int i = 1; i < 8; i++)
            {
                combatants.Add(new ArenaCombatant(100UL + (ulong)i, $"AI Bot #{i}", false));
            }

            // Tăng tốc độ hồi sinh ItemBox lên 3 giây
            var spawners = UnityEngine.Object.FindObjectsByType<ItemBoxSpawner>();
            foreach (var spawner in spawners)
            {
                spawner.RespawnDuration = 3.0f;
            }

            Debug.Log("[BattleArenaManager] ⚔️ BẮT ĐẦU ĐẤU TRƯỜNG SINH TỬ! Thời gian: 180s • Mỗi xe 3 Mạng!");
        }

        public ArenaCombatant GetCombatant(ulong clientId)
        {
            return combatants.Find(c => c.clientId == clientId);
        }

        public bool IsCombatantEliminated(ulong clientId)
        {
            var c = GetCombatant(clientId);
            return c != null && c.isEliminated;
        }

        public void OnCarDestroyed(ulong victimId, ulong attackerId)
        {
            if (!IsArenaActive || IsMatchFinished) return;

            var victim = combatants.Find(c => c.clientId == victimId);
            if (victim != null && !victim.isEliminated)
            {
                victim.livesLeft--;
                OnCombatantLivesChanged?.Invoke(victimId, victim.livesLeft);
                Debug.Log($"[BattleArenaManager] 💥 {victim.racerName} mất 1 mạng! Còn lại: {victim.livesLeft} mạng.");

                if (victim.livesLeft <= 0)
                {
                    victim.isEliminated = true;
                    OnCombatantEliminated?.Invoke(victimId, victim.racerName);
                    Debug.Log($"[BattleArenaManager] ☠️ {victim.racerName} ĐÃ BỊ LOẠI KHỎI ĐẤU TRƯỜNG!");
                }
            }

            if (attackerId != ulong.MaxValue && attackerId != victimId)
            {
                var attacker = combatants.Find(c => c.clientId == attackerId);
                if (attacker != null)
                {
                    attacker.kills++;
                    Debug.Log($"[BattleArenaManager] 🎯 {attacker.racerName} ghi 1 điểm hạ gục (+1 Kill)! Tổng: {attacker.kills}");
                }
            }

            // Nếu tất cả người chơi thật (không tính AI) đều đã bị loại trong trận đánh đơn với Bot -> kết thúc ngay tránh kẹt chờ
            bool anyHumanAlive = false;
            foreach (var c in combatants)
            {
                if (c.clientId < 100UL && !c.isEliminated)
                {
                    anyHumanAlive = true;
                    break;
                }
            }

            // Kiểm tra xem chỉ còn 1 người sống sót không
            int aliveCount = 0;
            ArenaCombatant lastSurvivor = null;
            foreach (var c in combatants)
            {
                if (!c.isEliminated)
                {
                    aliveCount++;
                    lastSurvivor = c;
                }
            }

            if ((aliveCount <= 1 && lastSurvivor != null) || !anyHumanAlive)
            {
                FinishArenaMatch(lastSurvivor);
            }
        }

        private void FinishArenaMatch(ArenaCombatant survivor = null)
        {
            IsMatchFinished = true;

            // Sắp xếp kết quả chung cuộc: Sống sót > Số mạng còn lại > Số Kills
            combatants.Sort((a, b) =>
            {
                if (a.isEliminated != b.isEliminated) return a.isEliminated ? 1 : -1;
                int livesCmp = b.livesLeft.CompareTo(a.livesLeft);
                if (livesCmp != 0) return livesCmp;
                return b.kills.CompareTo(a.kills);
            });

            ArenaCombatant winner = survivor ?? (combatants.Count > 0 ? combatants[0] : null);

            Debug.Log($"[BattleArenaManager] 🏆 ĐẤU TRƯỜNG KẾT THÚC! Nhà vô địch sinh tử: {winner?.racerName ?? "Không xác định"}!");

            if (winner != null && winner.isPlayer)
            {
                AudioManager.Instance?.PlayItemFanfare();
                if (ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.AddCoins(1000, "Vô Địch Đấu Trường Sinh Tử");
                    ProgressionManager.Instance.AddXP(600);
                }
            }

            OnArenaVictory?.Invoke(winner);

            var finalEntries = new List<Worlzz.Race.RaceManager.FinalResultEntry>(combatants.Count);
            float elapsed = MATCH_DURATION - TimeRemaining;
            for (int i = 0; i < combatants.Count; i++)
            {
                var c = combatants[i];
                finalEntries.Add(new Worlzz.Race.RaceManager.FinalResultEntry
                {
                    ClientId = c.clientId,
                    FinalRank = i + 1,
                    Kills = c.kills,
                    FinishTime = elapsed,
                    IsFinished = !c.isEliminated
                });
            }

            if (Worlzz.Race.RaceManager.Instance != null)
            {
                Worlzz.Race.RaceManager.Instance.ShowExternalMatchResults(finalEntries);
            }
            else if (Worlzz.UI.PostRaceUI.Instance != null)
            {
                Worlzz.UI.PostRaceUI.Instance.ShowResultsOffline(finalEntries);
            }
        }

        public void StopArena()
        {
            IsArenaActive = false;
            IsMatchFinished = false;
            combatants.Clear();
        }
    }
}

