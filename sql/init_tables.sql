use devicevision;

-- user
CREATE TABLE IF NOT EXISTS Users
(
    Id            BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    Username      VARCHAR(64)     NOT NULL COMMENT '登录用户名',
    DisplayName   VARCHAR(100)    NOT NULL COMMENT '显示名',
    PasswordHash  VARCHAR(255)    NOT NULL COMMENT '密码哈希，禁止存明文',
    Role          VARCHAR(32)     NOT NULL DEFAULT 'VIEWER' COMMENT '角色：ADMIN/OPERATOR/VIEWER 等',
    IsEnabled     TINYINT(1)      NOT NULL DEFAULT 1 COMMENT '是否启用：1启用 0禁用',
    CreatedAtUtc  DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3) COMMENT '创建时间(UTC)',
    PRIMARY KEY (Id),
    UNIQUE KEY uk_users_username (Username),
    CONSTRAINT chk_users_password_hash_len CHECK (CHAR_LENGTH(PasswordHash) >= 32),
    CONSTRAINT chk_users_is_enable CHECK (IsEnabled IN (0, 1))
)ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 2. DeviceGroups
CREATE TABLE IF NOT EXISTS DeviceGroups (
    Id            BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    Name          VARCHAR(100)    NOT NULL COMMENT '分组名称',
    Description   VARCHAR(500)    NULL     COMMENT '描述',
    CreatedAtUtc  DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3) COMMENT '创建时间(UTC)',
    PRIMARY KEY (Id),
    UNIQUE KEY uk_device_groups_name (Name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 3. Devices
CREATE TABLE IF NOT EXISTS Devices (
    Id                 BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    Code               VARCHAR(64)     NOT NULL COMMENT '设备编码',
    Name               VARCHAR(100)    NOT NULL COMMENT '设备名称',
    GroupId            BIGINT UNSIGNED NULL     COMMENT '所属分组',
    Unit               VARCHAR(32)     NOT NULL DEFAULT '' COMMENT '单位，如 ℃ / kPa',
    WarningThreshold   DOUBLE          NULL     COMMENT '预警阈值',
    CriticalThreshold  DOUBLE          NULL     COMMENT '严重阈值',
    IsEnabled          TINYINT(1)      NOT NULL DEFAULT 1 COMMENT '是否启用',
    LastOnlineAtUtc    DATETIME(3)     NULL     COMMENT '最后在线时间(UTC)',
    CreatedAtUtc       DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    UpdatedAtUtc       DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3)
                       ON UPDATE CURRENT_TIMESTAMP(3),
    PRIMARY KEY (Id),
    UNIQUE KEY uk_devices_code (Code),
    KEY idx_devices_group (GroupId),
    CONSTRAINT fk_devices_group
        FOREIGN KEY (GroupId) REFERENCES DeviceGroups (Id)
        ON DELETE SET NULL
        ON UPDATE CASCADE,
    CONSTRAINT chk_devices_threshold
        CHECK (
            WarningThreshold IS NULL
            OR CriticalThreshold IS NULL
            OR CriticalThreshold >= WarningThreshold
        )
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 4. Telemetry
CREATE TABLE IF NOT EXISTS Telemetry (
    Id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    DeviceId        BIGINT UNSIGNED NOT NULL COMMENT '设备ID',
    `Value`         DOUBLE          NOT NULL COMMENT '采集值',
    Quality         VARCHAR(16)     NOT NULL DEFAULT 'GOOD' COMMENT '质量：GOOD/BAD/UNCERTAIN 等',
    SampleId        VARCHAR(64)     NULL     COMMENT '采样唯一标识，可为空',
    CollectedAtUtc  DATETIME(3)     NOT NULL COMMENT '采集时间(UTC)',
    ReceivedAtUtc   DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3) COMMENT '接收时间(UTC)',
    PRIMARY KEY (Id),
    KEY idx_telemetry_device_time (DeviceId, CollectedAtUtc),
    UNIQUE KEY uk_telemetry_device_sample (DeviceId, SampleId),
    CONSTRAINT fk_telemetry_device
        FOREIGN KEY (DeviceId) REFERENCES Devices (Id)
        ON DELETE CASCADE
        ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 5. Alarms
CREATE TABLE IF NOT EXISTS Alarms (
    Id                    BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    DeviceId              BIGINT UNSIGNED NOT NULL COMMENT '设备ID',
    Level                 VARCHAR(16)     NOT NULL COMMENT '级别：INFO/WARNING/CRITICAL',
    Message               VARCHAR(500)    NOT NULL COMMENT '告警消息',
    TriggerValue          DOUBLE          NULL     COMMENT '触发值',
    Status                VARCHAR(16)     NOT NULL DEFAULT 'OPEN' COMMENT '状态：OPEN/ACK/RESOLVED 等',
    CreatedAtUtc          DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3) COMMENT '创建时间(UTC)',
    AcknowledgedAtUtc     DATETIME(3)     NULL     COMMENT '确认时间(UTC)',
    AcknowledgedByUserId  BIGINT UNSIGNED NULL     COMMENT '确认操作人',
    ResolvedAtUtc         DATETIME(3)     NULL     COMMENT '解决时间(UTC)',
    ResolvedByUserId      BIGINT UNSIGNED NULL     COMMENT '解决操作人',
    PRIMARY KEY (Id),
    KEY idx_alarms_device_status (DeviceId, Status),
    KEY idx_alarms_created_at (CreatedAtUtc),
    KEY idx_alarms_ack_user (AcknowledgedByUserId),
    KEY idx_alarms_resolve_user (ResolvedByUserId),
    CONSTRAINT fk_alarms_device
        FOREIGN KEY (DeviceId) REFERENCES Devices (Id)
        ON DELETE RESTRICT
        ON UPDATE CASCADE,
    CONSTRAINT fk_alarms_ack_user
        FOREIGN KEY (AcknowledgedByUserId) REFERENCES Users (Id)
        ON DELETE SET NULL
        ON UPDATE CASCADE,
    CONSTRAINT fk_alarms_resolve_user
        FOREIGN KEY (ResolvedByUserId) REFERENCES Users (Id)
        ON DELETE SET NULL
        ON UPDATE CASCADE,
    CONSTRAINT chk_alarms_level
        CHECK (Level IN ('INFO', 'WARNING', 'CRITICAL')),
    CONSTRAINT chk_alarms_status
        CHECK (Status IN ('OPEN', 'ACK', 'RESOLVED'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;