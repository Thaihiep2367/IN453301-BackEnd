# Thiết kế REST API — Hệ thống EduHub mini

Tài liệu đặc tả các RESTful API quản lý tài nguyên **phiếu đăng ký khoá học (`registrations`)** thuộc phiên bản `/api/v1`.

---

## 2.1. Bảng thiết kế bốn chức năng của `registrations`

### Nguyên tắc thiết kế URI
- Chỉ sử dụng **danh từ số nhiều** (`courses`, `registrations`), **tuyệt đối không chứa động từ** trên đường dẫn (không dùng `/confirm` hay `/cancel`).
- Thể hiện quan hệ phân cấp tài nguyên: các phiếu đăng ký thuộc về một khoá học cụ thể thông qua `/api/v1/courses/{courseId}/registrations`.
- Hành động nghiệp vụ được biểu diễn qua **HTTP Method** chuẩn (`GET`, `POST`, `PATCH`, `DELETE`) và dữ liệu JSON trong phần thân (body).

### Bảng tổng hợp Endpoint

| STT | Chức năng | Method | URI | Mã thành công | Các mã lỗi có thể gặp |
|:---:|-----------|:------:|-----|:-------------:|-----------------------|
| 1 | Xem danh sách đăng ký của một khoá học | `GET` | `/api/v1/courses/{courseId}/registrations` | `200 OK` | `400 Bad Request` (`courseId` không hợp lệ hoặc tham số lọc `status` sai)<br>`404 Not Found` (khoá học không tồn tại) |
| 2 | Tạo đăng ký mới cho khoá học | `POST` | `/api/v1/courses/{courseId}/registrations` | `201 Created` | `400 Bad Request` (body thiếu/sai kiểu `memberId`)<br>`404 Not Found` (không tìm thấy `courseId` hoặc `memberId`)<br>`409 Conflict` (thành viên đã đăng ký khoá học này hoặc khoá học đã đủ sĩ số `capacity`) |
| 3 | Xác nhận phiếu đăng ký | `PATCH` | `/api/v1/courses/{courseId}/registrations/{registrationId}` | `200 OK` | `400 Bad Request` (giá trị `status` gửi lên không hợp lệ)<br>`404 Not Found` (không tìm thấy khoá học hoặc phiếu đăng ký)<br>`409 Conflict` (phiếu đã ở trạng thái `cancelled` không thể xác nhận lại, hoặc khoá học đã đầy) |
| 4 | Huỷ phiếu đăng ký | `DELETE` | `/api/v1/courses/{courseId}/registrations/{registrationId}` | `200 OK` | `400 Bad Request` (`courseId` hoặc `registrationId` không hợp lệ)<br>`404 Not Found` (không tìm thấy phiếu đăng ký thuộc khoá học)<br>`409 Conflict` (phiếu đăng ký đã bị huỷ trước đó) |

> **Ghi chú thiết kế về Xác nhận và Huỷ đăng ký:**
> - **Xác nhận đăng ký (`PATCH`)**: Gửi JSON body `{ "status": "confirmed" }` đến `/api/v1/courses/{courseId}/registrations/{registrationId}` để cập nhật một phần trạng thái phiếu mà không cần đưa động từ vào URI.
> - **Huỷ đăng ký (`DELETE`)**: Thực hiện *soft-cancel* — giữ lại bản ghi lịch sử trong bảng `registrations` và chuyển cột `status` sang `'cancelled'` đúng theo quy tắc 3 trạng thái (`pending`, `confirmed`, `cancelled`) của hệ thống, trả về `200 OK` kèm trạng thái mới của phiếu.

---

## 2.2. JSON Request và Response mẫu cho chức năng Tạo đăng ký

### a) HTTP Request mẫu

```http
POST /api/v1/courses/2/registrations HTTP/1.1
Host: localhost:5000
Content-Type: application/json
Accept: application/json

{
  "memberId": 3
}
```

### b) HTTP Response mẫu khi thành công (`201 Created`)

Khi thành viên `memberId = 3` chưa từng đăng ký khoá học `courseId = 2` và khoá học còn chỗ trống, hệ thống tạo phiếu mới với trạng thái mặc định `"pending"`:

```http
HTTP/1.1 201 Created
Content-Type: application/json; charset=utf-8
Location: /api/v1/courses/2/registrations/7

{
  "id": 7,
  "memberId": 3,
  "courseId": 2,
  "status": "pending"
}
```

### c) HTTP Response mẫu khi lỗi trùng đăng ký (`409 Conflict` — RFC 9457 Problem Details)

Khi thành viên `memberId = 3` gửi yêu cầu đăng ký lại khoá học `courseId = 2` (vi phạm ràng buộc `UNIQUE (member_id, course_id)`), API trả về mã `409 Conflict` với `Content-Type: application/problem+json` chuẩn **Problem Details for HTTP APIs (RFC 9457)**:

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json; charset=utf-8

{
  "type": "https://eduhub.dthu.edu.vn/problems/duplicate-registration",
  "title": "Duplicate Registration",
  "status": 409,
  "detail": "Thành viên có memberId = 3 đã tồn tại phiếu đăng ký cho khoá học có courseId = 2.",
  "instance": "/api/v1/courses/2/registrations"
}
```

**Ý nghĩa các trường theo chuẩn RFC 9457:**
- `type`: URI định danh loại lỗi nghiệp vụ (`duplicate-registration`).
- `title`: Tiêu đề ngắn gọn, cố định theo loại lỗi.
- `status`: Mã trạng thái HTTP (`409`), khớp với status line của HTTP response.
- `detail`: Mô tả chi tiết cho lần phát sinh lỗi cụ thể này (nêu rõ `memberId` và `courseId` bị trùng).
- `instance`: Đường dẫn URI của request phát sinh lỗi.

---

## Phụ lục: Payload mẫu cho các chức năng còn lại

### 1. Xem danh sách đăng ký của khoá học (`GET /api/v1/courses/2/registrations`)
- **Response (`200 OK`)**:
```json
[
  {
    "id": 2,
    "memberId": 1,
    "memberName": "Nguyễn Văn An",
    "courseId": 2,
    "status": "confirmed",
    "registeredAt": "2026-11-27T00:00:00Z"
  },
  {
    "id": 5,
    "memberId": 4,
    "memberName": "Phạm Minh Tuấn",
    "courseId": 2,
    "status": "cancelled",
    "registeredAt": "2026-11-27T00:00:00Z"
  },
  {
    "id": 6,
    "memberId": 2,
    "memberName": "Trần Thị Bích Ngọc",
    "courseId": 2,
    "status": "pending",
    "registeredAt": "2026-11-27T00:00:00Z"
  }
]
```

### 2. Xác nhận đăng ký (`PATCH /api/v1/courses/2/registrations/6`)
- **Request body**:
```json
{
  "status": "confirmed"
}
```
- **Response (`200 OK`)**:
```json
{
  "id": 6,
  "memberId": 2,
  "courseId": 2,
  "status": "confirmed"
}
```

### 3. Huỷ đăng ký (`DELETE /api/v1/courses/2/registrations/6`)
- **Response (`200 OK`)**:
```json
{
  "id": 6,
  "memberId": 2,
  "courseId": 2,
  "status": "cancelled"
}
```
