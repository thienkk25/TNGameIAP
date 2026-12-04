using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>How much TNGame.IAP writes to the Unity console. (Mức độ log ra console.)</summary>
    public enum IAPLogLevel
    {
        None = 0,
        Error = 1,
        Warning = 2,
        Info = 3,
        Verbose = 4
    }

    /// <summary>Tiny logger with a common prefix. (Logger nhỏ với tiền tố chung.)</summary>
    public static class IAPLog
    {
        private const string Prefix = "[TNGame.IAP] ";

        public static IAPLogLevel Level = IAPLogLevel.Warning;

        public static void Verbose(string message)
        {
            if (Level >= IAPLogLevel.Verbose) Debug.Log(Prefix + message);
        }

        public static void Info(string message)
        {
            if (Level >= IAPLogLevel.Info) Debug.Log(Prefix + message);
        }

        public static void Warning(string message)
        {
            if (Level >= IAPLogLevel.Warning) Debug.LogWarning(Prefix + message);
        }

        public static void Error(string message)
        {
            if (Level >= IAPLogLevel.Error) Debug.LogError(Prefix + message);
        }

        internal static void Exception(System.Exception exception, string context)
        {
            if (Level >= IAPLogLevel.Error)
            {
                Debug.LogError(Prefix + "Exception in " + context + " callback: " + exception);
            }
        }
    }
}
