# GAME ROADMAP — WORLZZ RACING 2D

Kế hoạch triển khai và tiến độ thực tế theo các giai đoạn hoàn thiện game đua xe 2D Top-Down.

---

## TIẾN ĐỘ THỰC HIỆN THEO HẠNG MỤC

### [P0] KHẮC PHỤC LỖI CỐT LÕI & VÒNG LẶP GAMEPLAY
- [x] **P0.1: Khảo sát & Đánh giá toàn diện mã nguồn**
  - Hoàn thành khảo sát kiến trúc, scene, prefab, vật lý, netcode và tạo `GAME_AUDIT.md`.
- [x] **P0.2: Xây dựng In-Game Pause Menu hoàn chỉnh**
  - Bắt phím `Escape` / `P` trong `PlayerHUDController.cs`.
  - Hiển thị menu tạm dừng với 4 nút chức năng: Tiếp tục (Resume), Đua lại (Restart), Cài đặt (Settings), Menu chính (Main Menu).
  - Quản lý `Time.timeScale`: Dừng thời gian khi chơi đơn (`Time.timeScale = 0f`), giữ đồng bộ khi chơi mạng.
  - Tích hợp khóa input xe trong `CarInputHandler.cs` khi đang mở menu tạm dừng.
  - Bảo đảm `Time.timeScale = 1.0f` khi tiếp tục, chơi lại, thoát ra menu chính hoặc khi GameObject bị hủy (`OnDestroy`).
- [x] **P0.3: Hoàn thiện luồng Đua lại (Restart Race)**
  - Tích hợp `RestartRace()` trong `PlayerHUDController.cs`: Reset timeScale về 1.0f, tải lại chặng đua hiện tại sạch sẽ.

---

### [P1] VẬT LÝ VA CHẠM & TÍNH TOÀN VẸN ĐƯỜNG ĐUA
- [x] **P1.1: Tạo PhysicsMaterial2D chuẩn cho xe và chướng ngại vật**
  - Tạo asset `Assets/Settings/Car_PhysicsMaterial2D.physicsMaterial2D` (Friction = 0.05, Bounciness = 0.20).
  - Bổ sung gán động vật liệu ma sát thấp trong `EnsureComponents()` của `TopDownCarController.cs` để toàn bộ xe không bị dính tường khi cọ xát góc hẹp.
- [x] **P1.2: Cập nhật & Sửa lỗi assertion trong bộ Test tự động**
  - Sửa assertion trong `AutonomousAutoQA.cs`: Xác thực đúng logic `!raceMgr.CanDrive` khi đang ở trạng thái `MatchState.Waiting` (khóa điều khiển xe trước giờ xuất phát).
  - Bổ sung test kiểm tra cho bản đồ `Track03_GrandPrix.unity` (Kiểm tra Camera, Waypoints, Checkpoints >= 8, Starting Grid và chụp ảnh 1080p).

---

### [P2] GIAO DIỆN & TRẢI NGHIỆM NGƯỜI CHƠI (UI/UX)
- [x] **P2.1: Bổ sung Hướng dẫn điều khiển (Controls Guide Overlay)**
  - Tích hợp bảng phím tắt trực quan bên trong In-Game Pause Menu và Settings:
    - WASD / Phím Mũi Tên: Tăng tốc, Phanh lùi, Đánh lái cua
    - Space / Shift: Phanh tay & Kéo Drift ôm cua gắt
    - E / Ctrl / Chuột Trái: Sử dụng vũ khí (Rocket, Bẫy Dầu, Nitro)
    - M: Đổi góc nhìn Minimap (Bám theo xe / Toàn cảnh)
    - Esc / P: Đóng / Mở Menu tạm dừng
- [x] **P2.2: Tích hợp menu Cài đặt In-Game**
  - Cho phép người chơi điều chỉnh thanh trượt âm lượng (Master, BGM, SFX) trực tiếp bên trong Pause Menu mà không cần thoát trận đấu.

---

