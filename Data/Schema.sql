CREATE TABLE dbo.Accounts (
    Username nvarchar(64) COLLATE Latin1_General_100_CI_AS NOT NULL PRIMARY KEY,
    DisplayName nvarchar(80) NOT NULL,
    Role int NOT NULL CHECK (Role IN (0,1)),
    CreatedAt datetimeoffset(7) NOT NULL,
    Salt binary(16) NOT NULL,
    PasswordHash binary(32) NOT NULL,
    Iterations int NOT NULL CHECK (Iterations = 600000),
    RecoveryHash binary(32) NULL,
    ResetWindowsSid varbinary(85) NULL,
    CredentialVersion uniqueidentifier NOT NULL DEFAULT NEWID()
);

CREATE TABLE dbo.LoanApplications (
    Number nvarchar(20) NOT NULL PRIMARY KEY,
    Applicant nvarchar(100) NOT NULL,
    Amount decimal(15,2) NOT NULL CHECK (Amount >= 0),
    Status int NOT NULL CHECK (Status IN (0,1,2,3)),
    Revision rowversion NOT NULL
);

INSERT dbo.LoanApplications (Number, Applicant, Amount, Status)
VALUES (N'LA-1001', N'Avery Chen', 245000, 0), (N'LA-1002', N'Morgan Ruiz', 318500, 1);

CREATE TABLE dbo.SchemaVersions (Version int NOT NULL PRIMARY KEY);
INSERT dbo.SchemaVersions (Version) VALUES (1);
