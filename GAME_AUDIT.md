# GAME AUDIT REPORT — WORLZZ RACING 2D

**Dự án:** Worlzz Racing 2D (Top-Down Racing Game)  
**Thời gian khảo sát:** 29/10/2026  
**Môi trường thực tế:** 
- Unity Version: `6000.6.7f1` (Unity 6 LTS, 64-bit)
- Render Pipeline: Universal Render Pipeline (URP 17.6.0, 2D Renderer)
- Target Platform: Windows Standalone x64
- Packages chính:
  - `com.unity.netcode.gameobjects` (local package `file:com.unity.netcode.gameobjects`)
  - `com.unity.inputsystem`: `1.20.1`
  - `com.unity.ugui`: `2.6.0` (kèm TextMesh Pro SDF Fonts)
  - `com.unity.2d.tilemap` & `tilemap.extras`: `9.0.1`
  - `com.unity.modules.physics2d`: `1.0.0`

---

## 1. CẤU TRÚC THƯ MỤC VÀ TÀI NGUYÊN

```
c:\unity\Project\Worlzz\
├── Assets\
│   ├── DefaultNetworkPrefabs.asset (Đăng ký 5 network prefabs)
│   ├── Editor\ (AutomatedScreenshotRunner.cs, AutonomousAutoQA.cs)
│   ├── Fonts\ (arial.ttf, LiberationSans)
│   ├── MiniPixelPack2\ (Sprites xe 8 hướng, đạo cụ, vạch kẻ đường, UI)
│   ├── Prefabs\ (CarPrefab, DestructibleCrate, HomingRocket, ItemBox, OilSlick, KillFeedItem, PostRaceRow)
│   ├── Resources\ (MiniPixelPack2, VFX_Vignette, procedural textures)
│   ├── Scenes\
│   │   ├── MainMenu_Scene.unity (Scene Index 0)
│   │   ├── Track01_CityCircuit.unity (Scene Index 1)
│   │   ├── Track02_Industrial.unity (Scene Index 2)
│   │   └── Track03_GrandPrix.unity (Scene Index 3)
│   ├── Scripts\
│   │   ├── AI\ (CarAIController.cs, TrackWaypoints.cs)
│   │   ├── Audio\ (AudioManager.cs, CarEngineAudio.cs)
│   │   ├── Camera\ (SmoothFollowCamera2D.cs)
│   │   ├── Car\ (CarInputHandler.cs, CarVisuals.cs, TopDownCarController.cs)
│   │   ├── Combat\ (CarWeaponController.cs, HomingRocket.cs, ItemBoxSpawner.cs, ItemData.cs, OilSlick.cs)
│   │   ├── Editor\ (GrandPrixTrackBuilder.cs, WorlzzAutoSetup.cs)
│   │   ├── Environment\ (DestructibleCrate.cs, MovingHazard.cs, OffRoadZone.cs, ToxicChemicalPuddle.cs, TrainCrossingHazard.cs)
│   │   ├── Minimap\ (MinimapController.cs, MinimapMarker.cs)
│   │   ├── Network\ (CarHealthAndCombat.cs, GameNetworkManager.cs, LobbyManager.cs, NetworkCarController.cs, WifiNetworkDiscovery.cs, WifiNetworkHelper.cs)
│   │   ├── Race\ (RaceManager.cs, RaceProgressTracker.cs, TrackCheckpoint.cs)
│   │   ├── SceneManagement\ (GameSceneLoader.cs, TrackSpawnPoints.cs)
│   │   ├── Settings\ (GameSettingsManager.cs)
│   │   ├── SpriteManagement\ (SpriteDatabase.cs)
│   │   ├── UI\ (KillFeedItem.cs, MainMenuUI.cs, PlayerHUDController.cs, PostRaceRowUI.cs, PostRaceUI.cs, SettingsMenuUI.cs)
│   │   └── VFX\ (CarExhaustVFX.cs, CollisionSparksVFX.cs, SpeedLinesVFX.cs, VehicleExplosionVFX.cs, WheelSkidmarks.cs)
│   ├── Settings\ (URP Global Settings)
│   └── Sprites\ (Procedural pixel art textures, chassi, track, VFX)
├── Packages\ (manifest.json, local Netcode package)
└── ProjectSettings\ (EditorBuildSettings, Physics2DSettings, Input, Quality)
```

---

## 2. HIỆN TRẠNG HỆ THỐNG VẬT LÝ VÀ ĐIỀU KHIỂN XE (CAR CONTROLS)

- **Trọng lực (Gravity):** `Gravity2D = (0, 0)` trong `Physics2DSettings.asset`, chuẩn 100% cho góc nhìn Top-Down.
- **Rigidbody2D trên xe:**
  - `mass = 1.0f`
  - `linearDamping = 2.5f`, `angularDamping = 3.5f`
  - `collisionDetectionMode = Continuous` (chống xuyên tường/xuyên xe khi va chạm ở tốc độ cao)
  - `constraints = None` (xoay Z tự do)