### [P3] ĐỐI THỦ AI, ÂM THANH & HIỆU ỨNG (AUDIO/VFX)
- [x] **P3.1: Kiểm tra độ ổn định AI Bots trên cả 3 đường đua**
  - AI ôm cua mượt mà theo tiếp tuyến Waypoints, điều tiết chân ga theo độ gắt của góc cua.
  - 3 tia Raycast2D né chướng ngại vật và xe đối thủ, tự động lùi khi kẹt tường (`unstuck`).
  - Tối ưu hóa bộ nhớ: Triệt tiêu lệnh quét hierarchy liên tục, sử dụng danh sách tĩnh `CarHealthAndCombat.AllCars`.
- [x] **P3.2: Tinh chỉnh âm thanh động cơ & va chạm**
  - Âm thanh động cơ mượt mà theo vòng tua / vận tốc xe.
  - Đảm bảo âm lượng ổn định khi chuyển đổi Pause / Resume.

---

### [P4] KIỂM THỬ TOÀN DIỆN & XUẤT BẢN BUILD WINDOWS
- [x] **P4.1: Thực hiện 10 bài Test thực nghiệm (Self-Testing)**
  - Chạy toàn diện 52/52 Test Cases trong `AutonomousAutoQA.cs` qua Unity Editor batchmode. Kết quả: **100% PASS, 0 Lỗi, 0 Cảnh báo**.
  - Chụp 11 ảnh chất lượng cao 1920x1080 phân tích đồ họa và giao diện.
- [x] **P4.2: Build Standalone Windows x64**
  - Tạo thành công bản build độc lập `Builds/Windows/Worlzz.exe` (Tổng dung lượng ~200MB, file exe 667 KB).
  - Xác minh khởi chạy thực tế bằng kiểm thử tiến trình Windows (`STANDALONE_BUILD_VERIFIED_SUCCESS`, PID=18836).
- [x] **P4.3: Hoàn thiện tài liệu bàn giao**
  - Tạo `GAME_AUDIT.md`, `TEST_REPORT.md`, `BUILD_AND_RUN.md`.

---

### [P5] HỆ THỐNG VẬT PHẨM & CHIẾN ĐẤU PHONG CÁCH MARIO KART
- [x] **P5.1: Khắc phục triệt để lỗi không ăn được Hộp quà (Item Box Pickup Fix)**
  - Thêm `Rigidbody2D` Kinematic (`useFullKinematicContacts = true`) vào `ItemBox.prefab` để Box2D luôn kích hoạt trigger va chạm 100% tin cậy với xe tốc độ cao.
  - Bổ sung cơ chế kích hoạt 2 chiều (Two-way Trigger Redundancy): Cả `ItemBoxSpawner` lẫn `CarWeaponController` đều có `OnTriggerEnter2D` và `OnTriggerStay2D` để bảo đảm xe không bao giờ bị lướt xuyên qua hộp quà mà không nhận item.
  - Thêm hiệu ứng vỡ hộp, nhấp nhô lơ lửng bồng bềnh và hoạt ảnh nảy hồi sinh (Pop-in scale) sau 5 giây.
- [x] **P5.2: Vòng quay Roulette vật phẩm phong cách Mario Kart (Item Roulette HUD)**
  - Tích hợp cơ chế quay Roulette sống động kéo dài ~1.3 giây với âm thanh gõ tíc tắc cơ khí khi ăn hộp quà.
  - Cho phép người chơi nhấn `[SPACE]` để dừng sớm vòng quay (Stop Roulette) chốt nhận item ngay lập tức giống hệt Mario Kart nguyên bản.
  - Thuật toán tỉ lệ rơi item thông minh theo thứ hạng cuộc đua (Rubber-banding): Dẫn đầu nhận nhiều bẫy dầu, đội sổ nhận nhiều Tên lửa và Ngôi sao bất tử để lội ngược dòng.
  - Thiết kế ô chứa vật phẩm Neon Cyberpunk nổi bật ở góc phải trên màn hình với hiệu ứng nhấp nháy, âm thanh chiến thắng (Fanfare Chime) và hướng dẫn phím bấm [SPACE].
