# Phần 2 — Bảo mật

## 2.1 CORS

Policy `Frontend` trong `Program.cs` chỉ cho phép origin `http://localhost:5173`, các phương thức `GET`, `POST`, `PATCH`, header `Content-Type`, và expose header `X-Cache`.

Preflight `OPTIONS` với origin được phép (`http://localhost:5173`):

```http
$ curl -i -X OPTIONS http://localhost:5003/api/v1/courses \
  -H "Origin: http://localhost:5173" \
  -H "Access-Control-Request-Method: GET"

HTTP/1.1 204 No Content
Date: Wed, 09 Dec 2026 09:46:10 GMT
Server: Kestrel
Access-Control-Allow-Headers: Content-Type
Access-Control-Allow-Methods: GET,POST,PATCH
Access-Control-Allow-Origin: http://localhost:5173
```

Preflight `OPTIONS` với origin lạ (`http://evil.example`):

```http
$ curl -i -X OPTIONS http://localhost:5003/api/v1/courses \
  -H "Origin: http://evil.example" \
  -H "Access-Control-Request-Method: GET"

HTTP/1.1 204 No Content
Date: Wed, 09 Dec 2026 09:46:10 GMT
Server: Kestrel
```

**Giải thích:** CORS middleware của ASP.NET Core so khớp header `Origin` của request với danh sách origin đã khai báo trong `WithOrigins("http://localhost:5173")`. Vì `http://evil.example` không nằm trong danh sách cho phép, server không gửi lại header `Access-Control-Allow-Origin`; khi trình duyệt nhận response thiếu header này, trình duyệt sẽ chặn JavaScript ở origin lạ đọc response từ API.

## 2.2 Rate limiting

- **Cấu hình:** Fixed Window policy `"writes"` cho phép tối đa **5 request / 60 giây** (`PermitLimit = 5`, `Window = TimeSpan.FromSeconds(60)`, `QueueLimit = 0`), `RejectionStatusCode = 429`, trả về Problem Details (`application/problem+json`) kèm header `Retry-After`.
- **Áp dụng cho:** hai endpoint ghi dữ liệu `POST /api/v1/courses/{courseId}/registrations` và `PATCH /api/v1/registrations/{id}` (thông qua `.RequireRateLimiting("writes")`).

Response `429 Too Many Requests` khi gửi vượt quá 5 request trong 60 giây:

```http
HTTP/1.1 429 Too Many Requests
Content-Type: application/problem+json
Date: Wed, 09 Dec 2026 09:46:10 GMT
Server: Kestrel
Retry-After: 60
Transfer-Encoding: chunked

{"type":"https://tools.ietf.org/html/rfc6585#section-4","title":"Too Many Requests","status":429,"detail":"Rate limit exceeded. Please retry later.","traceId":"00-920a1e579a7ed9ed27ee8e11472c2510-85a286cab2a2e2db-02"}
```

## 2.3 Secret và HTTPS

- **Lưu connection string:** mật khẩu đã được xoá khỏi `src/EduHub.MiniApi/appsettings.json` và `docker-compose.yml`.
  - Môi trường **Development**: lưu trong `dotnet user-secrets` (nằm ngoài thư mục Git):
    ```bash
    cd src/EduHub.MiniApi
    dotnet user-secrets init
    dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=eduhub_bt03;Username=postgres;Password=postgres"
    ```
  - Môi trường **Production / CI**: truyền qua biến môi trường `ConnectionStrings__Default`.
  - **Docker Compose**: đọc `${POSTGRES_PASSWORD}` từ tệp `.env` (đã nằm trong `.gitignore`), chỉ commit tệp mẫu `.env.example` chứa giá trị giữ chỗ.
- **HTTPS redirection và HSTS:** `app.UseHsts()` và `app.UseHttpsRedirection()` chỉ bật **ngoài môi trường Development** (`if (!app.Environment.IsDevelopment())`), để máy phát triển cục bộ vẫn gọi được `http://localhost:5003` bình thường, còn môi trường triển khai thật tự động chuyển hướng sang HTTPS và gửi header `Strict-Transport-Security`.

## Vì sao truy vấn tham số chống được SQL injection?

Truy vấn tham số (parameterized query, như `WHERE c.id = @courseId` và `cmd.Parameters.AddWithValue("courseId", courseId)` trong `NpgsqlEduHubRepository`) tách biệt hoàn toàn **cấu trúc câu lệnh SQL** với **dữ liệu người dùng nhập vào**. Hệ quản trị CSDL (PostgreSQL) biên dịch và lập kế hoạch thực thi cho câu SQL trước, sau đó mới gán giá trị của tham số vào vị trí giữ chỗ dưới dạng dữ liệu thuần túy chứ không bao giờ phân tích lại cú pháp SQL. Nếu nối chuỗi trực tiếp với một giá trị độc hại như `status = "cancelled'; DROP TABLE registrations; --"` (hoặc `' OR '1'='1`), phần nhập vào sẽ làm thay đổi cấu trúc câu lệnh và thực thi lệnh SQL ngoài ý muốn. Ngược lại, với truy vấn tham số, chuỗi độc hại đó chỉ được xử lý như một giá trị chuỗi bình thường để so sánh hoặc lưu trữ, không thể biến thành lệnh SQL.
