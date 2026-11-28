CREATE TABLE [dbo].[Accounts] (
    [Username]          NVARCHAR (64)      COLLATE Latin1_General_100_CI_AS NOT NULL,
    [DisplayName]       NVARCHAR (80)      NOT NULL,
    [Role]              INT                NOT NULL,
    [CreatedAt]         DATETIMEOFFSET (7) NOT NULL,
    [Salt]              BINARY (16)        NOT NULL,
    [PasswordHash]      BINARY (32)        NOT NULL,
    [Iterations]        INT                NOT NULL,
    [RecoveryHash]      BINARY (32)        NULL,
    [CredentialVersion] UNIQUEIDENTIFIER   DEFAULT (newid()) NOT NULL,
    [ResetWindowsSid]   VARBINARY (85)     NULL,
    PRIMARY KEY CLUSTERED ([Username] ASC),
    CHECK ([Iterations]=(600000)),
    CHECK ([Role]=(1) OR [Role]=(0))
);

