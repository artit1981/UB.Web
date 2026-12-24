/* ล้างข้อมูลสมาชิกทดสอบทั้งหมด (TenantID > 1) ให้เหลือเฉพาะบริษัทแรก (TenantID = 1)
   - ลบทุกแถวที่ TenantID > 1 ในทุกตารางที่มีคอลัมน์ TenantID (ข้อมูลธุรกิจ, ผู้ใช้, สิทธิ์, สมาชิก, คำขอชำระเงิน)
   - ไม่แตะ TenantID = 1 และ SubscriptionPlan
   - @Apply = 0 : แสดงจำนวนแถวที่จะลบเท่านั้น (ค่าเริ่มต้น)   @Apply = 1 : ลบจริง
   สำรองฐานข้อมูลก่อนรันทุกครั้ง */
SET NOCOUNT ON;
DECLARE @Apply bit = 0;

DECLARE @T TABLE (TableName sysname PRIMARY KEY, Cnt int NULL);
INSERT INTO @T (TableName)
SELECT t.name FROM sys.tables t
INNER JOIN sys.columns c ON c.object_id = t.object_id AND c.name = 'TenantID'
WHERE t.is_ms_shipped = 0 AND SCHEMA_NAME(t.schema_id) = 'dbo';

DECLARE @n sysname, @sql nvarchar(max), @c int;
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @T;
OPEN cur; FETCH NEXT FROM cur INTO @n;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'SELECT @c = COUNT(*) FROM dbo.' + QUOTENAME(@n) + N' WHERE TenantID > 1';
    EXEC sp_executesql @sql, N'@c int OUTPUT', @c = @c OUTPUT;
    UPDATE @T SET Cnt = @c WHERE TableName = @n;
    FETCH NEXT FROM cur INTO @n;
END
CLOSE cur; DEALLOCATE cur;

SELECT TableName, Cnt AS RowsToDelete FROM @T WHERE Cnt > 0 ORDER BY TableName;
SELECT SUM(Cnt) AS TotalRows, (SELECT COUNT(*) FROM dbo.Tenant WHERE TenantID > 1) AS TestTenants FROM @T;

IF @Apply = 1
BEGIN
    BEGIN TRAN;
    -- foreign keys are switched off while deleting, then back on (existing rows are not re-validated)
    DECLARE @fk nvarchar(max) = N'';
    SELECT @fk += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' NOCHECK CONSTRAINT ALL;' FROM sys.tables WHERE is_ms_shipped = 0;
    EXEC (@fk);

    DECLARE cur2 CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @T WHERE Cnt > 0;
    OPEN cur2; FETCH NEXT FROM cur2 INTO @n;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @sql = N'DELETE FROM dbo.' + QUOTENAME(@n) + N' WHERE TenantID > 1';
        EXEC (@sql);
        FETCH NEXT FROM cur2 INTO @n;
    END
    CLOSE cur2; DEALLOCATE cur2;

    SET @fk = N'';
    SELECT @fk += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' CHECK CONSTRAINT ALL;' FROM sys.tables WHERE is_ms_shipped = 0;
    EXEC (@fk);
    COMMIT;
    PRINT N'ล้างข้อมูลสมาชิกทดสอบเรียบร้อย';
END
ELSE PRINT N'โหมดตรวจสอบ: ยังไม่ได้ลบ (ตั้ง @Apply = 1 เพื่อลบจริง)';
