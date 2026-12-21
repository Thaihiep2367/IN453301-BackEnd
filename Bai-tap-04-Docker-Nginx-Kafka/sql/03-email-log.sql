-- sql/03-email-log.sql: one row per registration whose confirmation email was sent.
CREATE TABLE email_log (
  registration_id INT PRIMARY KEY REFERENCES registrations (id),
  sent_at         TIMESTAMPTZ NOT NULL DEFAULT now()
);
