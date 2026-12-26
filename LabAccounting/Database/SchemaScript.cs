namespace LabAccounting.Database;

/// <summary>T-SQL скрипт схемы БД: таблицы, триггер аудита, хранимые процедуры и представления.
/// Выполняется при каждом запуске приложения (см. DatabaseInitializer).</summary>
public static class SchemaScript
{
    public const string Sql = @"

-- =============================================================
-- Схема БД LabAccountingDb
-- Скрипт идемпотентный: таблицы создаются, только если их нет;
-- процедуры, триггер и представления пересоздаются при каждом запуске,
-- чтобы изменения схемы применялись без ручных шагов.
-- =============================================================

IF OBJECT_ID(N'dbo.Groups', N'U') IS NULL
CREATE TABLE dbo.Groups
(
    Id   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(50) NOT NULL,
    CONSTRAINT UQ_Groups_Name UNIQUE (Name)
);
GO

IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
CREATE TABLE dbo.Students
(
    Id               INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FullName         NVARCHAR(150) NOT NULL,
    GroupId          INT NOT NULL,
    RecordBookNumber NVARCHAR(20) NOT NULL,
    CONSTRAINT FK_Students_Groups FOREIGN KEY (GroupId) REFERENCES dbo.Groups(Id),
    CONSTRAINT UQ_Students_RecordBook UNIQUE (RecordBookNumber)
);
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users
(
    Id           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Login        NVARCHAR(50) NOT NULL,
    PasswordHash NVARCHAR(64) NOT NULL,
    FullName     NVARCHAR(150) NOT NULL,
    Role         TINYINT NOT NULL,               -- 1 админ, 2 преподаватель, 3 студент
    StudentId    INT NULL,
    IsActive     BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CONSTRAINT UQ_Users_Login UNIQUE (Login),
    CONSTRAINT CK_Users_Role CHECK (Role IN (1, 2, 3)),
    CONSTRAINT FK_Users_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students(Id)
);
GO

IF OBJECT_ID(N'dbo.LabWorks', N'U') IS NULL
CREATE TABLE dbo.LabWorks
(
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Title       NVARCHAR(150) NOT NULL,
    Description NVARCHAR(500) NULL,
    GroupId     INT NOT NULL,
    DueDate     DATE NOT NULL,
    CreatedAt   DATETIME2 NOT NULL CONSTRAINT DF_LabWorks_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT FK_LabWorks_Groups FOREIGN KEY (GroupId) REFERENCES dbo.Groups(Id)
);
GO

IF OBJECT_ID(N'dbo.Submissions', N'U') IS NULL
CREATE TABLE dbo.Submissions
(
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StudentId       INT NOT NULL,
    LabWorkId       INT NOT NULL,
    Status          TINYINT NOT NULL CONSTRAINT DF_Submissions_Status DEFAULT (0), -- 0 не сдана, 1 на проверке, 2 принята
    Grade           INT NULL,
    Comment         NVARCHAR(500) NULL,
    SubmittedAt     DATETIME2 NULL,
    GradedAt        DATETIME2 NULL,
    UpdatedByUserId INT NULL,
    CONSTRAINT CK_Submissions_Status CHECK (Status IN (0, 1, 2)),
    CONSTRAINT CK_Submissions_Grade CHECK (Grade IS NULL OR Grade BETWEEN 2 AND 5),
    CONSTRAINT FK_Submissions_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students(Id),
    CONSTRAINT FK_Submissions_LabWorks FOREIGN KEY (LabWorkId) REFERENCES dbo.LabWorks(Id),
    CONSTRAINT FK_Submissions_Users FOREIGN KEY (UpdatedByUserId) REFERENCES dbo.Users(Id),
    CONSTRAINT UQ_Submission_Student_LabWork UNIQUE (StudentId, LabWorkId)
);
GO

IF OBJECT_ID(N'dbo.TeacherGroups', N'U') IS NULL
CREATE TABLE dbo.TeacherGroups
(
    Id            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TeacherUserId INT NOT NULL,
    GroupId       INT NOT NULL,
    CONSTRAINT FK_TeacherGroups_Users FOREIGN KEY (TeacherUserId) REFERENCES dbo.Users(Id),
    CONSTRAINT FK_TeacherGroups_Groups FOREIGN KEY (GroupId) REFERENCES dbo.Groups(Id),
    CONSTRAINT UQ_TeacherGroups UNIQUE (TeacherUserId, GroupId)
);
GO

IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
CREATE TABLE dbo.AuditLog
(
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SubmissionId    INT NOT NULL,
    OldGrade        INT NULL,
    NewGrade        INT NULL,
    ChangedByUserId INT NULL,
    ChangedAt       DATETIME2 NOT NULL CONSTRAINT DF_AuditLog_ChangedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT FK_AuditLog_Submissions FOREIGN KEY (SubmissionId) REFERENCES dbo.Submissions(Id),
    CONSTRAINT FK_AuditLog_Users FOREIGN KEY (ChangedByUserId) REFERENCES dbo.Users(Id)
);
GO

-- Индексы для типовых выборок
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Students_Group')
    CREATE INDEX IX_Students_Group ON dbo.Students(GroupId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LabWorks_Group')
    CREATE INDEX IX_LabWorks_Group ON dbo.LabWorks(GroupId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Submissions_Student')
    CREATE INDEX IX_Submissions_Student ON dbo.Submissions(StudentId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Submissions_LabWork')
    CREATE INDEX IX_Submissions_LabWork ON dbo.Submissions(LabWorkId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLog_Submission')
    CREATE INDEX IX_AuditLog_Submission ON dbo.AuditLog(SubmissionId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TeacherGroups_Teacher')
    CREATE INDEX IX_TeacherGroups_Teacher ON dbo.TeacherGroups(TeacherUserId);
GO

-- =============================================================
-- ТРИГГЕР: аудит изменений оценок
-- При изменении Grade в Submissions пишет в AuditLog: какая оценка была,
-- какая стала, кто изменил (UpdatedByUserId выставляют хранимые процедуры)
-- и когда.
-- =============================================================
IF OBJECT_ID(N'dbo.trg_Submissions_AuditGrade', N'TR') IS NOT NULL
    DROP TRIGGER dbo.trg_Submissions_AuditGrade;
GO
CREATE TRIGGER dbo.trg_Submissions_AuditGrade
ON dbo.Submissions
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Реагируем только на изменение оценки
    IF NOT UPDATE(Grade) RETURN;

    INSERT INTO dbo.AuditLog (SubmissionId, OldGrade, NewGrade, ChangedByUserId)
    SELECT d.Id, d.Grade, i.Grade, i.UpdatedByUserId
    FROM deleted AS d
    JOIN inserted AS i ON i.Id = d.Id
    WHERE (d.Grade IS NULL AND i.Grade IS NOT NULL)
       OR (d.Grade IS NOT NULL AND (i.Grade IS NULL OR d.Grade <> i.Grade));
END;
GO

-- =============================================================
-- ХРАНИМАЯ ПРОЦЕДУРА: сдача работы студентом
-- Переводит работу в статус ""На проверке"". Гарантирует, что работу
-- нельзя пересдать, если она уже принята.
-- =============================================================
IF OBJECT_ID(N'dbo.sp_SubmitWork', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_SubmitWork;
GO
CREATE PROCEDURE dbo.sp_SubmitWork
    @StudentId INT,
    @LabWorkId INT,
    @UserId    INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        -- Работа должна относиться к группе студента
        IF NOT EXISTS (
            SELECT 1
            FROM dbo.LabWorks lw
            JOIN dbo.Students s ON s.GroupId = lw.GroupId
            WHERE lw.Id = @LabWorkId AND s.Id = @StudentId)
            THROW 50001, 'Лабораторная работа не относится к группе студента или не существует.', 1;

        DECLARE @Existing TINYINT =
            (SELECT Status FROM dbo.Submissions
             WHERE StudentId = @StudentId AND LabWorkId = @LabWorkId);

        IF @Existing = 2
            THROW 50002, 'Работа уже принята: статус изменить нельзя.', 1;

        IF @Existing IS NULL
            INSERT INTO dbo.Submissions (StudentId, LabWorkId, Status, SubmittedAt, UpdatedByUserId)
            VALUES (@StudentId, @LabWorkId, 1, SYSUTCDATETIME(), @UserId);
        ELSE
            UPDATE dbo.Submissions
            SET Status = 1, SubmittedAt = SYSUTCDATETIME(), UpdatedByUserId = @UserId
            WHERE StudentId = @StudentId AND LabWorkId = @LabWorkId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO

-- =============================================================
-- ХРАНИМАЯ ПРОЦЕДУРА: смена статуса сдачи
-- =============================================================
IF OBJECT_ID(N'dbo.sp_SetSubmissionStatus', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_SetSubmissionStatus;
GO
CREATE PROCEDURE dbo.sp_SetSubmissionStatus
    @SubmissionId INT,
    @NewStatus    TINYINT,
    @UserId       INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        IF @NewStatus NOT IN (0, 1, 2)
            THROW 50011, 'Недопустимый статус работы.', 1;

        DECLARE @Current TINYINT = (SELECT Status FROM dbo.Submissions WHERE Id = @SubmissionId);

        IF @Current IS NULL
            THROW 50010, 'Сдача не найдена.', 1;

        -- Принятую работу нельзя перевести в другой статус
        IF @Current = 2 AND @NewStatus <> 2
            THROW 50012, 'Принятую работу нельзя перевести в другой статус.', 1;

        UPDATE dbo.Submissions
        SET Status = @NewStatus, UpdatedByUserId = @UserId
        WHERE Id = @SubmissionId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO

-- =============================================================
-- ХРАНИМАЯ ПРОЦЕДУРА: выставление оценки
-- Ключевое бизнес-правило: оценка выставляется ТОЛЬКО после того,
-- как работа принята (Status = 2). Операция выполняется в транзакции,
-- изменени оценки фиксирует триггер аудита.
-- =============================================================
IF OBJECT_ID(N'dbo.sp_GradeSubmission', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_GradeSubmission;
GO
CREATE PROCEDURE dbo.sp_GradeSubmission
    @SubmissionId INT,
    @Grade        INT,
    @Comment      NVARCHAR(500),
    @UserId       INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        IF @Grade NOT BETWEEN 2 AND 5
            THROW 50004, 'Оценка должна быть от 2 до 5.', 1;

        DECLARE @Status TINYINT = (SELECT Status FROM dbo.Submissions WHERE Id = @SubmissionId);

        IF @Status IS NULL
            THROW 50010, 'Сдача не найдена.', 1;

        IF @Status <> 2
            THROW 50003, 'Оценку можно выставить только после того, как работа принята.', 1;

        BEGIN TRANSACTION;

        UPDATE dbo.Submissions
        SET Grade = @Grade,
            GradedAt = SYSUTCDATETIME(),
            Comment = COALESCE(NULLIF(LTRIM(RTRIM(@Comment)), ''), Comment),
            UpdatedByUserId = @UserId
        WHERE Id = @SubmissionId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO

-- =============================================================
-- ПРЕДСТАВЛЕНИЯ (views) для отчётов
-- =============================================================
IF OBJECT_ID(N'dbo.vw_GroupPerformance', N'V') IS NOT NULL DROP VIEW dbo.vw_GroupPerformance;
GO
CREATE VIEW dbo.vw_GroupPerformance
AS
-- Успеваемость по группам: средний балл и процент принятых работ
SELECT
    g.Name                          AS GroupName,
    COUNT(DISTINCT st.Id)           AS StudentsCount,
    COUNT(lw.Id)                    AS WorksCount,
    AVG(CAST(sb.Grade AS FLOAT))    AS AvgGrade,
    SUM(CASE WHEN sb.Status = 2 THEN 1.0 ELSE 0 END) * 100.0 / COUNT(lw.Id) AS AcceptedPercent
FROM dbo.Groups g
JOIN dbo.Students st ON st.GroupId = g.Id
LEFT JOIN dbo.LabWorks lw ON lw.GroupId = g.Id
LEFT JOIN dbo.Submissions sb ON sb.LabWorkId = lw.Id AND sb.StudentId = st.Id
GROUP BY g.Name;
GO

IF OBJECT_ID(N'dbo.vw_OverdueWorks', N'V') IS NOT NULL DROP VIEW dbo.vw_OverdueWorks;
GO
CREATE VIEW dbo.vw_OverdueWorks
AS
-- Все просроченные работы: по дедлайну не приняты
SELECT
    st.FullName AS StudentName,
    g.Name      AS GroupName,
    lw.Title    AS WorkTitle,
    lw.DueDate,
    CASE sb.Status WHEN 1 THEN N'На проверке' WHEN 2 THEN N'Принята' ELSE N'Не сдана' END AS StatusText
FROM dbo.Students st
JOIN dbo.Groups g ON g.Id = st.GroupId
JOIN dbo.LabWorks lw ON lw.GroupId = g.Id
LEFT JOIN dbo.Submissions sb ON sb.StudentId = st.Id AND sb.LabWorkId = lw.Id
WHERE lw.DueDate < CAST(GETDATE() AS DATE)
  AND ISNULL(sb.Status, 0) < 2;
GO

IF OBJECT_ID(N'dbo.vw_SubmissionDynamics', N'V') IS NOT NULL DROP VIEW dbo.vw_SubmissionDynamics;
GO
CREATE VIEW dbo.vw_SubmissionDynamics
AS
-- Динамика сдачи по темам (работам)
SELECT
    lw.Title        AS WorkTitle,
    g.Name          AS GroupName,
    COUNT(DISTINCT st.Id) AS TotalStudents,
    SUM(CASE WHEN sb.Status >= 1 THEN 1 ELSE 0 END) AS SubmittedCount,
    SUM(CASE WHEN sb.Status = 2 THEN 1 ELSE 0 END) AS AcceptedCount,
    AVG(CAST(sb.Grade AS FLOAT)) AS AvgGrade
FROM dbo.LabWorks lw
JOIN dbo.Groups g ON g.Id = lw.GroupId
LEFT JOIN dbo.Students st ON st.GroupId = lw.GroupId
LEFT JOIN dbo.Submissions sb ON sb.LabWorkId = lw.Id AND sb.StudentId = st.Id
GROUP BY lw.Title, g.Name, lw.Id;
GO

IF OBJECT_ID(N'dbo.vw_GradeAudit', N'V') IS NOT NULL DROP VIEW dbo.vw_GradeAudit;
GO
CREATE VIEW dbo.vw_GradeAudit
AS
-- Журнал изменений оценок
SELECT
    a.Id,
    st.FullName      AS StudentName,
    lw.Title         AS WorkTitle,
    a.OldGrade,
    a.NewGrade,
    u.FullName       AS ChangedBy,
    a.ChangedAt
FROM dbo.AuditLog a
JOIN dbo.Submissions sb ON sb.Id = a.SubmissionId
JOIN dbo.Students st ON st.Id = sb.StudentId
JOIN dbo.LabWorks lw ON lw.Id = sb.LabWorkId
LEFT JOIN dbo.Users u ON u.Id = a.ChangedByUserId;
GO

IF OBJECT_ID(N'dbo.vw_StudentProgress', N'V') IS NOT NULL DROP VIEW dbo.vw_StudentProgress;
GO
CREATE VIEW dbo.vw_StudentProgress
AS
-- Успеваемость каждого студента
SELECT
    st.Id             AS StudentId,
    st.FullName       AS StudentName,
    g.Name            AS GroupName,
    COUNT(lw.Id)      AS TotalWorks,
    SUM(CASE WHEN sb.Status = 2 THEN 1 ELSE 0 END) AS AcceptedCount,
    AVG(CAST(sb.Grade AS FLOAT)) AS AvgGrade,
    SUM(CASE WHEN lw.DueDate < CAST(GETDATE() AS DATE) AND ISNULL(sb.Status, 0) < 2 THEN 1 ELSE 0 END) AS OverdueCount
FROM dbo.Students st
JOIN dbo.Groups g ON g.Id = st.GroupId
LEFT JOIN dbo.LabWorks lw ON lw.GroupId = g.Id
LEFT JOIN dbo.Submissions sb ON sb.LabWorkId = lw.Id AND sb.StudentId = st.Id
GROUP BY st.Id, st.FullName, g.Name;
GO

";
}