- [x] **P5.3: Nâng cấp 4 loại vật phẩm chiến thuật phong cách Mario Kart**
  - 🚀 **Tên lửa tầm nhiệt (Homing Rocket - Red Shell)**: Tự động khóa mục tiêu xe đối thủ phía trước, đuổi theo uốn lượn, khi va chạm gây 35 sát thương và làm đối thủ xoay mòng mòng 360 độ (Spin-Out 1.5s).
  - 🛢️ **Vũng dầu trơn (Oil Slick - Banana Peel)**: Thả ngay sau đuôi xe hoặc ném về phía trước nếu đang nhấn giữ [W] / Phím Mũi Tên Lên. Xe nào cán phải lập tức trượt bánh mất lái 360 độ và mất 15 HP.
  - ⚡ **Nitro tăng tốc (Mushroom Boost)**: Cú hích gia tốc cực mạnh (+22f Impulse, 145% tốc độ tối đa trong 2.8s) kèm âm thanh gầm rú turbo và vệt mờ tốc độ.
  - ⭐ **Ngôi sao bất tử (Super Star / Starman Power)**: Xe đổi màu cầu vồng nhấp nháy rực rỡ trong 5.5 giây, tăng tốc +35%, bất tử không mất máu trước mọi cạm bẫy, và đặc biệt bất kỳ xe nào bị húc phải sẽ văng sang một bên và quay cuồng 360 độ!
- [x] **P5.4: Kiểm thử toàn diện & Tái build Windows Standalone**
  - Bộ kiểm thử tự động `AutonomousAutoQA.cs` đạt **57 / 57 Test Cases PASS (100%)**.
  - Đóng gói thành công bản build Windows `Builds/Windows/Worlzz.exe` mới nhất.

---

### [P6] GIAO DIỆN HUD LẤY CẢM HỨNG MARIO KART (MARIO KART INSPIRED ARCADE UI)
- [x] **P6.1: Ô chứa vật phẩm Mario Kart Roulette trung tâm (Top-Center Item Slot)**
  - Đặt ở chính giữa trên cùng màn hình, khung viền kim loại nổi khối 3D arcade với đổ bóng 2 lớp.
  - Vòng quay roulette nhấp nháy viền vàng rực rỡ với âm thanh cơ khí và phím bấm `[SPACE] DỪNG NGAY!`.
  - Hoạt ảnh nảy lò xo (Pop-in bounce scale 1.25x) khi nhận vật phẩm kèm nhãn `[SPACE] SỬ DỤNG` và mô tả chiến thuật.
  - Khi ô trống: Khung kính mờ bán trong suốt với dấu hỏi chấm vàng mờ `[?]`.
- [x] **P6.2: Mũi tên chỉ hướng ôm cua (Turn Guidance Chevron Sign)**
  - Tích hợp ngay dưới ô vật phẩm trung tâm (`y = 118f`), hiển thị tiếp tuyến góc cua phía trước (Đoạn thẳng, Cua trái, Cua gắt Hairpin, Vạch đích).
- [x] **P6.3: Huy hiệu thứ hạng khổng lồ (Giant Mario Kart Position / Rank Badge)**
  - Bố trí ở góc dưới bên trái (`x = 24f`, `y = Screen.height - 140f`) với chữ số 48-60pt cực đại và đổ bóng 3D.
  - Màu sắc chuẩn giải đua: Hạng 1 Vàng kim kèm vương miện (`👑 1ST`), Hạng 2 Bạc (`🥈 2ND`), Hạng 3 Đồng (`🥉 3RD`), Hạng 4-8 Trắng Cyan.
  - Hiệu ứng Punch Scale tự động bung phóng khi người chơi vượt mặt hoặc bị tụt hạng.
- [x] **P6.4: Chân dung tay đua, Đếm vòng (Lap Counter) & Thanh thể lực Mario Kart (Top-Left)**
  - Chân dung tay đua theo xe với cảm xúc động (`Idle`, `Hurt` khi HP <= 30, `Win` khi về đích).
  - Bộ đếm vòng `🏁 VÒNG 1/3` chuyển sang chế độ khẩn cấp `🔥 FINAL LAP! (3/3)` nhấp nháy đỏ vàng rực lửa kèm âm thanh Fanfare khi vào vòng quyết định.
  - Thanh máu / thể lực kiểu Mario Kart: Đổi màu mượt mà Xanh lục -> Vàng -> Đỏ nguy cấp kèm nhấp nháy khói cảnh báo hoặc khiên Neon Cyan `🛡️ BẤT TỬ SHIELD`.
