using System;
using DaysCounter2.Lang;

namespace DaysCounter2.Utils;

internal static class WorkspaceText
{
    internal static string Get(string key, params object[] values)
    {
        var format = Resources.ResourceManager.GetString("workspace_" + key, Resources.Culture)
            ?? throw new InvalidOperationException("Missing workspace string: " + key);
        return values.Length == 0 ? format : string.Format(Resources.Culture, format, values);
    }
}
