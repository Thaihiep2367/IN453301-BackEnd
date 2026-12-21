# EduHub.Api — Ch03A (starter)

Khung bài làm chương 3 phần A môn **IN4533 — Lập trình Back End**: Web API bằng **ASP.NET Core (Controller-based) trên .NET 10**, **EF Core 10 + PostgreSQL**. Đề bài: `../de-bai.html`. Em viết code theo các ghi chú `// TODO(ch3a-Tk)`.

Tìm mọi việc cần làm: `grep -rn "TODO(ch3a-" .` (hoặc Ctrl+Shift+F trong VS Code).

## Yêu cầu

- .NET SDK 10.
- PostgreSQL 14 trở lên. Chưa có thì chạy `docker compose up -d` (tạo CSDL `eduhub`, người dùng và mật khẩu `postgres`, cổng 5432).

## Starter đã có gì

`.csproj` với đủ gói NuGet, `appsettings*.json` (chuỗi kết nối, log SQL), `Domain/`, Response DTO, `ICourseRepository`, `DbSeeder`, `ServiceResult`, các interface `I*Service`, `ResultExtensions`, `RequestTimingMiddleware`, khung `AppDbContext`, các controller và service dạng khung (chưa làm được gì), `scripts/smoke.sh`, `docker-compose.yml`. `dotnet build` xanh ngay từ đầu.

## Làm theo thứ tự

| Mã | Việc | Tệp chính |
|---|---|---|
| ch3a-T1 | Dựng `Program.cs`: controller, Problem Details, OpenAPI + Scalar, DbContext, DI, pipeline | `Program.cs` |
| ch3a-T2 | Request DTO có Data Annotations; mapping Entity ↔ DTO | `Dtos/`, `Mapping/` |
| ch3a-T3 | `AppDbContext`, Fluent API, migration `InitialCreate` | `Data/` |
| ch3a-T4 | CRUD khoá học: repository, service, controller | `Data/CourseRepository.cs`, `Services/CourseService.cs`, `Controllers/CoursesController.cs` |
| ch3a-T5 | Thành viên và đăng ký (201, 404, 409) | `Services/MemberService.cs`, `Services/RegistrationService.cs`, `Controllers/` |
| ch3a-T6 | LINQ không N+1, tìm kiếm, phân trang, `[ProducesResponseType]` | `Data/CourseRepository.cs`, `Services/RegistrationService.cs`, `Controllers/` |

Xong mỗi nhiệm vụ thì commit một lần.

## Chạy

```bash
dotnet run                # http://localhost:5080 ; tài liệu Scalar: /scalar/v1
```

Ở Development, `Program.cs` hoàn chỉnh tự áp dụng migration và nạp dữ liệu mẫu; khối đó cần có bảng nên chỉ bật (bỏ chú thích) **sau khi xong T3**. Trước đó vẫn chạy được để thử Scalar và 400 của T2. Dùng CSDL khác: `export ConnectionStrings__Default="Host=...;Database=...;Username=...;Password=..."` (không commit mật khẩu thật).

## Migration (T3)

```bash
dotnet tool restore                           # cài dotnet-ef 10 (một lần)
dotnet dotnet-ef migrations add InitialCreate
dotnet dotnet-ef database update
```

Commit cả thư mục `Migrations/`.

## Tự kiểm tra

API chạy ở Development, cửa sổ khác:

```bash
scripts/smoke.sh          # in PASS/FAIL theo mã nhiệm vụ; không sửa tệp này
```

Chạy trên CSDL trống (để dữ liệu mẫu đúng). Nhóm T4–T6 chỉ xanh khi T1–T3 xong. Ngoài ra: xem log SQL trong cửa sổ `dotnet run` — `GET /api/courses` chỉ được có **một** câu `SELECT`.

## Nộp bài

Kho GitHub công khai `IN4533-Ch03A-<MSSV>`, có thư mục `Migrations/`, không có `bin/`, `obj/` (đã có trong `.gitignore`), không có chuỗi kết nối hoặc mật khẩu thật.
