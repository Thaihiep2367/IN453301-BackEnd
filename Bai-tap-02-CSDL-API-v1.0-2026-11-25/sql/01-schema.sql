-- ============================================================================
-- Học phần : IN4533 - Lập trình Back End
-- Bài tập  : Bài tập 02 - EduHub mini (CSDL PostgreSQL và REST API)
-- Tệp      : sql/01-schema.sql
-- Mô tả    : Khởi tạo cấu trúc 3 bảng members, courses, registrations
-- ============================================================================

-- Xoá bảng cũ (nếu có) theo thứ tự phụ thuộc để tệp luôn chạy lại được từ đầu
DROP TABLE IF EXISTS registrations CASCADE;
DROP TABLE IF EXISTS courses CASCADE;
DROP TABLE IF EXISTS members CASCADE;

-- 1. Bảng thành viên (members)
CREATE TABLE members (
    id        INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    full_name VARCHAR(100) NOT NULL,
    email     VARCHAR(150) NOT NULL UNIQUE
);

-- 2. Bảng khoá học (courses)
CREATE TABLE courses (
    id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    title    VARCHAR(150) NOT NULL,
    capacity INT NOT NULL CONSTRAINT chk_courses_capacity CHECK (capacity > 0)
);

-- 3. Bảng phiếu đăng ký (registrations)
-- Ràng buộc:
--   + Khoá ngoại tham chiếu tới members(id) và courses(id)
--   + Mỗi thành viên chỉ được đăng ký 1 khoá học tối đa 1 lần: UNIQUE (member_id, course_id)
--   + Trạng thái mặc định là 'pending', chỉ nhận 1 trong 3 giá trị: pending, confirmed, cancelled
CREATE TABLE registrations (
    id            INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id     INT NOT NULL,
    course_id     INT NOT NULL,
    status        VARCHAR(20) NOT NULL DEFAULT 'pending',
    registered_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_registrations_member
        FOREIGN KEY (member_id) REFERENCES members(id) ON DELETE CASCADE,
    CONSTRAINT fk_registrations_course
        FOREIGN KEY (course_id) REFERENCES courses(id) ON DELETE CASCADE,
    CONSTRAINT uq_registrations_member_course
        UNIQUE (member_id, course_id),
    CONSTRAINT chk_registrations_status
        CHECK (status IN ('pending', 'confirmed', 'cancelled'))
);
