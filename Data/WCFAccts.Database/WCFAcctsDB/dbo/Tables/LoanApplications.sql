CREATE TABLE [dbo].[LoanApplications] (
    [Number]    NVARCHAR (20)   NOT NULL,
    [Applicant] NVARCHAR (100)  NOT NULL,
    [Amount]    DECIMAL (15, 2) NOT NULL,
    [Status]    INT             NOT NULL,
    [Revision]  ROWVERSION      NOT NULL,
    PRIMARY KEY CLUSTERED ([Number] ASC),
    CHECK ([Amount]>=(0)),
    CHECK ([Status]=(3) OR [Status]=(2) OR [Status]=(1) OR [Status]=(0))
);

