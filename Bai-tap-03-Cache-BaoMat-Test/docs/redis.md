# Phần 1.1 — Redis bằng Docker và redis-cli

Dựng PostgreSQL 18 và Redis 7 bằng Docker Compose từ thư mục gốc dự án:

```bash
docker compose up -d
docker exec -it eduhub-bt03-redis-1 redis-cli
```

## Lệnh đã chạy và kết quả

| Lệnh | Kết quả | Ý nghĩa |
|---|---|---|
| `PING` | `PONG` | Kiểm tra kết nối tới Redis server đang hoạt động. |
| `SET eduhub:demo "Xin chao Redis"` | `OK` | Lưu cặp key–value dạng chuỗi vào Redis. |
| `GET eduhub:demo` | `"Xin chao Redis"` | Đọc lại giá trị chuỗi vừa lưu của key `eduhub:demo`. |
| `EXPIRE eduhub:demo 30` | `(integer) 1` | Đặt thời gian sống (TTL) 30 giây cho key `eduhub:demo` (`1` = đặt thành công). |
| `TTL eduhub:demo` | `(integer) 30` | Xem thời gian sống còn lại của key ngay sau khi đặt (30 giây). |
| `TTL eduhub:demo` *(sau ~3 giây)* | `(integer) 27` | Thời gian sống còn lại đã giảm xuống 27 giây theo thời gian thực. |
| `SET eduhub:temp "tam-thoi" EX 5` | `OK` | Tạo key kèm TTL 5 giây trong một lệnh nguyên tử. |
| `GET eduhub:temp` *(sau >5 giây)* | `(nil)` | Key đã hết hạn và bị Redis tự động xoá nên trả về `nil`. |
| `INCR eduhub:counter` | `(integer) 1` | Tăng giá trị số nguyên của key lên 1 (tự khởi tạo từ `0` thành `1`). |
| `INCR eduhub:counter` | `(integer) 2` | Tăng tiếp giá trị lên `2` một cách nguyên tử. |
| `DEL eduhub:counter` | `(integer) 1` | Xoá key `eduhub:counter` (`1` = đã xoá 1 key). |
| `GET eduhub:counter` | `(nil)` | Key không còn tồn tại sau khi bị xoá. |
| `TTL eduhub:counter` | `(integer) -2` | `-2` cho biết key không tồn tại trong Redis (khác với `-1` là tồn tại nhưng không có TTL). |

## Key của API trong Redis

Sau khi gọi `GET http://localhost:5003/api/v1/courses`:

- Lần 1 trả `200 OK` với header `X-Cache: MISS` (đọc từ PostgreSQL rồi ghi vào Redis với `InstanceName = "eduhub:"` và `ListKey = "courses:list"`, TTL = 60 giây).
- Lần 2 trả `200 OK` với header `X-Cache: HIT` (đọc trực tiếp từ Redis).

Kiểm tra trong `redis-cli` ngay sau khi gọi `GET`:

```text
127.0.0.1:6379> SCAN 0 MATCH eduhub:*
1) "0"
2) 1) "eduhub:courses:list"
127.0.0.1:6379> TTL eduhub:courses:list
(integer) 60
```

Sau khi gọi `POST /api/v1/courses/4/registrations` với `{"memberId": 5}` (trả `201 Created`), `CourseService.InvalidateAsync` xoá key để lần `GET` tiếp theo lấy lại số chỗ trống mới nhất từ CSDL:

```text
127.0.0.1:6379> EXISTS eduhub:courses:list
(integer) 0
```

Ảnh chụp: `docs/images/redis-cli.png`, `docs/images/x-cache.png`.
