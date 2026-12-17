using System;
using DaysCounter2.Lang;

namespace DaysCounter2.Utils.Updates;

internal static class UpdateText
{
    internal static string Get(string key, params object[] values)
    {
        var format = Resources.ResourceManager.GetString("update_" + key, Resources.Culture)
            ?? throw new InvalidOperationException("Missing update string: " + key);
        return values.Length == 0 ? format : string.Format(Resources.Culture, format, values);
    }
}