- **Điều khiển xe (`TopDownCarController.cs`):**
  - Gia tốc tiến (`accelerationFactor = 38f`), tốc độ tối đa (`maxSpeed = 22f`), gia tốc lùi (`reverseFactor = 18f`), tốc độ lùi tối đa (`maxReverseSpeed = 8f`).
  - Khử trượt ngang (Lateral Friction Cancellation) hoạt động tốt, tạo cảm giác bám đường như lốp cao su (`normalDriftFactor = 0.90f`, `handbrakeDriftFactor = 0.97f`).
  - Bẻ lái độc lập với framerate (tính toán trong `FixedUpdate`, dựa trên `Time.fixedDeltaTime`).
  - Khóa xoay khi đứng yên (`minSpeedToTurn = 0.2f`).
  - Đảo chiều đánh lái khi lùi (`invertSteeringOnReverse = true`).
- **Input (`CarInputHandler.cs`):**
  - Hỗ trợ cả New Input System và Legacy Fallback.
  - Phím mũi tên & WASD cho tăng tốc/lùi/lái, Space/Shift cho phanh tay drift.
  - Khóa điều khiển khi `CanDrive == false` (trong lúc đếm ngược 3-2-1 hoặc khi đã kết thúc cuộc đua).
- **Vấn đề phát hiện cần cải thiện:**
  - `CarPrefab.prefab` và các collider tường chưa gán `PhysicsMaterial2D`. Khi cọ xát với tường ở góc hẹp, ma sát mặc định có thể làm giảm tốc độ đột ngột hoặc gây kẹt nhẹ. Cần tạo `PhysicsMaterial2D` trượt mượt (Friction = 0.05, Bounciness = 0.2).

---

## 3. HIỆN TRẠNG ĐƯỜNG ĐUA VÀ CHECKPOINTS (TRACKS & PROGRESSION)

- **3 Đường đua đầy đủ:**
  1. `Track01_CityCircuit`: Mạch đua đô thị 14 Checkpoints, thùng gỗ phá hủy, khán đài, vạch xuất phát.
  2. `Track02_Industrial`: Mạch đua công nghiệp 16 Checkpoints, đoàn tàu hỏa cắt ngang (`TrainCrossingHazard`), vũng hóa chất trơn trượt (`ToxicChemicalPuddle`), chướng ngại vật di động (`MovingHazard`).
  3. `Track03_GrandPrix`: Đường đua F1 hoàn chỉnh xây dựng từ Mini Pixel Pack 2 với lòng đường rộng 14m, vạch kẻ đường ngắt quãng, gờ curb sọc trắng đỏ, hệ thống Waypoints tim đường khép kín, bãi đỗ xe paddock, khán đài và biển báo mũi tên chỉ hướng góc cua.
- **Hệ thống Checkpoint (`RaceProgressTracker.cs`):**
  - Quản lý thứ tự Checkpoint nghiêm ngặt, chỉ cộng vòng đua khi xe đã đi qua 100% checkpoint trong chặng. Không thể gian lận bằng cách quay đầu qua vạch đích hoặc cắt ngang góc cua.
  - Nhận diện đi ngược chiều (`EvaluateWrongWay`): Dựa trên tích vô hướng giữa hướng mũi xe (`transform.up`) và tiếp tuyến đường đua (`TrackWaypoints`), kết hợp vận tốc thực và bộ đệm thời gian 1.25s để tránh báo sai khi drift.
- **Hồi sinh (Respawn):**
  - Chiếu tọa độ chết về vị trí tim đường gần nhất (`TrackWaypoints.ProjectPointOnTrackLine`).
  - 2 giây nhấp nháy bất tử, miễn nhiễm sát thương va chạm và vũ khí.

---

## 4. HIỆN TRẠNG VÒNG LẶP GAMEPLAY & TRẠNG THÁI (GAME LOOP)

- **Các trạng thái hiện có trong `RaceManager.cs`:**
  - `MatchState.Waiting`: Chờ khởi tạo / người chơi.
  - `MatchState.Countdown`: Đếm ngược 3 - 2 - 1 - GO! (Khóa điều khiển xe).
  - `MatchState.Racing`: Đang diễn ra cuộc đua.
  - `MatchState.FinalCountdown`: 30 giây cho các xe còn lại sau khi người về nhất cán đích.
  - `MatchState.Results`: Kết thúc chặng đua, hiển thị bảng thành tích và podium.
