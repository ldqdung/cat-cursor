# Cat Cursor — Custom Windows Edition (My Melody 3D & Tiếng Việt)

> [Mô tả (Tiếng Việt)](#điểm-mới-trong-bản-tùy-biến-này) · [Description (English)](#whats-new-in-this-custom-edition)

Bản tùy biến cá nhân dành cho **Windows** phát triển từ [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) — thay con trỏ chuột bằng thú cưng 3D chạy theo chuột, nay có thêm **Mô hình 3D My Melody (Direct3D 11)**, **ngôn ngữ Tiếng Việt đầy đủ**, **bảng màu pastel mở rộng**, và **tùy biến màu đồ chơi**.

A personalized **Windows** fork of [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) — your mouse pointer replaced by an animated 3D companion, enhanced with a **real 3D skinned My Melody (Direct3D 11)**, **full Vietnamese localization**, **expanded pastel colour swatches**, and **customizable toy colours**.

![Characters running and talking](docs/demo.gif)

### Tải về / Download

- **[Download for Windows (Custom Edition — My Melody 3D & Tiếng Việt)](https://github.com/ldqdung/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip)** · Windows 10 / 11 
- **[Download for Mac (Original upstream)](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip)** · macOS 14+ *(bản gốc của tác giả `brocketdesign`)*

---

## Tổng quan / Overview

### Điểm mới trong bản tùy biến này

- **Nhân vật My Melody (Direct3D 11):**
  - Render trực tiếp mô hình 3D có xương (31 khớp xương, không dùng thư viện ngoài) với viền nhãn dán (sticker) và bóng đổ mượt mà.
  - Hỗ trợ đủ **17 hành động** (đi, chạy, ngồi, ngủ, cúi người kéo bằng 2 tay, vẫy tay, ngã chóng mặt, chơi đồ chơi…), **5 biểu cảm khuôn mặt**, **3 trạng thái chớp mắt** và **giọng hát riêng (`LA LA!`)**.
  - **6 mẫu màu mũ Sanrio có sẵn** (Hồng pastel, Cam san hô, Đỏ cổ điển, Xanh bạc hà, Xanh dương, Tím oải hương) kèm **3 bảng chọn màu tự do**: **Màu phụ** (mũ & tai), **Màu chính** (lông thân & mặt), **Màu hoa** (cánh hoa trên tai).
- **Ngôn ngữ Tiếng Việt hoàn chỉnh:**
  - Việt hóa 100% giao diện cài đặt, menu khay hệ thống và câu thoại (`Languages/vi.json`).
  - Hỗ trợ font hiển thị chuẩn cho toàn bộ dấu tiếng Việt trong bong bóng thoại trên Windows (`Segoe UI` fallback).
- **Bảng màu pastel mở rộng:**
  - Bổ sung 9 tông màu hồng pastel & vàng kem (`#F295BE` – `#FFFFE0`) xếp gọn 2 hàng cho tất cả bảng chọn màu.
- **Đổi màu cho cả 4 món đồ chơi:**
  - Tùy chỉnh màu sắc cho **Cuộn len**, **Chuột cót**, **Lông vũ**, **Cá bông** (và cả **Cuộn len ném trên màn hình**), đi kèm nút **Mặc định** giúp khôi phục màu gốc chỉ bằng 1 cú nhấp.

### Cách cài đặt & sử dụng trên Windows

1. Tải `Cat-Cursor-Windows.zip` ở link phía trên, nhấp chuột phải chọn **Extract All (Giải nén)**.
2. Mở **`Cat Cursor.exe`**.
   - Nếu Windows SmartScreen hiện cảnh báo màu xanh (vì file `.exe` chưa ký chứng chỉ trả phí), chọn **More info → Run anyway**.
   - *(Lưu ý: nếu Windows 11 đang bật **Smart App Control**, hệ thống có thể chặn mọi file `.exe` chưa ký số.)*
3. Biểu tượng ứng dụng sẽ nằm ở khay hệ thống (góc dưới bên phải gần đồng hồ). Nhấn **`Ctrl + Alt + Shift + C`** ở bất kỳ đâu để bật hoặc tắt nhanh.
4. Để gỡ bỏ: nhấp chuột phải biểu tượng ở khay hệ thống → **Thoát Cat Cursor**, rồi xóa file `Cat Cursor.exe`.

### Tính năng gốc vẫn giữ nguyên

![Every reaction](docs/reactions.png)

- Phản ứng theo mọi thao tác: nhấp chuột, kéo thả, cuộn trang, chỉnh âm lượng, lắc nhẹ (gừ gừ), lắc mạnh (chóng mặt), ngồi chờ khi mở ứng dụng, chơi đồ chơi và ngủ gật khi rảnh.
- Đầy đủ 12 nhân vật gốc (mèo, cáo, thỏ, gấu, cún, ảnh/emoji riêng) + My Melody 3D.

![The built-in characters](docs/characters.png)

![Toys](docs/toys.png)

### Tự build từ mã nguồn

Yêu cầu **.NET SDK** (hỗ trợ biên dịch `.NET Framework 4.8`, không cần cài thêm gói NuGet ngoài):

```powershell
dotnet build windows/CatCursor.csproj -c Release -o windows/out
```

File đầu ra duy nhất nằm tại `windows/out/Cat Cursor.exe`.

---

### What's New in This Custom Edition

- **Real 3D Skinned My Melody (Direct3D 11):**
  - Renders a 31-joint skinned 3D mesh directly via Direct3D 11 with zero external packages, complete with 2× supersampled anti-aliasing, ground shadow, and sticker outline.
  - Supports all **17 actions** (idle, walk, run, sit, sleep, bowing two-handed drag, click taps, dizzy fall, toy play…), **5 facial expressions**, **3 blink frames**, and a custom synthesized voice (`LA LA!`).
  - **6 built-in Sanrio hood presets** (Pink, Coral, Classic Red, Mint, Blue, Lavender) plus **3 free colour pickers**: **Hood colour**, **Fur colour** (body & face), and **Flower colour**.
- **Full Vietnamese Localization (`Languages/vi.json`):**
  - Complete Vietnamese UI, tray menu, and speech bubbles, plus a Windows GDI+ font fallback (`Segoe UI`) for Vietnamese extended Latin characters.
- **Expanded Pastel Colour Swatches:**
  - Adds 9 pastel pink & cream-yellow swatches (`#F295BE`, `#F4A4BF`, `#F8C9E6`, `#FEC3E7`, `#E36AA5`, `#FCFD9E`, `#FFFFCC`, `#FCEF91`, `#FFFFE0`) neatly wrapped in two rows.
- **Customizable Toy Colours:**
  - Recolour all 4 idle toys (**Yarn**, **Wind-up mouse**, **Feather**, **Plush fish**) as well as the throwable desktop yarn ball, with a 1-click **Default** reset button.

### Install on Windows

1. Download `Cat-Cursor-Windows.zip` from the link above, right-click it, and choose **Extract All**.
2. Run **`Cat Cursor.exe`**. Because the binary is unsigned, Windows SmartScreen may prompt you — click **More info → Run anyway**.
3. Press **`Ctrl + Alt + Shift + C`** anywhere to toggle the cursor on or off. Quit from the system tray icon and delete the file to remove it.

### Build from Source

Requires the **.NET SDK** (zero third-party NuGet dependencies):

```powershell
dotnet build windows/CatCursor.csproj -c Release -o windows/out
```
---

## Nguồn gốc & Lưu ý bản quyền / Credits & Disclaimer

- **Dự án gốc & mã nguồn lõi:** [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) (lấy cảm hứng từ ý tưởng "Cat cursor" của [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899)).
- **Miễn trừ trách nhiệm:** Bản fork này là dự án **tùy biến cá nhân, phi thương mại, phục vụ mục đích học tập**. **My Melody** và mọi thiết kế nhân vật liên quan là nhãn hiệu và bản quyền của **Sanrio Co., Ltd.** Mọi quyền thuộc về chủ sở hữu tương ứng.

---

- **Original project & core engine:** [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) (inspired by the "Cat cursor" concept by [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899)).
- **Disclaimer:** This fork is a **non-commercial, personal/educational customization**. **My Melody** and all related character designs are trademarks and copyrights of **Sanrio Co., Ltd.** All rights belong to their respective owners.
