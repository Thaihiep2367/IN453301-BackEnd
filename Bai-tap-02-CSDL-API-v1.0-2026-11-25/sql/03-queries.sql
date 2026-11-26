-- ============================================================================
-- Học phần : IN4533 - Lập trình Back End
-- Bài tập  : Bài tập 02 - EduHub mini (CSDL PostgreSQL và REST API)
-- Tệp      : sql/03-queries.sql
-- Mô tả    : Ba câu truy vấn khai thác dữ liệu hệ thống EduHub
-- ============================================================================

-- Truy vấn (a): Lấy họ tên thành viên và tên khoá học của các phiếu đăng ký ở trạng thái 'confirmed', sắp xếp theo họ tên.
SELECT
    m.full_name AS ho_ten_thanh_vien,
    c.title     AS ten_khoa_hoc
FROM registrations r
JOIN members m ON m.id = r.member_id
JOIN courses c ON c.id = r.course_id
WHERE r.status = 'confirmed'
ORDER BY m.full_name ASC, c.title ASC;

-- Truy vấn (b): Thống kê số phiếu đăng ký của từng khoá học, bao gồm cả khoá học chưa có phiếu đăng ký nào.
-- Giải thích: Dùng LEFT JOIN (thay vì INNER JOIN / JOIN) để giữ lại toàn bộ các dòng của bảng bên trái (courses)
-- ngay cả khi khoá học chưa có bản ghi khớp bên bảng registrations; kết hợp COUNT(r.id) để đếm chính xác bằng 0 cho các khoá rỗng.
SELECT
    c.id,
    c.title     AS ten_khoa_hoc,
    COUNT(r.id) AS so_dang_ky
FROM courses c
LEFT JOIN registrations r ON r.course_id = c.id
GROUP BY c.id, c.title
ORDER BY c.id ASC;

-- Truy vấn (c): Tìm danh sách các thành viên chưa đăng ký bất kỳ khoá học nào.
SELECT
    m.id,
    m.full_name AS ho_ten_thanh_vien,
    m.email
FROM members m
LEFT JOIN registrations r ON r.member_id = m.id
WHERE r.id IS NULL
ORDER BY m.id ASC;