- **Vấn đề lớn được phát hiện (CẦN BỔ SUNG NGAY):**
  - **Chưa có In-Game Pause Menu**: Khi người chơi đang đua và nhấn `Escape` hoặc `P`, game chưa hiển thị menu tạm dừng.
  - Cần tạo Pause Menu với các chức năng:
    - Tiếp tục (Resume)
    - Đua lại (Restart / Replay)
    - Cài đặt (Settings - âm thanh, đồ họa)
    - Trở về Menu chính (Quit to Main Menu)
  - Đảm bảo `Time.timeScale` được khôi phục về `1.0f` khi tiếp tục, chơi lại hoặc thoát ra menu chính.

---

## 5. HIỆN TRẠNG ĐỐI THỦ AI (AI OPPONENTS)

- **`CarAIController.cs`:**
  - Bám theo hệ thống Waypoint mượt mà với cự ly nhìn trước (Lookahead).
  - Điều tiết chân ga thông minh: Giảm tốc khi vào cua gắt, tăng tốc trên đoạn thẳng.
  - 3 tia cảm biến Raycast2D (trái, giữa, phải) để né xe đối thủ, bẫy dầu và vật cản.
  - Tự động lùi thoát kẹt (Unstuck) khi va vào tường.
  - Chạy theo đúng luật vật lý (không teleport, không gian lận checkpoint).
  - Đã tối ưu hóa GC heap bằng danh sách tĩnh `CarHealthAndCombat.AllCars`.

---

## 6. HIỆN TRẠNG GIAO DIỆN (UI/UX) & ÂM THANH (AUDIO/VFX)

- **Main Menu (`MainMenuUI.cs`):** Chơi đơn (Quick Race), Tạo phòng Wi-Fi (Host), Vào phòng (Join Room Scanner), Bật/Tắt Bot AI, Cài đặt, Thoát.
- **HUD (`PlayerHUDController.cs`):** Đồng hồ km/h, thanh đo ga, số vòng (Lap), thứ hạng (1ST - 8TH), ô vũ khí (Rocket, Oil, Nitro), Killfeed, thông báo đếm ngược và cảnh báo ngược chiều.
- **Màn hình tổng kết (`PostRaceUI.cs`):** Bảng xếp hạng 8 xe, số kills, thời gian về đích, nút Rematch, Đổi bản đồ, Rời phòng.
- **Âm thanh (`AudioManager.cs`, `CarEngineAudio.cs`):** Pitch động cơ thay đổi theo vòng tua/vận tốc, SFX va chạm, tên lửa, nitro, nổ xe, BGM chuyển bài linh hoạt.
- **Hiệu ứng đồ họa:** Khói ống xả, vết lốp bánh xe (`WheelSkidmarks`), tia lửa va chạm, Speed lines khi chạy nhanh, Dutch tilt nghiêng camera điện ảnh, Nitro zoom punch.

---

## 7. BẢNG TỔNG HỢP VẤN ĐỀ VÀ NHIỆM VỤ CẦN THỰC THI (ACTION ITEMS)

| Phân loại | Mức độ | Vấn đề / Yêu cầu | Giải pháp thực thi |
| :--- | :---: | :--- | :--- |
| **Gameplay Loop** | **P0** | Thiếu In-Game Pause Menu khi nhấn `Escape`/`P` | Xây dựng Pause Menu hoàn chỉnh trong `PlayerHUDController` hỗ trợ Tiếp tục, Đua lại, Cài đặt, Thoát về Menu. Bảo đảm `Time.timeScale` được reset chuẩn 1.0f. |
| **Physics Material** | **P1** | Chưa có `PhysicsMaterial2D` cho xe và tường | Tạo asset `Car_PhysicsMaterial2D.physicsMaterial2D` (Friction = 0.05, Bounce = 0.20) gán vào `CarPrefab` và các Collider đường đua để va chạm không bị dính tường. |
| **QA Test Suite** | **P1** | Test `CanDriveProperty` trong `AutonomousAutoQA.cs` kiểm tra sai điều kiện ban đầu | Sửa assertion kiểm tra đúng logic: Khi `MatchState.Waiting` thì `CanDrive == false`, và bổ sung test cho Scene `Track03_GrandPrix`. |
| **Gameplay Feedback** | **P2** | Bổ sung bảng hướng dẫn phím tắt trực quan trong Pause Menu & Menu chính | Thêm chỉ dẫn điều khiển (WASD / Mũi tên: Lái xe, Space: Phanh tay/Drift, E/Ctrl: Bắn vũ khí, Esc: Tạm dừng) vào giao diện. |
| **Build Standalone** | **P3** | Tạo bản build Windows Standalone x64 hoàn chỉnh | Sử dụng Unity Editor batchmode build dự án ra thư mục `Builds/Windows/Worlzz.exe` và kiểm tra file thực thi. |
