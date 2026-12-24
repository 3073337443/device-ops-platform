public enum UserRole
{
    Admin,
    Operator,
    Viewer,
}

public enum Quality
{
    Good,
    Bad,
    Uncertain,
}


public enum AlarmLevel
{
    Info,
    Warning,
    Critical,
}

public enum AlarmStatus
{
    Open,
    Ack,
    Resolved
}

public enum CommandStatus
{
    Pending,
    Sent,
    Completed,
    Failed
}