- [x] **P6.5: Đồng hồ tốc độ kỹ thuật số & Thanh Turbo LED phân khúc (Bottom-Right Speedometer)**
  - Chữ số kỹ thuật số 42pt in đậm tính theo KM/H.
  - Thanh LED Turbo 10 vạch phân khúc đổi màu đa sắc từ Cyan đến Đỏ cam ở vận tốc tối đa.
  - Các huy hiệu trạng thái nổi lơ lửng: `⭐ SIÊU SAO BẤT TỬ!`, `⚡ NITRO BOOST 145%!`, `💨 DRIFTING +TURBO!`.
- [x] **P6.6: Hệ thống thông báo & Đèn đếm ngược 3 bóng semaphore (Center Screen Alerts)**
  - Đèn đếm ngược 3 bóng semaphore xuất phát chuẩn Mario Kart: `🔴 3` -> `🟡 2` -> `🟡 1` -> `🟢 GO! GO! GO!`.
  - Cảnh báo đi ngược chiều phong cách Lakitu nổi khối viền vàng đen: `⛔ ĐI NGƯỢC CHIỀU! LẬP TỨC QUAY ĐẦU! ↩️`.
  - Banner chúc mừng vòng đua cuối cùng (Final Lap Banner) và đếm ngược 30 giây khi có xe đầu tiên về đích.
- [x] **P6.7: Tự động dọn dẹp uGUI cũ & Đồng bộ trên cả 3 bản đồ đua**
  - Tự động ẩn các UI Element uGUI cũ để giao diện Mario Kart luôn hiển thị sắc nét, đồng nhất trên `Track01_CityCircuit`, `Track02_Industrial` và `Track03_GrandPrix`.
  - Đạt **57 / 57 Test Cases PASS (100%)** và đóng gói thành công bản build Windows `Builds/Windows/Worlzz.exe`.

---

### [P7] HỆ THỐNG CHƠI MẠNG QUA INTERNET (ONLINE RELAY & MATCHMAKING)
- [x] **P7.1: Kiến trúc Đa Provider kết nối trực tuyến (Online Multi-Provider Architecture)**
  - Xây dựng giao diện chuẩn hoá `IOnlineMultiplayerProvider` cho phép chuyển đổi linh hoạt giữa Direct Internet STUN UPnP và Unity Relay Service (UGS).
  - Tích hợp `OnlineRelayManager` (Singleton, `DontDestroyOnLoad`) điều phối tạo phòng và tham gia qua Internet.
- [x] **P7.2: Nhà cung cấp Direct Internet STUN & UPnP Traversal (`DirectInternetRelayProvider.cs`)**
  - Tự động quét Public IP qua STUN và yêu cầu Router mở cổng UDP 7777 qua chuẩn UPnP IGD.
  - Tự động mã hoá IP:Port thành chuỗi mã phòng 9 ký tự Base32 với mã kiểm tra lỗi CRC checksum (`WZ-XXXX-XXXXX`).
- [x] **P7.3: Nhà cung cấp Unity Relay Service (`UnityRelayProvider.cs`)**
  - Tích hợp chuẩn Join Code 6 ký tự không cần mở cổng Router (vượt mọi tường lửa CGNAT).
  - Cấu hình trực tiếp `UnityTransport.SetHostRelayData` và `UnityTransport.SetClientRelayData`.
- [x] **P7.4: Hỗ trợ kết nối thông minh & 1-Click Clipboard**
  - Nhận diện tự động mã 9 ký tự (STUN) và mã 6 ký tự (Relay).
  - Tự động sao chép mã phòng vào Clipboard khi tạo phòng thành công để dễ dàng gửi cho bạn bè.

---

