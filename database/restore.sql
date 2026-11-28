-- Restores the help_desk database from help_desk.bak in this folder.
-- Change the three paths if SQL Server data files or this backup live somewhere else.
RESTORE DATABASE [help_desk]
FROM DISK = N'd:\cursor\Help Desk\database\help_desk.bak'
WITH
    MOVE N'help_desk' TO N'C:\Program Files\Microsoft SQL Server\MSSQL16.BITSQL\MSSQL\DATA\help_desk.mdf',
    MOVE N'help_desk_log' TO N'C:\Program Files\Microsoft SQL Server\MSSQL16.BITSQL\MSSQL\DATA\help_desk_log.ldf',
    REPLACE,
    RECOVERY;
