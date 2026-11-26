-- ============================================================================
-- Học phần : IN4533 - Lập trình Back End
-- Bài tập  : Bài tập 02 - EduHub mini (CSDL PostgreSQL và REST API)
-- Tệp      : sql/02-seed.sql
-- Mô tả    : Thêm dữ liệu mẫu (5 thành viên, 4 khoá học, 6 phiếu đăng ký)
-- ============================================================================

-- Làm sạch dữ liệu và đặt lại bộ đếm IDENTITY về 1 để đảm bảo tính nhất quán khi chạy lại
TRUNCATE TABLE registrations, courses, members RESTART IDENTITY CASCADE;

-- 1. Thêm 5 thành viên (yêu cầu tối thiểu 4; thành viên thứ 5 chưa đăng ký khoá học nào)
INSERT INTO members (full_name, email) VALUES
    ('Nguyễn Văn An',      'an.nguyen@student.dthu.edu.vn'),   -- id = 1
    ('Trần Thị Bích Ngọc', 'ngoc.tran@student.dthu.edu.vn'),   -- id = 2
    ('Lê Hoàng Nam',       'nam.le@student.dthu.edu.vn'),      -- id = 3
    ('Phạm Minh Tuấn',     'tuan.pham@student.dthu.edu.vn'),   -- id = 4
    ('Võ Thị Thu Thảo',    'thao.vo@student.dthu.edu.vn');     -- id = 5 (chưa đăng ký khoá nào)

-- 2. Thêm 4 khoá học (yêu cầu tối thiểu 3; khoá học thứ 4 chưa có phiếu đăng ký nào)
INSERT INTO courses (title, capacity) VALUES
    ('Lập trình Back End với ASP.NET Core',   35), -- id = 1
    ('Cơ sở dữ liệu PostgreSQL thực chiến',   30), -- id = 2
    ('Thiết kế RESTful API chuẩn doanh nghiệp', 25), -- id = 3
    ('Triển khai ứng dụng với Docker cơ bản', 20); -- id = 4 (0 phiếu đăng ký)

-- 3. Thêm 6 phiếu đăng ký (đủ 3 trạng thái: confirmed, cancelled và pending mặc định)
INSERT INTO registrations (member_id, course_id, status) VALUES
    (1, 1, 'confirmed'), -- id = 1: Nguyễn Văn An -> ASP.NET Core
    (1, 2, 'confirmed'), -- id = 2: Nguyễn Văn An -> PostgreSQL
    (2, 1, 'confirmed'), -- id = 3: Trần Thị Bích Ngọc -> ASP.NET Core
    (3, 3, 'confirmed'), -- id = 4: Lê Hoàng Nam -> RESTful API
    (4, 2, 'cancelled'); -- id = 5: Phạm Minh Tuấn -> PostgreSQL

-- Thêm phiếu thứ 6 không truyền cột status để kiểm chứng giá trị DEFAULT 'pending'
INSERT INTO registrations (member_id, course_id) VALUES
    (2, 2);              -- id = 6: Trần Thị Bích Ngọc -> PostgreSQL (status = 'pending')
