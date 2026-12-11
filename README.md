# WORLZZ RACING 2D

> **Top-Down Multiplayer Car Combat & Racing 2D Game**  
> Game đua xe chiến đấu 2D nhiều người chơi với cơ chế Drift nạp N2O (Single Jet / Double Jet / WCW / CWW Boost / Snap Drift), kho 6 vật phẩm chiến đấu Arcade, 10 bản đồ thời tiết động, Xưởng độ xe Garage, Hồ sơ & Kỷ lục cá nhân, cùng phòng chờ Multiplayer hỗ trợ LAN / Wi-Fi / Internet.

---

## TẢI GAME VỀ CHƠI NGAY (WINDOWS STANDALONE)

Tải trực tiếp bản game đóng gói hoàn chỉnh mới nhất (không cần cài đặt Unity, tải về giải nén chơi luôn):
- **Link tải trực tiếp:** **[Bấm vào đây để tải Worlzz_Windows_v1.0.zip (41.2 MB)](https://github.com/chumpvp248-ux/Worlzz/raw/main/Worlzz_Windows_v1.0.zip)**
- **Hướng dẫn cài đặt & chơi:**
  1. Tải tệp `Worlzz_Windows_v1.0.zip` về máy tính.
  2. Nhấp chuột phải vào tệp → chọn **Extract All... (Giải nén)**.
  3. Mở thư mục vừa giải nén và nhấp đúp **`Worlzz.exe`** để vào game ngay!
  4. Nếu muốn tự đóng gói lại từ mã nguồn trong Unity Editor: chọn **`Worlzz -> Build Standalone Windows 64-bit`** (xuất ra `Builds/Windows/Worlzz.exe`).

---

## TÍNH NĂNG NỔI BẬT

### 1. Hệ thống 10 Đường Đua, 4 Chế Độ & Thời Tiết Động
- **10 bản đồ trên 3 giải Cúp & 1 Đấu trường:**
  - **Giải Cúp Khởi Động (Bronze Cup):** City Circuit, Sunset Bay, Neon Expressway.
  - **Giải Cúp Thử Thách (Silver Cup):** Industrial Plant (tàu hỏa & vũng hóa chất & máy cưa), Desert Canyon, Arctic Glacier.
  - **Giải Cúp Vô Địch (Gold Cup):** Grand Prix Speedway, Cyber Highway, Volcano Ring.
  - **Đấu Trường Sinh Tử:** Battle Colosseum (cổng vòng đấu trường trung tâm & 4 dải boost chiến thuật).
- **Thời tiết hạt & Vật lý bề mặt riêng biệt:** Tuyết rơi Bắc Cực, Bão cát Sa mạc, Mưa Neon, Ma trận Cyber, Tàn lửa Núi lửa, Khói công nghiệp cùng hệ số tốc độ/trượt riêng cho từng mặt đường.
- **4 chế độ chơi hoàn chỉnh:** Quick Race (8 xe), Giải Cúp Championship (3 chặng tính điểm), Đua tính giờ Time Trial (Sector Splits + Xe bóng ma Ghost Car), và Đấu trường Sinh tử Battle Arena (3 mạng sinh tồn).

### 2. Cơ Chế Lái Xe, Drift N2O & Kho Vật Phẩm Chiến Đấu
- **Drift & Chuỗi Phun Khí N2O:** Giữ Drift tích thanh N2O (tối đa 2 bình dự trữ), thực hiện Snap Drift, nhấp tăng ga theo nhịp để kích hoạt Single Jet / Double Jet W-W và tổ hợp siêu tốc WCW / CWW Boost.
- **Xuất phát tên lửa (Rocket Start):** Nhấn giữ ga đúng nhịp đếm ngược `2 -> 1 -> GO!` để tăng vọt ngay vạch xuất phát.
- **6 Vật phẩm chiến thuật (Item Roulette):** Tên lửa tầm nhiệt (Homing Rocket), Bẫy dầu (Oil Slick), Nitro tăng tốc, Ngôi sao bất tử (Super Star), Khiên năng lượng (Shield), và Sóng xung kích EMP (phá tên lửa đang bám & làm chậm đối thủ).
- **An toàn đường đua & Thu thập:** Xu vàng (+1% max speed mỗi xu, tối đa +10%), Thùng gỗ phá hủy được, cảnh báo đi ngược chiều / ra khỏi đường đua và hồi sinh thông minh về tim đường hợp lệ.

### 3. Garage Nâng Cấp, Hồ Sơ & Bảng Kỷ Lục
- **Garage 9 mẫu xe:** Mở khóa bằng Cấp độ & Coins, nâng cấp 4 chỉ số (`Engine`, `Turbo`, `Handling`, `Armor`) tới Cấp 5, tùy biến màu Đèn gầm (Underglow).
- **Hồ sơ Tay đua & Kỷ lục (`ProfileAndLeaderboardUI`):** Đổi biệt danh đồng bộ vào Lobby & Bảng kết quả, xem thống kê sự nghiệp, danh hiệu 3 Giải Cúp và bảng Best Lap của cả 10 đường đua.
- **Lưu dữ liệu an toàn:** Tự động lưu JSON kèm file `.bak` và mã kiểm tra SHA256.

### 4. Multiplayer 8 Người Chơi & Chat Nhanh
- **Kết nối đa phương thức:** Tự tìm phòng qua Wi-Fi/LAN Discovery, nhập mã phòng Base32+CRC (`WZ-XXXX-XXXXX` qua STUN/UPnP), nhập trực tiếp `IP:Port` (LAN / Port Forward / VPN), hoặc mã Unity Relay 6 ký tự khi kích hoạt UGS SDK.
- **Phòng chờ 8 vị trí & Quick Chat:** Đồng bộ xe, trạng thái Ready, bản đồ, AI Bots và thanh tin nhắn nhanh ngay trong Lobby.

### 5. Âm Thanh `.wav` Thực Tế, Camera 3 Chế Độ & Hỗ Trợ Cảm Ứng
- **15 tệp âm thanh `.wav` (`Assets/Resources/Audio/`):** Nhạc nền Lobby Synthwave, nhạc nền Race tốc độ cao với cross-fade, cùng đầy đủ hiệu ứng âm thanh 2D theo khoảng cách.
- **Camera chống chóng mặt (phím `C`):** 3 chế độ (Xoay dịu, Bám hướng xe, Top-Down cố định).
- **Điều khiển cảm ứng (Touch Arcade UI):** Có tùy chọn `Tự động / Luôn bật / Tắt` ngay trong `Cài đặt -> Điều khiển`.

---

## HƯỚNG DẪN ĐIỀU KHIỂN

| Hành động | Bàn phím | Tay cầm (Gamepad) |
|---|---|---|
| **Tăng tốc / Phanh & Lùi** | `W` / `S` hoặc `Mũi tên Lên / Xuống` | `RT` / `LT`, Cần gạt Trái hoặc nút `A` |
| **Đánh lái Trái / Phải** | `A` / `D` hoặc `Mũi tên Trái / Phải` | Cần gạt Trái (Left Stick) |
| **Kéo Drift & Nạp N2O** | `Shift` (Trái / Phải) | Nút `X` hoặc `LB` |
| **Phun Khí Đôi (Double Jet W-W)** | Nhấp `W` / `Mũi tên Lên` / `F` sau khi nhả Drift | Nhấp lại nút ga / `RT` |
| **Bung Bình N2O Đỏ (WCW / CWW)** | `E` / `Ctrl` / `N` | Nút `Y` hoặc `RB` |
| **Dừng Roulette & Dùng Vật phẩm** | `Space` hoặc `Enter` | Nút `B` |
| **Đổi chế độ Camera** | `C` | — |
| **Đổi chế độ Minimap** | `M` | — |
| **Tạm dừng & Cài đặt** | `Escape` hoặc `P` | — |

---

## CÔNG NGHỆ & CẤU TRÚC DỰ ÁN

- **Engine:** Unity `6000.6.7f1` (Unity 6 LTS)
- **Render Pipeline:** Universal Render Pipeline (`URP 17.6.0`)
- **Input System:** Unity Input System (`1.20.1`)
- **Networking:** Unity Netcode for GameObjects (`NGO`) + Unity Transport (`UTP`)
- **UI Framework:** TextMeshPro + Unity uGUI Glass Theme + Arcade HUD

---

## CHẠY GAME TRONG UNITY EDITOR

1. Mở dự án `c:\unity\Project\Worlzz` bằng **Unity `6000.6.7f1`**.
2. Khi mở Editor, `WorlzzAutoSetup` sẽ tự kiểm tra & cập nhật Prefab/Scene (hoặc bạn có thể chạy thủ công từ menu **`Worlzz -> Auto Setup All Prefabs and Scenes`**).
3. Mở **`Assets/Scenes/MainMenu_Scene.unity`** và nhấn **Play**.
4. Xem hướng dẫn chi tiết cách build Windows x64 và chạy bộ QA tự động trong [BUILD_AND_RUN.md](BUILD_AND_RUN.md).