### [P8] HỆ THỐNG LƯU DỮ LIỆU & TIẾN TRÌNH XE (SAVE & PROGRESSION SYSTEM)
- [x] **P8.1: Lưu trữ dữ liệu an toàn & Mã kiểm tra toàn vẹn (`SaveData.cs`, `ProgressionManager.cs`)**
  - Lưu trữ file JSON chuẩn tại `Application.persistentDataPath/worlzz_save.json` kèm file sao lưu dự phòng `worlzz_save.bak`.
  - Bảo mật bằng mã băm SHA256 Integrity Checksum chống chỉnh sửa gian lận.
  - Quản lý Tiền xu (Coins), Điểm kinh nghiệm (XP), Cấp độ người chơi (Player Level 1 - 50) và thống kê thành tích.
- [x] **P8.2: Mở khóa xe & Nâng cấp 4 chỉ số chuyên sâu (Tuning & Upgrades)**
  - Hệ thống mở khóa 9 mẫu xe pixel art dựa trên Cấp độ yêu cầu và Tiền xu.
  - Nâng cấp 4 hạng mục phụ tùng:
    - 🏎️ **Engine (Top Speed)**: +5% tốc độ tối đa mỗi cấp (tối đa +25%).
    - ⚡ **Turbo (Acceleration)**: +6% gia tốc mỗi cấp (tối đa +30%).
    - 🎯 **Handling (Drift/Steer)**: +5% tốc độ đánh lái và bám cua khi kéo phanh tay.
    - 🛡️ **Armor (Giáp & Máu)**: +10 HP mỗi cấp (100 -> 150 HP) và giảm tối đa 20% sát thương nhận vào.
  - Tích hợp ảnh hưởng thực tế vào `TopDownCarController.cs` và `CarHealthAndCombat.cs`.
- [x] **P8.3: Giao diện Xưởng Nâng Cấp Xe (`GarageUI.cs`)**
  - Bảng Showroom xe xoay 2D trực quan kèm hình ảnh tài xế và trạng thái Khóa/Mở khóa.
  - Hiển thị 4 thanh chỉ số 5 vạch phân đoạn thời gian thực kèm nút Nâng cấp hiển thị chi phí Coins rõ ràng.
- [x] **P8.4: Phân phối phần thưởng sau cuộc đua (`PostRaceUI.cs`)**
  - Tự động trao thưởng Tiền và XP sau mỗi ván đấu: Thưởng thứ hạng (Rank 1: +500 Coins, +300 XP), Thưởng hạ gục (+50 Coins/Kill), Thưởng đua sạch (+120 Coins Clean Race).

---

### [P9] MỞ RỘNG BẢN ĐỒ & CÁC CHẾ ĐỘ CHƠI MỚI (CONTENT DEPTH & GAME MODES)
- [x] **P9.1: Danh mục 10 Bản đồ & 3 Giải Cúp lớn (`TrackDatabase.cs`)**
  - 🍄 **MUSHROOM CUP (Cúp Nấm)**: Mạch Đua Đô Thị (City Circuit), Bờ Biển Hoàng Hôn (Sunset Bay), Cao Tốc Neon Đêm (Neon Expressway).
  - 🌺 **FLOWER CUP (Cúp Hoa)**: Khu Công Nghiệp (Industrial Plant), Hẻm Núi Sa Mạc (Desert Canyon), Sông Băng Bắc Cực (Arctic Glacier).
  - ⭐ **STAR CUP (Cúp Sao)**: Đường Đua F1 (Grand Prix Speedway), Xa Lộ Không Gian (Cyberpunk Highway), Vành Đai Núi Lửa (Volcano Ring).
  - ⚔️ **SPECIAL ARENA**: Đấu Trường Sinh Tử (Battle Colosseum).
- [x] **P9.2: Chế độ Giải Cúp Championship (`ChampionshipManager.cs`)**
  - Chuỗi 3 chặng đua liên tiếp trong từng Cúp.
  - Hệ thống tính điểm chuẩn Mario Kart/F1 (15, 12, 10, 8, 6, 4, 2, 1).
  - Bảng tổng sắp tích lũy qua từng chặng và lễ trao cúp Vàng/Bạc/Đồng chung cuộc kèm phần thưởng cực lớn.
