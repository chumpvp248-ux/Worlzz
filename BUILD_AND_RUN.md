# HƯỚNG DẪN MỞ, CHẠY VÀ BUILD GAME — WORLZZ RACING 2D

Tài liệu hướng dẫn chi tiết cách chạy dự án trong Unity Editor, trải nghiệm các chế độ chơi, phím điều khiển chính xác và quy trình đóng gói bản Windows Standalone.

---

## 1. YÊU CẦU HỆ THỐNG & CÔNG CỤ
- **Hệ điều hành:** Windows 10 / Windows 11 (64-bit).
- **Unity Editor:** Phiên bản `6000.6.7f1` (Unity 6 LTS).
- **Render Pipeline:** Universal Render Pipeline (`URP 17.6.0`).
- **Input Backend:** New Input System (`activeInputHandler: 1`).
- **Phần cứng đề xuất:** CPU 4 nhân trở lên, RAM 8GB, GPU hỗ trợ DirectX 11 / DirectX 12.

---

## 2. CHẠY GAME TRONG UNITY EDITOR

### Bước 1: Mở Project & Đồng bộ Scene
1. Khởi động Unity Hub, chọn **Add project from disk** và trỏ đến thư mục `c:\unity\Project\Worlzz`.
2. Mở bằng Unity Editor **`6000.6.7f1`**.
3. Sau khi biên dịch script xong, `WorlzzAutoSetup` tự đồng bộ cấu hình Scene & Prefab một lần (hoặc chọn menu **`Worlzz -> Auto Setup All Prefabs and Scenes`** để chạy lại bất kỳ lúc nào).

### Bước 2: Khởi động Scene chính
1. Trong cửa sổ **Project**, mở `Assets/Scenes/MainMenu_Scene.unity`.
2. Nhấn **Play** trên thanh công cụ Unity Editor.

### Bước 3: Trải nghiệm các chế độ & tính năng
- **Đua Nhanh (Quick Race):** Thi đấu ngay với 7 AI Bots trên bản đồ đang chọn.
- **Chế Độ Thi Đấu & Giải Cúp (Modes):** Chọn giữa **Quick Race**, **Giải Đấu Cúp** (Cúp Khởi Động / Cúp Thử Thách / Cúp Vô Địch), **Time Trial** (đua tính giờ cùng xe ma Ghost Car), và **Đấu Trường Sinh Tử (Battle Colosseum)**.
- **Xưởng Độ Xe (Garage):** Mở khóa 9 mẫu xe, nâng cấp 4 chỉ số (`Engine`, `Turbo`, `Handling`, `Armor`) và đổi màu đèn gầm (Underglow).
- **Hồ Sơ & Kỷ Lục (`ProfileBtn`):** Tùy chỉnh biệt danh tay đua (đồng bộ vào Multiplayer Lobby & Post-Race), xem thành tích Giải Cúp và bảng Best Lap của 10 đường đua.
- **Tạo Phòng / Nhập Mã Phòng (Multiplayer 8 người):**
  - Tạo phòng phát sóng qua Wi-Fi/LAN và sinh mã `WZ-XXXX-XXXXX`.
  - Tham gia qua Wi-Fi Auto-Discovery, dán mã `WZ-XXXX-XXXXX`, hoặc nhập trực tiếp **`IP:Port`** (ví dụ `192.168.1.5:7777`).
  - Có thanh **Chat nhanh (Quick Chat)** ngay trong Lobby.
- **Điều khiển cảm ứng (Touch UI):** Mở `Cài đặt -> Điều khiển` để chuyển đổi `Tự động / Luôn bật / Tắt`.

---

## 3. BẢNG PHÍM ĐIỀU KHIỂN CHÍNH XÁC

| Hành động | Bàn phím chính | Phím thay thế / Gamepad | Mô tả chức năng |
| :--- | :---: | :---: | :--- |
| **Tăng tốc (Ga)** | `W` | `Mũi tên Lên` / `RT` / `A` | Đạp ga tiến lên; giữ đúng nhịp khi đếm ngược `2 -> 1` để kích hoạt Rocket Start |
| **Phanh / Lùi** | `S` | `Mũi tên Xuống` / `LT` | Giảm tốc hoặc lùi xe |
| **Đánh lái Trái / Phải** | `A` / `D` | `Mũi tên Trái / Phải` / `Left Stick` | Điều khiển hướng lái |
| **Phanh tay & Drift** | `Shift Trái` | `Shift Phải` / `X` / `LB` | Kéo drift tích khí N2O và vào cua gắt |
| **Phun Khí Đôi (Double Jet)** | `W` (nhấp lại) | `Mũi tên Lên` / `F` | Nhấp sau khi nhả Drift để kích hoạt Single/Double Jet |
| **Bung Bình N2O Đỏ** | `E` | `Ctrl` / `N` / `Y` / `RB` | Kích hoạt bình N2O đỏ (kết hợp W-W thành WCW / CWW Boost) |
| **Dừng Roulette & Vũ khí** | `Space` | `Enter` / `B` | Dừng vòng quay vật phẩm hoặc bắn Rocket, thả Oil Slick, bật Shield / EMP / Super Star |
| **Đổi góc Camera** | `C` | — | Chuyển 3 chế độ Camera (Xoay dịu / Bám đuôi / Top-Down cố định) |
| **Bật / Tắt Minimap** | `M` | — | Đổi chế độ hiển thị radar bản đồ |
| **Tạm Dừng (Pause)** | `Escape` | `P` | Mở Menu Tạm dừng & Cài đặt trong trận |

---

## 4. QUY TRÌNH BUILD BẢN WINDOWS STANDALONE

### Cách 1: Build trực tiếp từ Unity Editor (Khuyến nghị)
1. Trên thanh menu Unity Editor, chọn **`Worlzz -> Build Standalone Windows 64-bit`**.
2. Unity đóng gói 4 scene đã bật trong Build Settings (`MainMenu_Scene`, `Track01_CityCircuit`, `Track02_Industrial`, `Track03_GrandPrix`) ra `Builds/Windows/Worlzz.exe`.

### Cách 2: Chạy bằng PowerShell (nếu máy đã kích hoạt license Unity CLI)
```powershell
Start-Process -FilePath "C:\unity\6000.6.7f1\Editor\Unity.exe" -ArgumentList "-batchmode -quit -projectPath . -executeMethod WindowsBuildRunner.BuildStandaloneWindows64 -logFile build_run.log" -Wait
```

---

## 5. CHẠY BỘ KIỂM THỬ TỰ ĐỘNG (AUTONOMOUS AUTO QA)

- **Trong Unity Editor:** Chọn menu **`Worlzz -> Run Full Autonomous QA Test Suite`**.
- Bộ test `AutonomousAutoQA.cs` kiểm tra logic xe, vũ khí, checkpoint, progression, hồ sơ & kỷ lục, quick chat lobby, nhận diện mã phòng `IP:Port`, resource audio `.wav`, môi trường bản đồ và toàn bộ 4 scene.
- Báo cáo và ảnh chụp được lưu tại `.antigravity/artifacts/qa_report.json` và `.antigravity/artifacts/screenshots/`.
