# Phần 4 — Kiến trúc

## Sơ đồ lớp đề xuất cho EduHub mini

Tách mã nguồn hiện đang gom trong `src/Program.cs` theo kiến trúc 3 lớp (lớp trên gọi lớp dưới, không phụ thuộc ngược):

```text
Presentation   Program.cs: MapGet/MapPost/MapPatch          nhận request, validate đầu vào, trả HTTP status + JSON
     │
     ▼
Business       RegistrationService                          nghiệp vụ: kiểm tra chỗ trống, chống trùng,
     │                                                      không đổi trạng thái phiếu cancelled
     ▼
Data           RegistrationRepository (Npgsql)              truy vấn SQL có tham số
               KafkaRegistrationEventPublisher              phát sự kiện registration-created
```

| Đoạn code hiện có | Thuộc lớp |
|---|---|
| `api.MapPost(...)`, `Results.Created`, `NotFound(...)`, `Conflict(...)` | Presentation |
| Kiểm tra `COUNT(r.id) >= c.capacity`, chặn đổi phiếu `cancelled` | Business |
| `NpgsqlCommand` + `@courseId`, `CourseExists`, `MemberExists` | Data |
| `Messaging/RegistrationEventPublisher.cs` | Data (Infrastructure trong Clean Architecture) |

Theo Clean Architecture: `Domain` (Entity & luật nghiệp vụ) ← `Application` (Use cases & interface `IRegistrationRepository`, `IRegistrationEventPublisher`) ← `Infrastructure` (Npgsql, Kafka) và `Api` (Endpoint, DI).

## Command và Query (CQRS)

| Endpoint | Loại | Tên |
|---|---|---|
| `GET /api/v1/courses/{courseId}/registrations` | Query | `GetCourseRegistrationsQuery` |
| `GET /api/v1/whoami` | Query | `WhoAmIQuery` |
| `POST /api/v1/courses/{courseId}/registrations` | Command | `RegisterForCourseCommand` |
| `PATCH /api/v1/registrations/{id}` (`confirmed`) | Command | `ConfirmRegistrationCommand` |
| `PATCH /api/v1/registrations/{id}` (`cancelled`) | Command | `CancelRegistrationCommand` |

Command thay đổi trạng thái hệ thống; Query chỉ đọc dữ liệu và trả về DTO tối ưu cho hiển thị.

## Aggregate

**Course** là Aggregate Root; **Registration** là entity con thuộc Aggregate; **Member** là Aggregate độc lập được tham chiếu qua `MemberId`.

Các bất biến (invariants) mà `Course` bảo vệ:
1. Tổng số phiếu chưa huỷ không vượt quá `Capacity`.
2. Mỗi `MemberId` chỉ được đăng ký tối đa một lần cho cùng một khoá học (đồng thời được ràng buộc ở DB bằng `UNIQUE (member_id, course_id)`).
3. Phiếu ở trạng thái `cancelled` không thể chuyển sang trạng thái khác.

Mọi thao tác tạo/huỷ đăng ký đi qua phương thức của `Course` (`Enroll`, `Cancel`) giúp tập trung toàn bộ luật nghiệp vụ tại một điểm duy nhất.
