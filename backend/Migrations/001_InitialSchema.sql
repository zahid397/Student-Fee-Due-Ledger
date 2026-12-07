-- Student Fee & Due Ledger — Authoritative PostgreSQL Schema
-- All monetary amounts are stored as whole Bangladeshi Taka (BIGINT).
-- All timestamps are stored in UTC (TIMESTAMPTZ); business-day reporting uses Asia/Dhaka (UTC+06:00).

CREATE TABLE IF NOT EXISTS branches (
    id              BIGSERIAL PRIMARY KEY,
    code            CHAR(3) NOT NULL UNIQUE,
    name            VARCHAR(150) NOT NULL UNIQUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_branch_code_digits CHECK (code ~ '^[0-9]{3}$')
);

CREATE TABLE IF NOT EXISTS branch_receipt_counters (
    branch_id       BIGINT PRIMARY KEY REFERENCES branches(id) ON DELETE RESTRICT,
    last_number     BIGINT NOT NULL DEFAULT 0,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_receipt_counter_range CHECK (last_number >= 0 AND last_number <= 9999999)
);

CREATE TABLE IF NOT EXISTS programs (
    id              BIGSERIAL PRIMARY KEY,
    name            VARCHAR(200) NOT NULL UNIQUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS courses (
    id              BIGSERIAL PRIMARY KEY,
    program_id      BIGINT NOT NULL REFERENCES programs(id) ON DELETE RESTRICT,
    name            VARCHAR(200) NOT NULL,
    current_fee     BIGINT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_program_course_name UNIQUE (program_id, name),
    CONSTRAINT chk_course_fee_non_negative CHECK (current_fee >= 0)
);

CREATE TABLE IF NOT EXISTS students (
    id                      BIGSERIAL PRIMARY KEY,
    name                    VARCHAR(200) NOT NULL,
    mobile                  VARCHAR(30) NOT NULL,
    enrollment_branch_id    BIGINT NOT NULL REFERENCES branches(id) ON DELETE RESTRICT,
    program_id              BIGINT NOT NULL REFERENCES programs(id) ON DELETE RESTRICT,
    total_fee               BIGINT NOT NULL,
    discount_percent        NUMERIC(5, 2) NOT NULL DEFAULT 0.00,
    discount_amount         BIGINT NOT NULL,
    total_payable           BIGINT NOT NULL,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_discount_percent_range CHECK (discount_percent >= 0 AND discount_percent <= 100),
    CONSTRAINT chk_total_fee_non_negative CHECK (total_fee >= 0),
    CONSTRAINT chk_discount_amount_range CHECK (discount_amount >= 0 AND discount_amount <= total_fee),
    CONSTRAINT chk_total_payable_exact CHECK (total_payable = total_fee - discount_amount)
);

CREATE INDEX IF NOT EXISTS idx_students_name_lower ON students (LOWER(name));
CREATE INDEX IF NOT EXISTS idx_students_mobile ON students (mobile);
CREATE INDEX IF NOT EXISTS idx_students_enrollment_branch ON students (enrollment_branch_id);

CREATE TABLE IF NOT EXISTS enrollment_courses (
    id              BIGSERIAL PRIMARY KEY,
    student_id      BIGINT NOT NULL REFERENCES students(id) ON DELETE RESTRICT,
    course_id       BIGINT NOT NULL REFERENCES courses(id) ON DELETE RESTRICT,
    course_name     VARCHAR(200) NOT NULL,
    fee_snapshot    BIGINT NOT NULL,
    CONSTRAINT uq_student_course UNIQUE (student_id, course_id),
    CONSTRAINT chk_fee_snapshot_non_negative CHECK (fee_snapshot >= 0)
);

CREATE INDEX IF NOT EXISTS idx_enrollment_courses_student ON enrollment_courses (student_id);

CREATE TABLE IF NOT EXISTS payments (
    id                      BIGSERIAL PRIMARY KEY,
    student_id              BIGINT NOT NULL REFERENCES students(id) ON DELETE RESTRICT,
    receiving_branch_id     BIGINT NOT NULL REFERENCES branches(id) ON DELETE RESTRICT,
    receipt_number          CHAR(10) NOT NULL UNIQUE,
    amount                  BIGINT NOT NULL,
    received_at             TIMESTAMPTZ NOT NULL,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_payment_amount_positive CHECK (amount > 0),
    CONSTRAINT chk_receipt_number_digits CHECK (receipt_number ~ '^[0-9]{10}$')
);

CREATE INDEX IF NOT EXISTS idx_payments_student ON payments (student_id);
CREATE INDEX IF NOT EXISTS idx_payments_branch_received_at ON payments (receiving_branch_id, received_at);

CREATE TABLE IF NOT EXISTS payment_reversals (
    id                      BIGSERIAL PRIMARY KEY,
    payment_id              BIGINT NOT NULL UNIQUE REFERENCES payments(id) ON DELETE RESTRICT,
    reason                  TEXT NOT NULL,
    reversed_at             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_reversal_reason_non_empty CHECK (LENGTH(TRIM(reason)) > 0)
);

CREATE INDEX IF NOT EXISTS idx_reversals_reversed_at ON payment_reversals (reversed_at);

CREATE TABLE IF NOT EXISTS idempotency_records (
    idempotency_key         VARCHAR(128) NOT NULL,
    operation               VARCHAR(64) NOT NULL,
    request_hash            VARCHAR(64) NOT NULL,
    status_code             INT NOT NULL,
    response_body           JSONB NOT NULL,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (idempotency_key, operation)
);
