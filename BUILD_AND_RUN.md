# HƯỚNG DẪN MỞ, CHẠY VÀ BUILD GAME — WORLZZ RACING 2D

Tài liệu hướng dẫn chi tiết cách chạy game trong Unity Editor, cách trải nghiệm gameplay, các phím điều khiển và quy trình xuất bản Windows Standalone.

---

## 1. YÊU CẦU HỆ THỐNG & CÔNG CỤ
- **Hệ điều hành:** Windows 10 / Windows 11 (64-bit).
- **Unity Editor:** Phiên bản `6000.6.7f1` (Unity 6 LTS) hoặc tương thích.
- **Render Pipeline:** Universal Render Pipeline (URP 17.6.0).
- **Phần cứng đề xuất:** CPU 4 nhân trở lên, RAM 8GB, GPU hỗ trợ DirectX 11 / DirectX 12.

---

## 2. CHẠY GAME TRONG UNITY EDITOR

### Bước 1: Mở Project
1. Khởi động Unity Hub, chọn **Add Project from disk** và trỏ đến thư mục `c:\unity\Project\Worlzz`.
2. Chọn phiên bản Editor `6000.6.7f1`.

### Bước 2: Khởi động Scene chính
1. Trong cửa sổ **Project**, mở thư mục `Assets/Scenes/`.
2. Nhấp đúp vào Scene **`MainMenu_Scene.unity`**.
3. Nhấn nút **Play (▶)** trên thanh công cụ Unity Editor.

### Bước 3: Chọn chế độ chơi
- **Chơi Đơn (Quick Race):** Bấm nút **"ĐUA NGAY (QUICK RACE)"** để bắt đầu thi đấu ngay lập tức với 7 xe AI Bots.
- **Đổi Bản Đồ:** Bấm nút **"BẢN ĐỒ"** để chọn giữa 3 đường đua:
  - `Track 01: Grand Prix F1` (Đường đua phong cách giải F1 với Mini Pixel Pack 2)
  - `Track 02: Industrial` (Khu nhà máy công nghiệp với tàu hỏa và vũng hóa chất)
  - `Track 03: City Circuit` (Mạch đua đô thị rực rỡ với chướng ngại vật thùng gỗ)
- **Tạo Phòng Wi-Fi (Host):** Bấm **"TẠO PHÒNG"** để mở phòng đua nhiều người chơi trên mạng LAN / Wi-Fi.
- **Vào Phòng (Join):** Bấm **"TÌM PHÒNG"** để tự động quét các phòng máy chủ đang phát sóng trên cùng mạng Wi-Fi và bấm 1-click tham gia.

---

## 3. BẢNG PHÍM ĐIỀU KHIỂN CHI TIẾT (CONTROLS GUIDE)

| Hành động | Bàn phím chính | Phím thay thế | Mô tả chức năng |
| :--- | :---: | :---: | :--- |
| **Tăng tốc (Ga)** | `W` | `Phím Mũi Tên Lên` | Đạp ga tiến về phía trước |
| **Phanh / Lùi** | `S` | `Phím Mũi Tên Xuống` | Phanh xe khi đang tiến, vào số lùi khi xe đã dừng |
| **Đánh lái Trái** | `A` | `Phím Mũi Tên Trái` | Bẻ góc vô lăng sang trái |
| **Đánh lái Phải** | `D` | `Phím Mũi Tên Phải` | Bẻ góc vô lăng sang phải |
| **Phanh tay & Drift** | `Space` | `Shift Trái` / `Shift Phải` | Khử độ bám để kéo drift ôm cua gắt tốc độ cao |
| **Bắn Vũ Khí** | `E` | `Ctrl Trái` / `Chuột Trái` | Khai hỏa tên lửa Rocket, thả bẫy dầu OilSlick hoặc kích hoạt Nitro |
| **Đổi góc Minimap** | `M` | — | Chuyển đổi giữa góc nhìn bám theo xe và toàn cảnh đường đua |
| **Menu Tạm Dừng** | `Escape` | `P` | Đóng / Mở Menu tạm dừng (Tiếp tục, Đua lại, Cài đặt, Thoát) |

---

## 4. QUY TRÌNH BUILD BẢN WINDOWS STANDALONE

### Cách 1: Build trực tiếp từ Unity Editor
1. Trong Unity Editor, nhìn lên thanh Menu trên cùng.
2. Chọn menu **Worlzz** > **📦 Build Windows Standalone (x64)**.
3. Unity sẽ tự động tập hợp 4 scene theo đúng thứ tự và xuất bản ra thư mục `Builds/Windows/Worlzz.exe`.

### Cách 2: Build từ dòng lệnh PowerShell (Headless / Batchmode)
Mở cửa sổ PowerShell tại thư mục dự án và chạy lệnh:
```powershell
Start-Process -FilePath "C:\unity\6000.6.7f1\Editor\Unity.exe" -ArgumentList "-batchmode -quit -projectPath . -executeMethod WindowsBuildRunner.BuildStandaloneWindows64 -logFile build_run.log" -Wait
```
Sau khi hoàn tất, kiểm tra file log `build_run.log` để xác nhận thông báo:
`[WindowsBuildRunner] ✅ BUILD XUẤT SẮC THÀNH CÔNG!`

---

## 5. CHẠY BẢN BUILD ĐỘC LẬP (STANDALONE EXECUTABLE)

Bản build hoàn chỉnh được đặt tại:
`c:\unity\Project\Worlzz\Builds\Windows\Worlzz.exe`

Để khởi chạy:
1. Mở File Explorer và điều hướng tới thư mục `c:\unity\Project\Worlzz\Builds\Windows\`.
2. Nhấp đúp vào tệp **`Worlzz.exe`** để vào game ngay mà không cần mở Unity Editor.
3. Hoặc chạy từ PowerShell:
```powershell
Start-Process "Builds/Windows/Worlzz.exe"
```

---

## 6. CHẠY BỘ KIỂM THỬ TỰ ĐỘNG (AUTONOMOUS AUTO QA)

Dự án tích hợp sẵn Test Suite 52 Test Cases độc lập. Để kích hoạt:
- **Trong Unity Editor:** Chọn **Worlzz** > **⚡ Run Full Autonomous QA Test Suite**.
- **Qua dòng lệnh:**
```powershell
Start-Process -FilePath "C:\unity\6000.6.7f1\Editor\Unity.exe" -ArgumentList "-batchmode -quit -projectPath . -executeMethod AutonomousAutoQA.RunFullTestSuite -logFile test_run.log" -Wait
```
Báo cáo kết quả và toàn bộ ảnh chụp màn hình 1920x1080 sẽ được lưu tự động tại `.antigravity/artifacts/qa_report.json` và `.antigravity/artifacts/screenshots/`.
