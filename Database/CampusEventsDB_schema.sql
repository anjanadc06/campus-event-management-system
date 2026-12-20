-- =============================================================
-- Campus Event Management System - Microsoft SQL Server schema
-- Generated from the Entity Framework Core model (dotnet run -- --sql-script)
-- NOTE: the app creates this database automatically on first run.
-- Run this script by hand only if you want to create it in SSMS yourself.
-- =============================================================
IF DB_ID('CampusEventsDB') IS NULL CREATE DATABASE CampusEventsDB;
GO
USE CampusEventsDB;
GO

CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(50) NOT NULL,
    [Description] nvarchar(250) NULL,
    [ColorHex] nvarchar(7) NOT NULL,
    [Icon] nvarchar(40) NOT NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Users] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(100) NOT NULL,
    [Email] nvarchar(150) NOT NULL,
    [PasswordHash] nvarchar(300) NOT NULL,
    [Role] nvarchar(20) NOT NULL,
    [MatricOrStaffNo] nvarchar(20) NULL,
    [Department] nvarchar(100) NULL,
    [ContactNumber] nvarchar(20) NULL,
    [BankName] nvarchar(60) NULL,
    [BankAccountHolder] nvarchar(100) NULL,
    [BankAccountNumber] nvarchar(20) NULL,
    [EmailNotifications] bit NOT NULL,
    [SmsNotifications] bit NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [LastLoginAt] datetime2 NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Events] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(150) NOT NULL,
    [Description] nvarchar(4000) NOT NULL,
    [CategoryId] int NOT NULL,
    [OrganizerId] int NOT NULL,
    [Venue] nvarchar(150) NOT NULL,
    [StartDateTime] datetime2 NOT NULL,
    [EndDateTime] datetime2 NOT NULL,
    [RegistrationDeadline] datetime2 NULL,
    [Capacity] int NOT NULL,
    [Fee] decimal(10,2) NOT NULL,
    [SpeakerName] nvarchar(100) NULL,
    [PrerequisiteEventId] int NULL,
    [EligibleDepartment] nvarchar(100) NULL,
    [Status] nvarchar(20) NOT NULL,
    [CancellationReason] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Events] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Event_Capacity] CHECK ([Capacity] > 0),
    CONSTRAINT [CK_Event_Dates] CHECK ([EndDateTime] > [StartDateTime]),
    CONSTRAINT [CK_Event_Fee] CHECK ([Fee] >= 0),
    CONSTRAINT [FK_Events_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Events_Events_PrerequisiteEventId] FOREIGN KEY ([PrerequisiteEventId]) REFERENCES [Events] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Events_Users_OrganizerId] FOREIGN KEY ([OrganizerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Enquiries] (
    [Id] int NOT NULL IDENTITY,
    [EventId] int NULL,
    [UserId] int NOT NULL,
    [Subject] nvarchar(150) NOT NULL,
    [Message] nvarchar(2000) NOT NULL,
    [Reply] nvarchar(2000) NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [RepliedAt] datetime2 NULL,
    CONSTRAINT [PK_Enquiries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Enquiries_Events_EventId] FOREIGN KEY ([EventId]) REFERENCES [Events] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Enquiries_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [EventResources] (
    [Id] int NOT NULL IDENTITY,
    [EventId] int NOT NULL,
    [OriginalFileName] nvarchar(255) NOT NULL,
    [StoredFileName] nvarchar(255) NOT NULL,
    [ContentType] nvarchar(100) NOT NULL,
    [FileSizeBytes] bigint NOT NULL,
    [UploadedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_EventResources] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_EventResources_Events_EventId] FOREIGN KEY ([EventId]) REFERENCES [Events] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Feedbacks] (
    [Id] int NOT NULL IDENTITY,
    [EventId] int NOT NULL,
    [UserId] int NOT NULL,
    [OverallRating] int NOT NULL,
    [ContentRating] int NOT NULL,
    [SpeakerRating] int NOT NULL,
    [OrganizationRating] int NOT NULL,
    [VenueRating] int NOT NULL,
    [WouldRecommend] bit NOT NULL,
    [Comments] nvarchar(1000) NULL,
    [SubmittedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Feedbacks] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Feedback_Content] CHECK ([ContentRating] BETWEEN 1 AND 5),
    CONSTRAINT [CK_Feedback_Organization] CHECK ([OrganizationRating] BETWEEN 1 AND 5),
    CONSTRAINT [CK_Feedback_Overall] CHECK ([OverallRating] BETWEEN 1 AND 5),
    CONSTRAINT [CK_Feedback_Speaker] CHECK ([SpeakerRating] BETWEEN 1 AND 5),
    CONSTRAINT [CK_Feedback_Venue] CHECK ([VenueRating] BETWEEN 1 AND 5),
    CONSTRAINT [FK_Feedbacks_Events_EventId] FOREIGN KEY ([EventId]) REFERENCES [Events] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Feedbacks_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Notifications] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [EventId] int NULL,
    [Channel] nvarchar(10) NOT NULL,
    [Title] nvarchar(150) NOT NULL,
    [Message] nvarchar(2000) NOT NULL,
    [DeliveryStatus] nvarchar(300) NOT NULL,
    [IsRead] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Notifications_Events_EventId] FOREIGN KEY ([EventId]) REFERENCES [Events] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Registrations] (
    [Id] int NOT NULL IDENTITY,
    [EventId] int NOT NULL,
    [UserId] int NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [RegisteredAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Registrations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Registrations_Events_EventId] FOREIGN KEY ([EventId]) REFERENCES [Events] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Registrations_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Invoices] (
    [Id] int NOT NULL IDENTITY,
    [InvoiceNo] nvarchar(20) NOT NULL,
    [RegistrationId] int NOT NULL,
    [UserId] int NOT NULL,
    [Amount] decimal(10,2) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [IssuedAt] datetime2 NOT NULL,
    [DueDate] datetime2 NOT NULL,
    CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Invoice_Amount] CHECK ([Amount] >= 0),
    CONSTRAINT [FK_Invoices_Registrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [Registrations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Invoices_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [RegistrationLogs] (
    [Id] int NOT NULL IDENTITY,
    [RegistrationId] int NOT NULL,
    [Action] nvarchar(50) NOT NULL,
    [Details] nvarchar(1000) NULL,
    [PerformedByUserId] int NULL,
    [Timestamp] datetime2 NOT NULL,
    CONSTRAINT [PK_RegistrationLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RegistrationLogs_Registrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [Registrations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RegistrationLogs_Users_PerformedByUserId] FOREIGN KEY ([PerformedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [AdjustmentNotes] (
    [Id] int NOT NULL IDENTITY,
    [NoteNo] nvarchar(20) NOT NULL,
    [InvoiceId] int NOT NULL,
    [NoteType] nvarchar(10) NOT NULL,
    [Amount] decimal(10,2) NOT NULL,
    [Reason] nvarchar(300) NOT NULL,
    [RefundStatus] nvarchar(100) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AdjustmentNotes] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Adjustment_Amount] CHECK ([Amount] >= 0),
    CONSTRAINT [FK_AdjustmentNotes_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Payments] (
    [Id] int NOT NULL IDENTITY,
    [InvoiceId] int NOT NULL,
    [ReceiptNo] nvarchar(20) NOT NULL,
    [TransactionRef] nvarchar(40) NOT NULL,
    [Amount] decimal(10,2) NOT NULL,
    [Method] nvarchar(30) NOT NULL,
    [CardLast4] nvarchar(4) NULL,
    [Status] nvarchar(20) NOT NULL,
    [GatewayMessage] nvarchar(200) NULL,
    [PaidAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Payments_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE CASCADE
);
GO


CREATE INDEX [IX_AdjustmentNotes_InvoiceId] ON [AdjustmentNotes] ([InvoiceId]);
GO


CREATE UNIQUE INDEX [IX_AdjustmentNotes_NoteNo] ON [AdjustmentNotes] ([NoteNo]);
GO


CREATE UNIQUE INDEX [IX_Categories_Name] ON [Categories] ([Name]);
GO


CREATE INDEX [IX_Enquiries_EventId] ON [Enquiries] ([EventId]);
GO


CREATE INDEX [IX_Enquiries_UserId] ON [Enquiries] ([UserId]);
GO


CREATE INDEX [IX_EventResources_EventId] ON [EventResources] ([EventId]);
GO


CREATE INDEX [IX_Events_CategoryId_StartDateTime] ON [Events] ([CategoryId], [StartDateTime]);
GO


CREATE INDEX [IX_Events_OrganizerId] ON [Events] ([OrganizerId]);
GO


CREATE INDEX [IX_Events_PrerequisiteEventId] ON [Events] ([PrerequisiteEventId]);
GO


CREATE INDEX [IX_Events_StartDateTime] ON [Events] ([StartDateTime]);
GO


CREATE UNIQUE INDEX [IX_Feedbacks_EventId_UserId] ON [Feedbacks] ([EventId], [UserId]);
GO


CREATE INDEX [IX_Feedbacks_UserId] ON [Feedbacks] ([UserId]);
GO


CREATE UNIQUE INDEX [IX_Invoices_InvoiceNo] ON [Invoices] ([InvoiceNo]);
GO


CREATE INDEX [IX_Invoices_RegistrationId] ON [Invoices] ([RegistrationId]);
GO


CREATE INDEX [IX_Invoices_UserId] ON [Invoices] ([UserId]);
GO


CREATE INDEX [IX_Notifications_EventId] ON [Notifications] ([EventId]);
GO


CREATE INDEX [IX_Notifications_UserId] ON [Notifications] ([UserId]);
GO


CREATE INDEX [IX_Payments_InvoiceId] ON [Payments] ([InvoiceId]);
GO


CREATE UNIQUE INDEX [IX_Payments_ReceiptNo] ON [Payments] ([ReceiptNo]);
GO


CREATE INDEX [IX_RegistrationLogs_PerformedByUserId] ON [RegistrationLogs] ([PerformedByUserId]);
GO


CREATE INDEX [IX_RegistrationLogs_RegistrationId] ON [RegistrationLogs] ([RegistrationId]);
GO


CREATE UNIQUE INDEX [IX_Registrations_EventId_UserId] ON [Registrations] ([EventId], [UserId]);
GO


CREATE INDEX [IX_Registrations_UserId_Status] ON [Registrations] ([UserId], [Status]);
GO


CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
GO



