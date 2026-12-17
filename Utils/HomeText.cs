using System;
using DaysCounter2.Lang;

namespace DaysCounter2.Utils;

internal static class HomeText
{
    internal static string Get(string key)
    {
        var name = key == "noEvents" ? "mobile_NoEvents" : "ui_" + key;
        return Resources.ResourceManager.GetString(name, Resources.Culture)
            ?? throw new InvalidOperationException("Missing home string: " + key);
    }
}
