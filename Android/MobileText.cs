using System;
using DaysCounter2.Lang;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

internal static class MobileText
{
    internal static string Cancel => WorkspaceText.Get("Cancel");
    internal static string Back => Get(nameof(Back));
    internal static string Actions => Get(nameof(Actions));
    internal static string Done => Get(nameof(Done));
    internal static string NoEvents => Get(nameof(NoEvents));
    internal static string FileError => WorkspaceText.Get("FileError");

    private static string Get(string key) =>
        Resources.ResourceManager.GetString("mobile_" + key, Resources.Culture)
            ?? throw new InvalidOperationException("Missing mobile string: " + key);
}
