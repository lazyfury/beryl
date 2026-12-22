namespace Engine.Core;

/// <summary>Severity level of a log entry.</summary>
public enum LogLevel
{
    /// <summary>Very detailed diagnostic tracing; normally disabled.</summary>
    Trace = 0,

    /// <summary>Debugging information useful during development.</summary>
    Debug = 1,

    /// <summary>Normal operational messages.</summary>
    Information = 2,

    /// <summary>Abnormal but recoverable conditions.</summary>
    Warning = 3,

    /// <summary>Errors that prevent an operation from succeeding.</summary>
    Error = 4,

    /// <summary>Errors that require the engine or application to terminate.</summary>
    Critical = 5,
}
