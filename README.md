# 🎖️ CỜ TƯ LỆNH ONLINE (COMMANDER CHESS)

> Hệ thống game Cờ Tư Lệnh trực tuyến theo kiến trúc Client - Server mô phỏng chiến thuật quân sự hiện đại của Việt Nam, hỗ trợ thi đấu Multiplayer Realtime (LAN & Internet HTTPS/WSS), đồng hồ đôi 18p/30p, cầu hòa, nạp Xu tự động qua VietQR SePay, cửa hàng trang phục, tính điểm ELO, hệ thống uy tín và bảng xếp hạng trực tiếp.

---

## 📌 MỤC LỤC
1. [Giới thiệu dự án](#-giới-thiệu-dự-án)
2. [Kiến trúc hệ thống](#-kiến-trúc-hệ-thống)
3. [Các tính năng nổi bật](#-các-tính-năng-nổi-bật)
4. [Luật chơi Cờ Tư Lệnh](#-luật-chơi-cờ-tư-lệnh)
5. [Cấu trúc thư mục](#-cấu-trúc-thư-mục)
6. [Hướng dẫn cài đặt & Khởi chạy](#-hướng-dẫn-cài-đặt--khởi-chạy)
   - [Khởi chạy Server Local (Python Flask)](#1-khởi-chạy-server-local-python-flask)
   - [Khởi chạy bằng Docker Compose (MySQL Local)](#2-khởi-chạy-bằng-docker-compose-mysql-local)
   - [Triển khai Production với AWS RDS MySQL & Caddy HTTPS](#3-triển-khai-production-với-aws-rds-mysql--caddy-https)
   - [Khởi chạy Client (C# WinForms .NET 9)](#4-khởi-chạy-client-c-winforms-net-9)
   - [Chơi hai máy trong mạng LAN (Windows)](#5-chơi-hai-máy-trong-mạng-lan-windows)
7. [Tài liệu API & Socket.IO Events](#-tài-liệu-api--socketio-events)
8. [Cấu hình biến môi trường (.env)](#-cấu-hình-biến-môi-trường-env)

---

## 📖 GIỚI THIỆU DỰ ÁN

**Cờ Tư Lệnh** là môn cờ quân sự trí tuệ do Đại tá Hải quân - nhà văn Nguyễn Quý Hải sáng tạo, mô phỏng các chiến dịch hiệp đồng tác chiến giữa các quân chủng: Lục quân, Hải quân, Không quân và Phòng không.

Dự án số hóa toàn diện trò chơi với mô hình Client - Server (**Server-Authoritative**):
* **Backend (Python 3.12 / Flask / Flask-SocketIO):** Thẩm định toàn bộ luật cờ (`game_engine.py`), quản lý phiên thời gian thực qua Socket.IO, vận hành đồng hồ đôi (18 phút/kỳ thủ & 30 phút/ván), cầu hòa, lưu biên bản nước đi (14 ngày), tính điểm ELO chuẩn FIDE, hệ thống điểm uy tín, nạp Xu tự động qua VietQR/Webhook SePay và cửa hàng trang phục.
* **Frontend (C# .NET 9 Windows Forms):** 19 màn hình WinForms với sảnh chờ chiến thuật 3D (`Hud3D`), bàn cờ vector 11x12 chuẩn quân sự, hiệu ứng hoạt ảnh chiến đấu, âm thanh BGM/SFX, hiển thị vành đai phòng không, cõng/tách cụm quân dàn trận và cấu hình địa chỉ máy chủ động (`ServerConfig`).

---

## 🏗️ KIẾN TRÚC HỆ THỐNG

```
┌─────────────────────────────────────────────────────────────┐
│             C# .NET 9 Client (19 WinForms)                  │
│  - LobbyForm (Hud3D), BoardControl & Animations             │
│  - ServerConfig (LAN / Production https://cotulenhgame...)  │
│  - AuthService, GameApiService (REST) & RealtimeService     │
└─────────────────────────────┬───────────────────────────────┘
                              │ HTTPS / WSS (:443 qua Caddy)
                              │ hoặc HTTP / Socket.IO (:5000 LAN)
┌─────────────────────────────▼───────────────────────────────┐
│         Python Flask + Gunicorn gthread (Port 5000)         │
│  ┌──────────────────────────┬────────────────────────────┐  │
│  │ 23 REST APIs:            │ Realtime Engine (SocketIO):│  │
│  │ - /api/auth/*            │ - quick_match, join_room   │  │
│  │ - /api/profile/avatar*   │ - make_move, deployment    │  │
│  │ - /api/rooms             │ - offer_draw / respond_draw│  │
│  │ - /api/payment/* (SePay) │ - player_timeout (18p)     │  │
│  │ - /api/shop/*            │ - match_timeout (30p)      │  │
│  │ - /api/leaderboard       │ - reconnect (50s) & resync │  │
│  │ - /api/matches/*         │ - payment_success, chat    │  │
│  └──────────────────────────┴────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────┐  │
│  │ Game Engine Validator (game_engine.py)                │  │
│  └───────────────────────────────────────────────────────┘  │
└──────────────┬──────────────────────────────┬───────────────┘
               │ SQLAlchemy ORM / PyMySQL     │ SMTP (:587 STARTTLS)
               │ (TLS 1.2+ VERIFY_IDENTITY)   │ & SePay Webhook
┌──────────────▼──────────────────────────────▼───────────────┐
│   Database (MySQL 8.4 / AWS RDS / SQLite Fallback)          │
│   6 bảng (8 Alembic migrations, head: add44f7adc3c):        │
│   - users, rooms, matches (moves_json), password_resets     │
│   - payment_orders, sepay_transactions                      │
└─────────────────────────────────────────────────────────────┘
```

---

## ⚡ CÁC TÍNH NĂNG NỔI BẬT

### 1. Tài khoản, Hồ sơ & Bảo mật
* **Đăng ký / Đăng nhập / Đổi mật khẩu:** Mã hóa mật khẩu bằng Bcrypt, quản lý phiên bằng JWT Bearer (hạn mặc định 7 ngày), hỗ trợ đổi mật khẩu trực tuyến (`POST /api/auth/change-password`).
* **Quên mật khẩu qua OTP:** Gửi mã xác thực 6 số qua Gmail SMTP (`smtp.gmail.com:587` STARTTLS), tự hết hạn sau 5 phút và khóa sau 5 lần thử sai.
* **Ảnh đại diện đồng bộ Server:** Hỗ trợ chọn ảnh mẫu (`AvatarPickerForm`) hoặc tải lên và cắt ảnh cá nhân (`AvatarCropForm`) đồng bộ tới đối thủ trong phòng và trận đấu.
* **Ghi nhớ đăng nhập & Cấu hình máy chủ động:** Tự khôi phục phiên qua `remember.json` và chuyển đổi linh hoạt giữa `localhost`, LAN hoặc Production (`https://cotulenhgame.duckdns.org`) không cần build lại.

### 2. Sảnh chờ, Ghép trận & Hệ thống Uy tín
* **Ghép nhanh (Quick Match) & Tạo phòng:** Ghép cặp tự động theo hàng đợi hoặc tạo phòng với mã 6 ký tự và mức cược Xu tùy chọn.
* **Hệ thống Uy tín (Reputation System):**
  * Khởi đầu **10/10 điểm**. Hoàn thành ván đấu bình thường được cộng +1 (tối đa 10) và xóa chuỗi vi phạm.
  * Thoát trận giữa chừng hoặc đứt mạng quá 50 giây: trừ điểm uy tín lũy tiến theo chuỗi vi phạm (`-2 → -3 → -4` điểm).
  * Khi uy tín về **0**: khóa thi đấu **7 ngày**, hết hạn phạt tự khôi phục về 6 điểm.
  * **Duyệt người chơi uy tín thấp:** Người chơi có uy tín dưới 6 khi xin vào phòng cần chủ phòng chấp thuận trong 20 giây (bị từ chối phải chờ 60 giây).
  * **Đền bù ELO:** Đối thủ bỏ trận → người ở lại nhận 1/2 ELO thắng; người bỏ trận bị trừ đủ 100% ELO thua.

### 3. Thi đấu Realtime & Luyện tập Offline
* **Server-Authoritative:** Mọi nước đi, cõng/tách cụm quân dàn trận (`end_deployment`, `undo_deployment`) đều do `game_engine.py` thẩm định trước khi phát sóng kèm chỉ số phiên bản `revision`.
* **Đồng hồ đôi & Cầu hòa:** Quỹ thời gian **18 phút mỗi kỳ thủ** (`PLAYER_TIME_SECONDS = 1080s`) và giới hạn **tổng ván 30 phút** (`MATCH_SECONDS = 1800s`), hỗ trợ xin hòa / phản hồi cầu hòa (`offer_draw`, `respond_draw`).
* **Giữ chỗ rớt mạng (50s) & Resync:** Tự động kết nối lại, khôi phục toàn bộ thế cờ, đồng hồ và lượt đi trong vòng 50 giây.
* **Chế độ Offline:** Hỗ trợ đấu với Bot hoặc tự điều khiển hai bên để luyện tập.

### 4. Kinh tế, Nạp Xu SePay, Cửa hàng & Xếp hạng
* **Nạp Xu tự động qua SePay (VietQR + Webhook):** Tạo đơn nạp sinh mã VietQR (`POST /api/payment/create`, hết hạn sau 15 phút), nhận biến động giao dịch qua webhook có xác thực `Authorization: Apikey`, chống cộng trùng bằng `sepay_id`, cộng Xu tự động kèm sự kiện `payment_success` và xem lịch sử nạp (`GET /api/payment/history`).
* **Cửa hàng Quân trang (`ShopForm`):** 3 loại hòm tiếp tế (Lootbox), tích lũy Token khi trúng trùng, đổi và trang bị 4 bộ trang phục quân cờ hiển thị đồng bộ cho cả hai phe.
* **Bảng xếp hạng ELO & Biên bản trận đấu:** Tính ELO chuẩn FIDE (`K = 32`), phân 4 cấp Quân hàm (`RankSystem`), cập nhật Top 50 trực tiếp qua `leaderboard_updated`, lưu biên bản nước đi (`moves_json`) trong **14 ngày** để xem lại trong `HistoryForm`.

---

## 🎮 LUẬT CHƠI CỜ TƯ LỆNH

Bàn cờ có kích thước **11 đường dọc × 12 đường ngang** (38 quân: 19 Đỏ, 19 Xanh), chia đôi bởi **Sông sâu** (hàng 5–6) với 2 **Ngầm cạn** (cột 5 và cột 7). Hai cột trái (cột 0–1) là **Vùng Biển**, cột 2 là **Duyên hải**.

### 11 Quân chủng & Đặc tính:
1. **Tư Lệnh (★):** Đi dọc/ngang không giới hạn, ăn quân trong phạm vi 1 nấc. Diệt Tư Lệnh đối phương là thắng ngay.
2. **Sở Chỉ Huy (H):** Đứng cố định tại hậu phương (hoặc di chuyển khi được cõng/ghép theo luật), bảo vệ và hỗ trợ chỉ huy.
3. **Bộ Binh (B):** Đi và ăn 1 nấc 4 hướng. Đứng ở bờ (X=2) bắn được quân biển (X=1).
4. **Dân Quân Tóc Dài (D):** Đi và ăn 1 nấc 8 hướng (kể cả chéo).
5. **Công Binh (C):** Đi và ăn 1 nấc. **Có thể vượt sông ở bất kỳ vị trí nào** (các quân bộ khác chỉ vượt sông tại ngầm cạn X=5, X=7).
6. **Xe Tăng (T):** Đi và ăn thẳng 1–2 nấc. Cõng được Bộ binh, Dân quân hoặc Tư lệnh. Đứng trên bờ bắn được quân trên biển.
7. **Pháo Binh (P):** Tầm bắn 1–3 nấc theo 8 hướng, **bắn vượt qua 1 quân cản**.
8. **Cao Xạ (F):** Đi và ăn thẳng 1 nấc. Tạo vành đai phòng không bán kính 1 nấc khống chế Không quân địch.
9. **Tên Lửa (L):** Tầm bắn 2 nấc dọc/ngang, 1 nấc chéo; vành đai phòng không bán kính 2 nấc.
10. **Không Quân (K):** Bay thẳng/chéo 1–4 nấc vượt mọi vật cản; có chế độ ăn thế chỗ hoặc oanh tạc rồi quay về. Chịu ảnh hưởng vành đai phòng không (trừ khi đã phong Anh Hùng).
11. **Tàu Chiến (W):** Hoạt động trên biển và sông sâu; cõng được Xe tăng, Không quân, Bộ binh; bắn pháo hạm vào đất liền (1–3 nấc) và có phòng không bán kính 1.

### Quân Anh Hùng:
* Quân chiếu/tiêu diệt Tư Lệnh hoặc đạt điều kiện thăng cấp được phong **Quân Anh Hùng** (viền vàng): tăng sức mạnh di chuyển/tác chiến và Không quân Anh Hùng miễn nhiễm vành đai phòng không.

---

## 📂 CẤU TRÚC THƯ MỤC

```
C-t-l-nh-/
├── CoTuLenh.Client/                  # Source code Client (C# .NET 9 WinForms)
│   ├── ClientAPP/                    # 19 WinForms Forms + BaseForm + Services
│   │   ├── LoginForm.cs, RegisterForm.cs, ForgotPasswordForm.cs
│   │   ├── LobbyForm.cs, Hud3D.cs, RoomListForm.cs, RoomCard.cs, RoomForm.cs
│   │   ├── GamePlayForm.cs, BoardControl.cs, BoardControl.Animations.cs, MatchResultForm.cs
│   │   ├── ProfileForm.cs, AvatarPickerForm.cs, AvatarCropForm.cs
│   │   ├── HistoryForm.cs, LeaderboardForm.cs, ReputationForm.cs, SettingsForm.cs
│   │   ├── DepositForm.cs, ShopForm.cs, LootboxOpeningForm.cs, RankUpForm.cs
│   │   ├── ServerConfig.cs, SessionService.cs, AppSettings.cs, BgmService.cs, SfxService.cs
│   │   ├── AuthService.cs, GameApiService.cs, RealtimeService.cs, AvatarService.cs
│   │   └── ClientAPP.csproj
│   └── LanSmoke/                     # Công cụ kiểm thử tích hợp hai Client thật qua LAN
│
├── cotulenh_server/                  # Source code Server (Python 3.12 Flask)
│   ├── main.py                       # REST APIs, Socket.IO handlers, SePay & timers
│   ├── pwdrs_routes.py               # Blueprint gửi OTP, đặt lại & đổi mật khẩu
│   ├── game_engine.py                # Bộ máy thẩm định luật Cờ Tư Lệnh 11x12
│   ├── models.py                     # 6 SQLAlchemy Models (User, Room, Match, PasswordReset, PaymentOrder, SepayTransaction)
│   ├── mail_service.py               # Dịch vụ gửi OTP qua Gmail SMTP STARTTLS
│   ├── Caddyfile                     # Reverse proxy HTTPS/WSS (Let's Encrypt) cho Production
│   ├── Dockerfile                    # python:3.12-slim + AWS RDS CA + auto migrate + Gunicorn
│   ├── docker-compose.yml            # Local/LAN: Flask Server + MySQL 8.4 nội bộ
│   ├── docker-compose.rds.yml        # Production: Flask Server kết nối AWS RDS MySQL
│   ├── .env.example                  # Mẫu biến môi trường (Local / MySQL / RDS / SePay)
│   ├── migrations/                   # 8 Alembic migrations (head: add44f7adc3c)
│   └── testcase/                     # 23 tệp kiểm thử tự động & kịch bản Socket.IO
│
├── Start-LanServer.ps1               # Script khởi chạy Server LAN nhanh trên Windows
├── Start-LanClient.ps1               # Script khởi chạy Client kết nối LAN/Cloud
├── Rule.pdf                          # Tài liệu luật chơi Cờ Tư Lệnh
└── README.md                         # Tài liệu hướng dẫn dự án
```

---

## 🚀 HƯỚNG DẪN CÀI ĐẶT & KHỞI CHẠY

### 1. Khởi chạy Server Local (Python Flask)

#### Yêu cầu:
* Python 3.12 trở lên.

#### Các bước thực hiện:
```bash
# 1. Di chuyển vào thư mục server
cd cotulenh_server

# 2. Tạo và kích hoạt môi trường ảo
python -m venv .venv
# Windows:
.venv\Scripts\activate
# Linux/macOS:
source .venv/bin/activate

# 3. Cài đặt các gói phụ thuộc
pip install -r requirements.txt

# 4. Tạo file cấu hình môi trường (mặc định chạy sẵn SQLite local)
cp .env.example .env

# 5. BẮT BUỘC: Nâng cấp CSDL lên migration mới nhất (add44f7adc3c)
flask --app main db upgrade

# 6. Khởi chạy Server
python main.py
```
> Server lắng nghe tại `http://0.0.0.0:5000` (kiểm tra tại `/health` và `/db-health`).

---

### 2. Khởi chạy bằng Docker Compose (MySQL Local)

Dành cho phát triển & kiểm thử cục bộ gồm cả Web Server và MySQL 8.4 nội bộ:

```bash
cd cotulenh_server
docker compose up --build -d
```
> Container tự động chạy `flask --app main db upgrade`, đóng phòng treo (`close-orphaned-rooms`) và khởi động Gunicorn trên cổng `5000`, kết nối MySQL `db:3306`.

---

### 3. Triển khai Production với AWS RDS MySQL & Caddy HTTPS

Khi triển khai lên Cloud (EC2 / VPS), hệ thống dùng [`docker-compose.rds.yml`](cotulenh_server/docker-compose.rds.yml) (không bật MySQL nội bộ) kết hợp [`Caddyfile`](cotulenh_server/Caddyfile) cấp chứng chỉ Let's Encrypt HTTPS/WSS (`https://cotulenhgame.duckdns.org`):

1. **Mạng & Bảo mật AWS:**
   * Đặt AWS RDS **MySQL 8.x** trong Private Subnet cùng VPC với EC2 chạy backend.
   * **RDS Security Group:** chỉ mở Inbound TCP `3306` từ Security Group của App Server (không mở `0.0.0.0/0`).
   * **EC2 Security Group:** mở TCP `80`/`443` cho Caddy HTTPS/WSS.
2. **Cấu hình biến môi trường Production (`.env` hoặc `.env.rds`):**
   ```env
   APP_ENV=production
   JWT_SECRET_KEY=<chuoi_ngau_nhien_bao_mat_toi_thieu_32_ky_tu>
   # Dùng bộ biến rời DB_* để mật khẩu có ký tự đặc biệt (@, :, /, ?, #, %) được mã hóa an toàn qua URL.create:
   DB_HOST=<RDS_ENDPOINT>
   DB_PORT=3306
   DB_NAME=cotulenh
   DB_USER=<DB_USER>
   DB_PASSWORD=<DB_PASSWORD>
   DB_SSL_MODE=VERIFY_IDENTITY
   # LƯU Ý: Chạy Docker KHÔNG đặt DB_SSL_CA để dùng CA tích hợp sẵn (/etc/ssl/certs/aws-rds-global-bundle.pem).
   # Cấu hình thanh toán SePay:
   SEPAY_BANK=VietinBank
   SEPAY_ACCOUNT=<SO_TAI_KHOAN>
   SEPAY_WEBHOOK_KEY=<API_KEY_WEBHOOK_SEPAY>
   ```
   > **Cơ chế `Fail-fast`:** Khi `APP_ENV=production`, server từ chối khởi động nếu thiếu MySQL/RDS, dùng SQLite, `JWT_SECRET_KEY` < 32 ký tự hoặc URL chứa tham số mâu thuẫn TLS (`ssl_disabled`, `ssl_verify_cert`).
3. **Khởi chạy Production Compose:**
   ```bash
   cd cotulenh_server
   docker compose -f docker-compose.rds.yml up --build -d
   # Hoặc dùng file cấu hình riêng:
   docker compose --env-file .env.rds -f docker-compose.rds.yml up --build -d
   ```

---

### 4. Khởi chạy Client (C# WinForms .NET 9)

#### Yêu cầu:
* [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) hoặc Visual Studio 2022 (v17.12+).

#### Các bước thực hiện:
```bash
cd CoTuLenh.Client/ClientAPP
dotnet restore
dotnet build
dotnet run
```
> Tại màn hình Đăng nhập (`LoginForm`), có thể nhập trực tiếp địa chỉ máy chủ Production `https://cotulenhgame.duckdns.org` hoặc máy chủ LAN `http://<LAN_IP>:5000`.

---

### 5. Chơi hai máy trong mạng LAN (Windows)

Hai máy dùng chung Wi-Fi/LAN và **một server**. Trên máy chủ, mở PowerShell tại thư mục gốc dự án:

```powershell
.\Start-LanServer.ps1
```

Lấy IPv4 máy chủ qua `ipconfig` (ví dụ `192.168.1.85`) và kiểm tra `http://192.168.1.85:5000/health` trả về `{"status":"ok"}`. Nếu bị chặn, cho phép Python/TCP 5000 qua Windows Firewall trên mạng Private.

Trên cả hai máy, nhập `http://192.168.1.85:5000` tại màn hình Đăng nhập hoặc chạy:

```powershell
.\Start-LanClient.ps1 -ServerUrl http://192.168.1.85:5000
```

Đóng gói gửi sang máy khác (máy nhận cần .NET 9 Desktop Runtime):
```powershell
dotnet publish CoTuLenh.Client/ClientAPP/ClientAPP.csproj -c Release
```

Chạy kiểm thử tích hợp tự động:
```powershell
.\cotulenh_server\.venv\Scripts\python.exe -m unittest discover -s cotulenh_server/testcase -p test_lan_smoke.py -v
dotnet restore CoTuLenh.Client/LanSmoke/LanSmoke.csproj
.\cotulenh_server\.venv\Scripts\python.exe -m unittest discover -s cotulenh_server/testcase -p test_lan_client.py -v
```

---

## 📡 TÀI LIỆU API & SOCKET.IO EVENTS

### 23 HTTP REST APIs:
| Phương thức | Đường dẫn | Xác thực | Mô tả |
| :--- | :--- | :---: | :--- |
| `GET` | `/health` | Công khai | Kiểm tra trạng thái tiến trình Web Server (`200 OK`) |
| `GET` | `/db-health` | Công khai | Kiểm tra kết nối Database (`200 OK` / `503` khi mất kết nối) |
| `POST` | `/api/auth/register` | Công khai | Đăng ký tài khoản mới (`username`, `email`, `password`) |
| `POST` | `/api/auth/login` | Công khai | Đăng nhập (`identifier`, `password`), trả về JWT & hồ sơ |
| `GET` | `/api/auth/me` | JWT Bearer | Đồng bộ hồ sơ: Xu, Token, Skin, Avatar, ELO, Uy tín |
| `POST` | `/api/auth/change-password` | JWT Bearer | Đổi mật khẩu khi đang đăng nhập (xác minh mật khẩu cũ) |
| `POST` | `/api/auth/send-otp` | Công khai | Gửi mã OTP 6 số khôi phục mật khẩu qua Gmail SMTP |
| `POST` | `/api/auth/reset-password` | Công khai | Đặt lại mật khẩu mới bằng mã OTP |
| `POST` | `/api/profile/avatar` | JWT Bearer | Cập nhật ảnh đại diện mẫu (`avatar_id`) |
| `POST` | `/api/profile/avatar/upload` | JWT Bearer | Tải lên ảnh đại diện tùy chỉnh (`multipart/form-data`) |
| `GET` | `/api/avatars/<filename>` | Công khai | Tải tệp ảnh đại diện đã lưu trên máy chủ |
| `GET` | `/api/rooms` | JWT Bearer | Lấy danh sách phòng đang chờ (`waiting`) kèm uy tín chủ phòng |
| `POST` | `/api/rooms` | JWT Bearer | Tạo phòng mới (sinh mã 6 ký tự, kiểm tra trạng thái cấm) |
| `POST` | `/api/payment/create` | JWT Bearer | Tạo đơn nạp Xu (`payment_orders`, hạn 15p) & trả URL VietQR SePay |
| `POST` | `/api/payment/sepay-webhook` | `Authorization: Apikey` | Nhận webhook SePay, chống cộng trùng `sepay_id`, cộng Xu & đẩy `payment_success` |
| `GET` | `/api/payment/history` | JWT Bearer | Lấy lịch sử đơn nạp Xu của tài khoản |
| `POST` | `/api/shop/open-lootbox` | JWT Bearer | Mở hòm tiếp tế (`supply` / `tactical` / `commander`) trên server |
| `POST` | `/api/shop/buy-skin` | JWT Bearer | Đổi trang phục quân cờ bằng Token |
| `POST` | `/api/shop/equip-skin` | JWT Bearer | Trang bị trang phục quân cờ đã sở hữu |
| `GET` | `/api/leaderboard` | Công khai | Lấy Top 50 Bảng Xếp Hạng theo điểm ELO |
| `GET` | `/api/matches/history` | JWT Bearer | Lấy lịch sử các ván đấu gần nhất của người chơi |
| `GET` | `/api/matches/<match_id>/record` | JWT Bearer | Tải biên bản nước đi (`moves_json`, lưu trữ 14 ngày) |
| `POST` | `/api/matches/finish` | JWT Bearer | Ghi nhận kết quả ván đấu, tính ELO & phát `leaderboard_updated` |

### WebSocket (Socket.IO) Events:
* **Kết nối:** `socket.connect(url, auth={"token": "<JWT_TOKEN>"})`
* **Client gửi lên Server:**
  * `quick_match_join` / `quick_match_cancel`: Vào / hủy hàng đợi ghép nhanh.
  * `join_room` / `leave_room`: Vào phòng (hoặc khôi phục ghế giữ chỗ) / rời phòng.
  * `answer_join`: Chủ phòng chấp thuận hoặc từ chối người chơi uy tín thấp (`{"accept": true/false}`).
  * `player_ready`: Báo trạng thái sẵn sàng bắt đầu trận.
  * `make_move`: Gửi nước đi để `game_engine.py` thẩm định (`piece_id`, `from_x`, `from_y`, `to_x`, `to_y`, `capture_mode`, `move_stack`, `carried_ids`).
  * `end_deployment` / `undo_deployment`: Kết thúc hoặc hoàn tác bước tách cụm dàn trận.
  * `offer_draw` / `respond_draw`: Gửi lời xin hòa và phản hồi chấp nhận / từ chối cầu hòa.
  * `chat` / `request_leaderboard`: Gửi tin nhắn phòng (giãn cách 1s) / yêu cầu làm mới Top 50 BXH.
* **Server phát về Client:**
  * `quick_match_queued`, `quick_match_cancelled`, `quick_match_found`: Trạng thái ghép nhanh.
  * `room_joined`, `player_joined`, `player_left`, `room_left`: Trạng thái phòng chờ và đồng bộ snapshot khi reconnect.
  * `join_pending`, `join_request`, `join_request_expired`, `join_request_cancelled`: Luồng duyệt người chơi uy tín thấp.
  * `player_ready`, `game_started`: Bắt đầu ván với 38 quân và đồng hồ 18p/30p.
  * `move_made`, `move_rejected`, `deployment_updated`: Kết quả thẩm định nước đi và dàn trận kèm `revision`.
  * `draw_offered`, `draw_declined`: Trạng thái cầu hòa hai chiều.
  * `opponent_disconnected`, `player_reconnected`, `game_over`: Giữ chỗ 50s, kết thúc ván (`player_timeout`, `match_timeout`, chiếu tướng, đầu hàng, hòa, bỏ trận).
  * `payment_success`: Thông báo nạp Xu SePay thành công kèm mã đơn, số Xu vừa cộng và số dư mới.
  * `chat_message`, `chat_rejected`, `leaderboard_updated`, `error`: Trò chuyện, cập nhật BXH toàn cầu và thông báo lỗi.

---

## ⚙️ CẤU HÌNH BIẾN MÔI TRƯỜNG (.env)

Sao chép từ [`cotulenh_server/.env.example`](cotulenh_server/.env.example) sang `cotulenh_server/.env`:

```env
# 1. Môi trường chạy: development (cho phép SQLite/MySQL local) | production (bắt buộc MySQL/RDS)
APP_ENV=development

# 2. JWT Authentication (bắt buộc >= 32 ký tự ngẫu nhiên khi lên production)
JWT_SECRET_KEY=doi-thanh-chuoi-ngau-nhien-it-nhat-32-ky-tu
JWT_ACCESS_TOKEN_EXPIRES_HOURS=168

# 3. Cơ sở dữ liệu (SQLite local mặc định, hoặc MySQL / AWS RDS qua bộ biến rời DB_*)
DATABASE_URL=sqlite:///cotulenh.db
# DB_HOST=<RDS_ENDPOINT_HOAC_127.0.0.1>
# DB_PORT=3306
# DB_NAME=cotulenh
# DB_USER=<DB_USER>
# DB_PASSWORD=<DB_PASSWORD>
# DB_SSL_MODE=VERIFY_IDENTITY
# (Chỉ đặt DB_SSL_CA=certs/global-bundle.pem khi chạy trực tiếp ngoài Docker; Docker tự dùng CA tích hợp sẵn)

# 4. Connection Pool & Timeout (MySQL / RDS)
DB_CONNECT_TIMEOUT=10
DB_READ_TIMEOUT=30
DB_WRITE_TIMEOUT=30
DB_POOL_SIZE=10
DB_MAX_OVERFLOW=20
DB_POOL_TIMEOUT=10
DB_POOL_RECYCLE=280

# 5. Gmail SMTP gửi OTP
MAIL_USERNAME=your_email@gmail.com
MAIL_APP_PASSWORD=your_16_character_app_password

# 6. Địa chỉ lắng nghe & Thời gian gameplay (giây)
HOST=0.0.0.0
PORT=5000
PLAYER_TIME_SECONDS=1080
MATCH_SECONDS=1800
RECONNECT_TIMEOUT=50
JOIN_REQUEST_TIMEOUT=20

# 7. Thanh toán nạp Xu tự động qua SePay (VietQR & Webhook)
SEPAY_BANK=VietinBank
SEPAY_ACCOUNT=
SEPAY_WEBHOOK_KEY=
```

---

## 👥 ĐÓNG GÓP & BẢN QUYỀN
* **Tác giả luật cờ:** Đại tá Hải quân - Nhà văn Nguyễn Quý Hải.
* **Đội ngũ phát triển:** Nhóm 8 — Đồ án Lập trình Mạng Căn bản (NT106.R14, UIT).
* **Giấy phép:** Phục vụ mục đích học tập, nghiên cứu và phát triển văn hóa trò chơi trí tuệ Việt Nam.
