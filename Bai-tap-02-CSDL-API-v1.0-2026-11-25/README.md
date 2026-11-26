# IN4533 — Bài tập 02: EduHub mini (Cơ sở dữ liệu PostgreSQL và REST API)

## Thông tin sinh viên
- **Họ và tên:** Thái Hồng Hiệp
- **MSSV:** `0024416789`
- **Học phần:** Lập trình Back End (`IN4533`) — Học kỳ 1, năm học 2026 – 2027
- **Giảng viên hướng dẫn:** ThS. Nguyễn Tuấn Kiệt

---

## Cấu trúc thư mục

```text
IN4533-BT02-0024416789/
├── sql/
│   ├── 01-schema.sql        # Tạo bảng members, courses, registrations và các ràng buộc
│   ├── 02-seed.sql          # Dữ liệu mẫu (5 thành viên, 4 khoá học, 6 phiếu đăng ký)
│   └── 03-queries.sql       # 3 câu truy vấn JOIN, LEFT JOIN + GROUP BY, lọc chưa đăng ký
├── docs/
│   ├── api.md               # Bảng thiết kế 4 chức năng REST API & mẫu JSON (RFC 9457)
│   ├── requests.md          # Kịch bản kiểm thử bằng lệnh curl và mã trạng thái dự kiến
│   └── images/              # Ảnh chụp màn hình kết nối PostgreSQL và kiểm thử API
├── src/
│   ├── EduHub.Api.csproj    # Dự án ASP.NET Core Minimal API (.NET 10 + Npgsql)
│   ├── Program.cs           # Cài đặt 4 endpoint kết nối PostgreSQL bằng câu lệnh tham số hoá
│   └── appsettings.json     # Cấu hình mẫu (không chứa mật khẩu thật)
├── docker-compose.yml       # Khởi tạo nhanh PostgreSQL 16 qua Docker
├── .env.example             # Mẫu biến môi trường cục bộ
└── README.md                # Hướng dẫn cài đặt và chạy dự án
```

---

## Phần 1. Cài đặt PostgreSQL và khởi tạo Cơ sở dữ liệu

### Cách 1: Chạy PostgreSQL bằng Docker (Khuyên dùng)

1. Tạo tệp `.env` cục bộ từ tệp mẫu `.env.example` và đặt mật khẩu riêng (tệp `.env` đã được loại trừ trong `.gitignore` để không đẩy mật khẩu lên GitHub):
   ```powershell
   Copy-Item .env.example .env
   ```
2. Khởi chạy container PostgreSQL 16 (tự động nạp `01-schema.sql` và `02-seed.sql` trong lần khởi tạo đầu tiên):
   ```powershell
   docker compose up -d
   ```
3. Kết nối vào cơ sở dữ liệu bằng `psql` để kiểm tra:
   ```powershell
   docker exec -it eduhub-postgres psql -U postgres -d eduhub_db
   ```
4. Chạy lại từng tệp SQL từ đầu và kiểm tra 3 câu truy vấn:
   ```powershell
   Get-Content sql/01-schema.sql | docker exec -i eduhub-postgres psql -U postgres -d eduhub_db
   Get-Content sql/02-seed.sql   | docker exec -i eduhub-postgres psql -U postgres -d eduhub_db
   Get-Content sql/03-queries.sql | docker exec -i eduhub-postgres psql -U postgres -d eduhub_db
   ```

### Cách 2: Cài đặt PostgreSQL trực tiếp trên Windows

1. Tải bộ cài PostgreSQL 16+ từ trang chủ `https://www.postgresql.org/download/windows/` và cài đặt kèm công cụ `psql` (SQL Shell) / pgAdmin 4.
2. Tạo cơ sở dữ liệu `eduhub_db` và nạp tuần tự 3 tệp SQL:
   ```powershell
   psql -U postgres -c "CREATE DATABASE eduhub_db;"
   psql -U postgres -d eduhub_db -f sql/01-schema.sql
   psql -U postgres -d eduhub_db -f sql/02-seed.sql
   psql -U postgres -d eduhub_db -f sql/03-queries.sql
   ```

### Ảnh chụp màn hình kết nối PostgreSQL thành công (Mục 1.1)

![Kết nối PostgreSQL thành công](docs/images/01-postgres-connected.png)

---

## Phần 2. Tài liệu thiết kế REST API

- Chi tiết bảng thiết kế 4 chức năng (`GET`, `POST`, `PATCH`, `DELETE`) dùng danh từ số nhiều và mẫu JSON theo chuẩn **Problem Details (RFC 9457)**: xem tại [docs/api.md](docs/api.md).

---

## Phần 3. Chạy ASP.NET Core Minimal API và kiểm thử với `curl`

### 1. Thiết lập chuỗi kết nối an toàn (không lưu mật khẩu thật vào mã nguồn)

Đặt biến môi trường `EDUHUB_CONNECTION_STRING` trong phiên PowerShell hiện tại (thay `<MAT_KHAU_CUA_BAN>` bằng mật khẩu bạn đặt trong `.env` hoặc lúc cài PostgreSQL):

```powershell
$env:EDUHUB_CONNECTION_STRING = "Host=localhost;Port=5432;Database=eduhub_db;Username=postgres;Password=<MAT_KHAU_CUA_BAN>"
```

*(Hoặc tạo tệp `src/appsettings.Development.json` cục bộ — tệp này đã được thêm vào `.gitignore`).*

### 2. Khởi chạy máy chủ Minimal API

```powershell
dotnet run --project src
```

Máy chủ lắng nghe mặc định tại: `http://localhost:5000`.

### 3. Gọi thử các Endpoint bằng `curl`

Mở cửa sổ terminal thứ hai và thực thi các lệnh trong [docs/requests.md](docs/requests.md):

```powershell
# 1. Xem danh sách đăng ký của khoá học số 2 (200 OK)
curl.exe -i http://localhost:5000/api/v1/courses/2/registrations

# 2. Tạo phiếu đăng ký mới cho thành viên số 3 vào khoá học số 2 (201 Created; gọi lần 2 trả 409 Conflict)
curl.exe -i -X POST http://localhost:5000/api/v1/courses/2/registrations -H "Content-Type: application/json" -d "{\"memberId\": 3}"

# 3. Xác nhận phiếu đăng ký số 6 sang trạng thái confirmed (200 OK)
curl.exe -i -X PATCH http://localhost:5000/api/v1/courses/2/registrations/6 -H "Content-Type: application/json" -d "{\"status\": \"confirmed\"}"

# 4. Huỷ phiếu đăng ký số 6 sang trạng thái cancelled (200 OK)
curl.exe -i -X DELETE http://localhost:5000/api/v1/courses/2/registrations/6
```

### Ảnh chụp màn hình kết quả gọi thử API (Mục 3.2)

![Kết quả kiểm thử API bằng curl](docs/images/02-api-curl-test.png)
