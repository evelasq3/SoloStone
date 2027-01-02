using System;
using System.Collections.Generic;

internal static class LocalOptionsRecovery
{
    private static HashSet<string> unsupportedKeys;
    internal static Action<string> OnFault;

    internal static bool IsSupportedOptionType(Type type) =>
        type == typeof(bool) || type == typeof(int) || type == typeof(long)
        || type == typeof(ulong) || type == typeof(float) || type == typeof(string);

    internal static void ConfigureUnsupportedKeys(IEnumerable<string> keys)
    {
        if (keys == null) { unsupportedKeys = null; return; }
        var next = new HashSet<string>(StringComparer.Ordinal);
        foreach (string key in keys)
            if (!string.IsNullOrWhiteSpace(key))
                next.Add(key.Trim());
        unsupportedKeys = next.Count == 0 ? null : next;
    }

    // LoadAllLines already skips blank lines. Keep their positions for native diagnostics.
    internal static void SkipMalformedOptionLines(ref string[] __0)
    {
        if (__0 == null) return;
        var lines = __0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i]?.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#", StringComparison.Ordinal)
                || HasOptionAssignment(line)) continue;
            if (ReferenceEquals(__0, lines)) __0 = (string[])lines.Clone();
            __0[i] = string.Empty;
        }
    }

    // Also runs as the prefix on LocalOptions.SetByLine: rejects malformed lines and known Option enum
    // keys that lack a supported OptionDataTables.s_typeMap entry (which would throw KeyNotFoundException
    // in LocalOptions.LoadLine and hang PreInitialization on a black screen, #588).
    internal static bool HasOptionAssignment(string __0)
    {
        int separator = __0?.IndexOf('=') ?? -1;
        if (separator <= 0) return false;
        string key = __0.Substring(0, separator).Trim();
        if (key.Length == 0 || string.IsNullOrWhiteSpace(__0.Substring(separator + 1))) return false;
        var blocked = unsupportedKeys;
        return blocked == null || !blocked.Contains(key);
    }

    // Finalizer on LocalOptions.LoadAllLines: prevents any unexpected LoadLine exception from aborting
    // HearthstoneApplication.PreInitialization() before Splash/PreloadScreen (#588).
    internal static Exception RecoverLoadAllLinesException(Exception __exception, ref bool __result)
    {
        if (__exception == null || __exception is OutOfMemoryException) return __exception;
        OnFault?.Invoke("LOCAL_OPTIONS_LOAD_RECOVERED " + __exception.GetType().Name + ": " + __exception.Message);
        __result = true;
        return null;
    }
}
