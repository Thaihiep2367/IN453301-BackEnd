# Phần 2 — Web server

## 2.1 Reverse proxy

Nginx đóng vai trò cổng vào duy nhất (`http://localhost:8080`). Khối `location /api/` chuyển tiếp request sang upstream `eduhub_api` kèm các header:

| Header | Ý nghĩa |
|---|---|
| `Host` | Tên miền gốc khách yêu cầu |
| `X-Real-IP` | Địa chỉ IP thực của client |
| `X-Forwarded-For` | Chuỗi IP của client và các proxy trung gian |
| `X-Forwarded-Proto` | Giao thức gốc (`http`/`https`) |

API cấu hình `app.UseForwardedHeaders()` (xoá danh sách mặc định `KnownIPNetworks`/`KnownProxies` do Nginx chạy trong mạng Docker với IP động). Kiểm tra qua `/api/v1/whoami`:

```text
$ curl -s localhost:8080/api/v1/whoami
{"instance":"api1","remoteIp":"192.168.155.1","scheme":"http"}
```

Nếu không bật `UseForwardedHeaders`, `remoteIp` sẽ là IP nội bộ của container Nginx. Nhờ `ForwardLimit = 1` mặc định, client cũng không thể giả mạo `X-Forwarded-For`.

## 2.2 Load balancing

```text
$ for i in 1 2 3 4; do curl -s -D - -o /dev/null localhost:8080/api/v1/courses/1/registrations | grep -i x-instance; done
X-Instance: api1
X-Instance: api2
X-Instance: api1
X-Instance: api2
```

Upstream `eduhub_api` sử dụng thuật toán mặc định round robin (kèm `zone eduhub_api 64k` để chia sẻ trạng thái giữa các worker Nginx) và cấu hình `max_fails=3 fail_timeout=30s`. Khi một instance ngừng chạy (`docker compose stop api2`), Nginx tự chuyển toàn bộ traffic sang `api1`.

**Vì sao API phải stateless:** Hai request liên tiếp từ cùng một client có thể được định tuyến tới hai instance khác nhau (`api1` và `api2`). Nếu trạng thái (session, cache cục bộ, file upload tạm) lưu trong RAM của từng instance thì instance còn lại sẽ không đọc được. Mọi trạng thái cần đặt ở kho dùng chung (PostgreSQL cho dữ liệu bền vững, Redis cho cache/session, JWT cho xác thực).

## 2.3 File tĩnh và IIS

`location /` phục vụ trực tiếp `public/index.html` từ `/usr/share/nginx/html` mà không đi qua Kestrel. Vì trang tĩnh và `/api/` cùng origin (`http://localhost:8080`) nên không cần cấu hình CORS.

**IIS (Internet Information Services)** là web server tích hợp trên Windows Server, phù hợp khi hệ thống chạy hạ tầng Windows, cần tích hợp Active Directory / Windows Authentication. ASP.NET Core chạy trên IIS thông qua **ASP.NET Core Module (ANCM)** trong gói Hosting Bundle: chế độ `inprocess` chạy trực tiếp trong tiến trình `w3wp.exe` cho hiệu năng cao nhất; chế độ `outofprocess` dùng IIS làm reverse proxy cho Kestrel tương tự Nginx. Application Pool cấu hình **No Managed Code** vì ASP.NET Core không chạy trên CLR của .NET Framework.
