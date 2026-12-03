-- UB: per-user favourite / recently used menus (MySQL)
-- Safe to run more than once.
CREATE TABLE IF NOT EXISTS UserMenuPreference
(
    UserID      BIGINT      NOT NULL,
    MenuID      BIGINT      NOT NULL,
    Kind        VARCHAR(1)  NOT NULL,   -- 'F' = favourite, 'R' = recently used
    UpdatedTime DATETIME    NOT NULL,
    PRIMARY KEY (UserID, MenuID, Kind),
    INDEX IX_UserMenuPreference_User_Kind (UserID, Kind, UpdatedTime)
);
