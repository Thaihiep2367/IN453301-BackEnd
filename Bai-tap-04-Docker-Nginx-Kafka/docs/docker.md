# Phần 1 — Docker

## Lệnh đã dùng

| Việc | Lệnh |
|---|---|
| Tạo tệp bí mật (một lần) | `cp .env.example .env` rồi sửa `DB_PASSWORD` |
| Build image API riêng lẻ | `docker build -t eduhub-bt04-api:1.0 .` |
| Dựng và chạy cả hệ thống | `docker compose up -d --build` |
| Xem trạng thái | `docker compose ps` |
| Xem log | `docker compose logs -f api1` · `docker compose logs -f worker` |
| Vào PostgreSQL | `docker compose exec postgres psql -U eduhub eduhub` |
| Dừng, giữ dữ liệu | `docker compose down` |
| Dừng, xoá cả volume | `docker compose down -v` |

## Dockerfile multi-stage

- Giai đoạn `build` dùng `mcr.microsoft.com/dotnet/sdk:10.0` để `restore` và `publish`.
- Giai đoạn cuối chỉ chép thư mục `publish` sang `mcr.microsoft.com/dotnet/aspnet:10.0`, không chứa SDK hay mã nguồn.
- Chép `.csproj` và chạy `dotnet restore` trước khi chép mã nguồn để tận dụng layer cache của Docker.
- `USER $APP_UID`: chạy tiến trình dưới user không có quyền root.
- `EXPOSE 8080`, không nhúng connection string hay mật khẩu vào image; truyền qua biến môi trường trong `compose.yaml`.
- `.dockerignore` loại `bin/`, `obj/`, `.git/`, `.env` để build context nhẹ và không lộ bí mật.

## compose.yaml

- `api1`, `api2` kết nối PostgreSQL qua `Host=postgres` (tên service trong mạng Docker, không dùng `localhost`).
- `postgres` có `healthcheck` (`pg_isready`); các service phụ thuộc dùng `depends_on` với `condition: service_healthy`.
- Thư mục `sql/` được mount vào `/docker-entrypoint-initdb.d`: tự chạy `01-schema.sql`, `02-seed.sql`, `03-email-log.sql` theo thứ tự khi volume trống.
- Mật khẩu lưu trong `.env` (nằm trong `.gitignore`); repo chỉ chứa `.env.example`.
- Chỉ `nginx` publish cổng ra máy (`8080:80`); PostgreSQL, Kafka và API chỉ giao tiếp trong mạng nội bộ.

## Chứng minh dữ liệu còn sau down/up

```text
$ curl -s -X POST localhost:8080/api/v1/courses/4/registrations -H 'Content-Type: application/json' -d '{"memberId":5}'
{"id":8,"memberId":5,"courseId":4,"status":"pending"}

$ docker compose down          # xoá container và network, giữ nguyên volume pgdata
$ docker compose up -d
$ curl -s localhost:8080/api/v1/courses/4/registrations
[{"id":8,"memberId":5,"memberName":"Huỳnh Quốc Bảo","courseId":4,"status":"pending"}]
```

Dữ liệu vẫn còn vì được lưu trong named volume `pgdata` tách biệt khỏi vòng đời container. Chỉ khi chạy `docker compose down -v` volume mới bị xoá và CSDL được khởi tạo lại từ `sql/`.
