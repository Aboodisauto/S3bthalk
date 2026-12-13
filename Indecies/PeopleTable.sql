CREATE NONCLUSTERED INDEX IX_People_Email_Password
ON People (Email,PasswordHash);

CREATE NONCLUSTERED INDEX IX_People_ID
ON People (id);