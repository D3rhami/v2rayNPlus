namespace ServiceLib.Helper;

public static class TestFailReason
{
    public const string Timeout = "Timeout";
    public const string ServerDead = "Server dead";
    public const string AuthRejected = "Auth rejected";
    public const string DnsFail = "DNS fail";
    public const string TlsBlocked = "TLS blocked";
    public const string ConnReset = "Conn reset";
    public const string BadAnswer = "Bad answer";
    public const string CoreStartFail = "Core start fail";
    public const string CoreStopped = "Core stopped";
    public const string TcpDead = "TCP dead";

    public static string FromException(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is System.Security.Authentication.AuthenticationException)
            {
                return TlsBlocked;
            }
        }
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is SocketException se)
            {
                return se.SocketErrorCode switch
                {
                    SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoRecovery => DnsFail,
                    SocketError.ConnectionRefused or SocketError.NetworkUnreachable or SocketError.HostUnreachable => ServerDead,
                    SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.OperationAborted or SocketError.NetworkReset => ConnReset,
                    SocketError.TimedOut => Timeout,
                    _ => ConnReset,
                };
            }
        }
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is OperationCanceledException)
            {
                return Timeout;
            }
        }
        return ConnReset;
    }

    public static string FormatDelay(int delay, string? reason)
    {
        if (delay == 0)
        {
            return string.Empty;
        }
        return delay < 0 && !string.IsNullOrEmpty(reason) ? $"{delay}({reason})" : $"{delay}";
    }
}