- [x] **P9.3: Chế độ Đua tính giờ Time Trial (`TimeTrialManager.cs`)**
  - Đua solo 1 mình, tắt hoàn toàn AI và vũ khí gây nhiễu.
  - Đồng hồ bấm giờ chính xác từng mili-giây (`00:00.000`).
  - So sánh Delta chênh lệch thời gian Sector Splits (-0.35s Xanh lá / +0.15s Đỏ) tại từng Checkpoint và lưu kỷ lục Best Lap.
- [x] **P9.4: Chế độ Đấu trường Sinh tử Battle Arena (`BattleArenaManager.cs`)**
  - Đấu trường khép kín không vạch đích, đếm ngược 180 giây (3 phút).
  - Mỗi xe có 3 Mạng (Lives / Balloons). Hộp quà hồi sinh liên tục sau 3 giây.
  - Bảng điểm Frags / Kills theo thời gian thực và tôn vinh kẻ sống sót cuối cùng (Last Car Standing).
- [x] **P9.5: Giao diện Chọn chế độ chơi (`GameModeSelectUI.cs`) & Kiểm thử toàn diện**
  - Modal chọn chế độ tích hợp trên Main Menu.
  - Nâng cấp bộ Test tự động lên **82 / 82 Test Cases PASS (100%)**.
  - Đóng gói và xác minh thành công bản build Windows `Builds/Windows/Worlzz.exe`.

---

### [P10] HOÀN THIỆN SẢN PHẨM, TÀI LIỆU, ÂM THANH THẬT & MỞ RỘNG NÂNG CAO
- [x] **P10.1: Dọn sạch bản quyền UI & Đồng bộ giao diện Neo-Arcade**
  - Gỡ bỏ các nhãn thương hiệu bên thứ ba khỏi UI, dữ liệu đường đua, tiêu đề giải Cúp và bảng tạm dừng.
  - Sửa triệt để lỗi ẩn thiếu container cha (`HP_Group`, `Speed_Group`, `Rank_Group`, `InfoPanel`), lỗi rớt dòng thanh điều khiển Lobby và thứ tự hiển thị Modal Settings.
- [x] **P10.2: Âm thanh `.wav` thực tế (`Assets/Resources/Audio/`)**
  - Sinh và tích hợp 15 tệp âm thanh PCM 44.1kHz (`LobbyBGM.wav`, `RaceBGM.wav`, cùng đầy đủ SFX chiến đấu & đếm ngược) nạp trực tiếp từ `Resources/Audio/` với fallback an toàn.
- [x] **P10.3: Hồ sơ Tay đua, Đồng bộ Biệt danh & Bảng Kỷ lục 10 Đường đua**
  - Lưu tùy biến `playerName` trong `SaveData`/`ProgressionManager`, đồng bộ vào `LobbyManager`, `MainMenuUI`, `PostRaceUI`.
  - Tạo giao diện `ProfileAndLeaderboardUI` hiển thị thống kê sự nghiệp, danh hiệu 3 Giải Cúp và bảng Best Lap 10 đường đua.
- [x] **P10.4: Kết nối IP:Port trực tiếp, UGS Relay Guard & Quick Chat Lobby**
  - Hỗ trợ nhập trực tiếp `IP` / `IP:Port` song song mã `WZ-XXXX-XXXXX` trong `RoomCodeManager`, bổ sung conditional hook `WORLZZ_UGS_RELAY` trong `UnityRelayProvider`.
  - Bổ sung thanh Chat nhanh 4 mẫu câu đồng bộ qua NGO `CustomMessagingManager` trong Lobby.
- [x] **P10.5: Thời tiết hạt 2D, Đạo cụ bản đồ, Đấu trường Colosseum & Điều khiển Cảm ứng**
  - Render đầy đủ các hiệu ứng `TrackWeatherType`, cột/đèn cảnh quan theo chủ đề, vòng trung tâm + 4 Boost Pad cho `Battle Colosseum`, và bộ nút cảm ứng ảo (`Auto / AlwaysOn / Off`).
- [x] **P10.6: Cập nhật tài liệu & Mở rộng Bộ kiểm thử QA**
  - Cập nhật đồng bộ `README.md`, `BUILD_AND_RUN.md`, `ProjectSettings` (`Worlzz Studio`) và bổ sung các nhóm test mới trong `AutonomousAutoQA.cs`.
