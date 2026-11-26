# Kịch bản kiểm thử REST API bằng `curl` — EduHub mini

Tài liệu gồm các lệnh `curl` kiểm thử bốn chức năng quản lý `registrations` đã thiết kế ở mục 2.1 (giả định máy chủ chạy tại `http://localhost:5000` và cơ sở dữ liệu vừa được nạp từ `sql/01-schema.sql` + `sql/02-seed.sql`).

> **Lưu ý trên Windows PowerShell:** Trong PowerShell, từ khoá `curl` mặc định là alias của `Invoke-WebRequest`. Nếu chạy trực tiếp trên PowerShell, hãy gõ `curl.exe` thay cho `curl` (hoặc chạy trong Git Bash / Command Prompt).

---

## 1. Xem danh sách đăng ký của một khoá học (`GET`)

- **Mục đích:** Lấy danh sách toàn bộ phiếu đăng ký của khoá học có `courseId = 2` (*Cơ sở dữ liệu PostgreSQL thực chiến*).
- **Mã trạng thái dự kiến:** `200 OK`

### Lệnh `curl` (Bash / Git Bash)
```bash
curl -i http://localhost:5000/api/v1/courses/2/registrations
```

### Lệnh tương đương trên Windows PowerShell
```powershell
curl.exe -i http://localhost:5000/api/v1/courses/2/registrations
```

### Kết quả dự kiến
- Status: `HTTP/1.1 200 OK`
- Body JSON trả về danh sách 3 phiếu đăng ký ban đầu của khoá học số 2 (`id = 2, 5, 6`).

---

## 2. Tạo phiếu đăng ký mới (`POST`)

- **Mục đích:** Đăng ký khoá học `courseId = 2` cho thành viên `memberId = 3` (*Lê Hoàng Nam* — chưa đăng ký khoá 2 trong dữ liệu mẫu).
- **Mã trạng thái dự kiến:**
  - Lần gọi thứ nhất: `201 Created` (tạo mới phiếu `id = 7` với `"status": "pending"`).
  - Gọi lại lần thứ hai cùng lệnh: `409 Conflict` (trả về JSON Problem Details RFC 9457 do trùng đăng ký).

### Lệnh `curl` (Bash / Git Bash)
```bash
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 3}'
```

### Lệnh tương đương trên Windows PowerShell
```powershell
curl.exe -i -X POST http://localhost:5000/api/v1/courses/2/registrations -H "Content-Type: application/json" -d "{\"memberId\": 3}"
```

### Kết quả dự kiến (lần 1 — Thành công)
- Status: `HTTP/1.1 201 Created`
- Header: `Location: /api/v1/courses/2/registrations/7`
- Body: `{"id":7,"memberId":3,"courseId":2,"status":"pending"}`

### Kết quả dự kiến (gọi lặp lại lần 2 — Trùng đăng ký)
- Status: `HTTP/1.1 409 Conflict`
- Header: `Content-Type: application/problem+json`
- Body: Problem Details báo trùng phiếu đăng ký `(memberId = 3, courseId = 2)`.

---

## 3. Xác nhận phiếu đăng ký (`PATCH`)

- **Mục đích:** Xác nhận phiếu đăng ký đang ở trạng thái `pending` (ví dụ phiếu `registrationId = 6` hoặc `7` của khoá học `courseId = 2`) sang trạng thái `confirmed`.
- **Mã trạng thái dự kiến:** `200 OK`

### Lệnh `curl` (Bash / Git Bash)
```bash
curl -i -X PATCH http://localhost:5000/api/v1/courses/2/registrations/6 \
  -H "Content-Type: application/json" \
  -d '{"status": "confirmed"}'
```

### Lệnh tương đương trên Windows PowerShell
```powershell
curl.exe -i -X PATCH http://localhost:5000/api/v1/courses/2/registrations/6 -H "Content-Type: application/json" -d "{\"status\": \"confirmed\"}"
```

### Kết quả dự kiến
- Status: `HTTP/1.1 200 OK`
- Body: `{"id":6,"memberId":2,"courseId":2,"status":"confirmed"}`

---

## 4. Huỷ phiếu đăng ký (`DELETE`)

- **Mục đích:** Huỷ phiếu đăng ký `registrationId = 6` của khoá học `courseId = 2` (cập nhật trạng thái phiếu sang `cancelled`).
- **Mã trạng thái dự kiến:** `200 OK` (nếu gọi lặp lại thêm lần nữa khi phiếu đã bị huỷ sẽ nhận `409 Conflict`).

### Lệnh `curl` (Bash / Git Bash)
```bash
curl -i -X DELETE http://localhost:5000/api/v1/courses/2/registrations/6
```

### Lệnh tương đương trên Windows PowerShell
```powershell
curl.exe -i -X DELETE http://localhost:5000/api/v1/courses/2/registrations/6
```

### Kết quả dự kiến
- Status: `HTTP/1.1 200 OK`
- Body: `{"id":6,"memberId":2,"courseId":2,"status":"cancelled"}`

---

## 5. Các lệnh kiểm thử trường hợp biên (Bổ sung)

### a) Khoá học không tồn tại -> Dự kiến `404 Not Found`
```bash
curl -i http://localhost:5000/api/v1/courses/999/registrations
```

### b) Dữ liệu đầu vào không hợp lệ (`memberId` âm) -> Dự kiến `400 Bad Request`
```bash
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": -1}'
```
