# Days Counter 2

> [中文使用说明](README-zhCN.md)

Days Counter 2 counts down to upcoming events and shows how much time has passed since earlier ones, down to the second. It runs on Windows, Linux, macOS, and Android.

![Screenshot](assets/screenshot.jpg)

## What's new in 2.4.0.20261217

* Keep separate event lists in [workspaces](#workspaces) and choose which ones to [sync across devices](#online-sync). Sync is optional and off by default.
* Use the app in seven more languages. German, Spanish, Persian, French, Hebrew, Indonesian, and Brazilian Portuguese bring the total to 16. The Hong Kong Traditional Chinese translation now uses Cantonese phrasing.
* Display dates in your [interface language](#displaying-dates) when using the Al-Hijri, Persian, or Hebrew calendar. Arabic and Persian interfaces also use local digits for countdowns, dates, settings, and event counts.
* On Android, past events now appear most recent first, just as they do on desktop. Both versions show target dates in gray and adjust text contrast to the event background.

## Usage

### Installation

Download the package for your device from [Releases](https://github.com/Ace-tyl/DaysCounter2/releases).

* **Windows** — Extract all files from the ZIP into one folder and open `DaysCounter2.exe`.
* **Linux** — Extract all files into one folder. In that folder, run `chmod +x DaysCounter2` and then `./DaysCounter2`.
* **macOS** — The **macOS-Universal** ZIP works on both Intel and Apple silicon Macs. Extract it and open `DaysCounter2.app`. Separate Intel and ARM packages are also available.
* **Android** — Download the APK and follow the [Android instructions](#android).

### Software updates

In builds with **Settings → Software Update**, the default is **Download automatically and ask before installing**. At startup, the app checks the latest stable GitHub release and downloads the package for your platform. You can choose **Only check for updates** or **Off** to stop automatic downloads.

* **Desktop** — Choose **Yes** to close the app and install immediately. Choose **No** to keep working and install when you close the app. To install sooner, click the version in the top right. Open the app again after installation.
* **Android** — Choose **Yes** to open the system installer, or **No** to open it when you press **Back** to exit from the main screen. Switching apps does not start an installation. Android may ask you to allow installs from this source. Confirm the update in the system installer.

The app checks the package size and SHA-256 digest against the GitHub release. Android also checks the package name, version code and signing certificate. Desktop updates require a writable installation folder. If verification or installation fails, use [Releases](https://github.com/Ace-tyl/DaysCounter2/releases) to update manually.

### Adding Events

Click **New**, enter a name, and set the event's date, time, and time zone. You can also choose a calendar and a custom color.

To repeat an event, check **Loop** and enter an interval. For example, choose 7 days for a weekly event or 1 year for a birthday. Once the scheduled time passes, the countdown advances to the next occurrence. Monthly and yearly repeats follow the event's calendar.

Click **Save** to add the event to the current workspace. Close the editor to discard your changes.

### Editing or Deleting Events

Select one event and click **Edit** to change it. To remove one or more events, select them, click **Delete**, and confirm. On desktop, selecting multiple events pauses the countdowns until you return to a single selection or clear the selection.

Changes are saved locally right away. In a synced workspace, deletions also reach other devices. Keep an [export](#exporting-and-importing-events) if you might need to restore an event.

### Event Date

New events start with the [display calendar](#displaying-dates) selected in Settings. You can change the **Calendar** for an individual event. When you edit an existing event, the editor uses its saved calendar.

The **Gregorian** option supports dates from 4713 BC to AD 9999.

* Through October 4, 1582, the app uses Julian rules, with a leap year every four years. It applies these rules even to dates before the introduction of the Julian calendar.
* October 15, 1582 follows October 4 directly. The editor skips October 5–14.
* From October 15, 1582 onward, the app uses Gregorian rules. Years divisible by 4 are leap years, except for century years unless they are divisible by 400.

For a year before AD 1, enter `0` for 1 BC, `-1` for 2 BC, and so on. For example, to record the unification of China in 221 BC, enter `-220` in **Year**. The editor shows a reminder when you enter a nonpositive year.

The **Chinese Lunisolar** calendar uses a built-in table of historical month starts and leap months from New Year in **715 BC** through the last day of the lunisolar year **1928**. Outside this interval, it applies modern rules using astronomical calculations adapted from [liujiawm/php-calendar](https://github.com/liujiawm/php-calendar). The calculations use UTC+08:00. You can set events in any time zone.

| Transition | Why this date was chosen |
|---|---|
| January 28, 715 BC (Julian, enter `-714` for the year) | The [reconstructed calendar of Lu](https://ytliu0.github.io/ChineseCalendar/chunqiu.html) begins in 722 BC. For the first seven years, its New Year falls about a month earlier than the modern calculation. The first New Year’s Day they agree on is in 715 BC, so the table can start with a complete year. |
| February 10, 1929 (Gregorian) | In 1929, calendar makers switched from Beijing local mean time to mean time at 120° east, matching the modern offset of UTC+08:00. Both methods agree on New Year’s Day, so the app resumes astronomical calculations that day. |

The table is derived from [Y. T. Liu’s ChineseCalendar](https://github.com/ytliu0/ChineseCalendar) (GPL-3.0). [Historical reconstructions](https://ytliu0.github.io/ChineseCalendar/computation.html) are uncertain, and different states sometimes used different calendars. For the Spring and Autumn and Warring States periods, the app follows Lu’s calendar. For example, December 29, 697 BC (Julian) was already New Year’s Day of 696 BC in Lu. Where reforms skipped or repeated month names or shifted the start of the year, the app keeps the recorded month starts and fits them into twelve regular months and at most one leap month. Some month labels therefore differ from historical records. The table preserves unusual month lengths, including the 28-day twelfth month of AD 236 under the Wei dynasty.

**Upgrading from an older version** preserves the original Chinese lunisolar year, month (including leap months), day, time and time zone. The corresponding Western date may change. If the historical table has no matching date, such as day 30 of a 29-day month, the app keeps the Western date and shows the old and new lunisolar dates once per device. This also applies to older events you import or sync.

When you select this calendar in the event editor, the year label shows its name in the 60-year cycle, such as 丙午 (Bing-Wu) for 2026. In a year with a leap month (闰月), enter `0` for that month. Dates outside 1000 BC to AD 3000 are estimates and may be less accurate.

The **Al-Hijri** option uses Saudi Arabia's Umm al-Qura calendar. The event editor and recurring events use the published .NET table and estimate dates outside it.

The **Persian** option uses the Solar Hijri calendar. The app calculates the start of the year from the March equinox using Iran's standard offset (UTC+03:30). Enter `1` for both month and day to set an event on Nowruz. The first six months have 31 days, the next five have 30, and the last month has 29 days in a common year or 30 in a leap year.

The **Hebrew** option uses the civil month order, with Tishrei as month `1`. Common years have 12 months, with Adar as month `6`. Leap years have 13 months, with Adar I as month `6` and Adar II as month `7`. The editor adjusts the available months and days when you change the year.

The **Indian National** option uses the Saka era. Set both month and day to `1` for New Year's Day. Add 78 to the Saka year to find the Gregorian year in which it begins. For example, 1 Chaitra 1948 falls on March 22, 2026.

Under the [India Meteorological Department's calendar rules](https://packolkata.imd.gov.in/panchang/en/explanation), Chaitra begins on March 22 and lasts 30 days in common years. In Gregorian leap years it begins on March 21 and lasts 31 days. Months 2 through 6 have 31 days each and months 7 through 12 have 30. The app extends these rules to dates before the calendar's adoption in 1957, using Gregorian leap years throughout. Year `0` represents the year before Saka year 1.

The **Ethiopian** calendar has 13 months every year. The first 12 months have 30 days each. Month 13 (Pagumen) has 5 days in common years and 6 days in leap years. Leap years occur every four years, including Ethiopian year 2019. For example, `2019-13-06` falls on September 11, 2027 in the Gregorian calendar. The following day is Ethiopian New Year's Day, `2020-01-01`. Year `0` is the year before Ethiopian year 1.

Monthly intervals count Pagumen as a full month. An event that repeats on the 30th falls on the last day of Pagumen, then returns to the 30th of the first month of the next year. Enter the time and time zone as you would for any other calendar.

Existing events open as before. If you sync a workspace, make sure every device supports the Indian National or Ethiopian calendar before creating events with it.

### Displaying Dates

Under **Settings → Date Time Format**, choose **Gregorian**, **Chinese Lunisolar**, **Al-Hijri**, **Persian**, **Hebrew**, **Indian National**, or **Ethiopian**. This controls how the current time and target dates appear. The event's saved date, time zone, and repeat schedule stay the same.

Click or tap **Date Time Format** to open the built-in guide. Its tables show each format, its meaning and a result you can copy. The examples use the local time when you opened the guide. Use the calendar menu at the top to compare the same instant across calendars without changing your settings. Leap months and years before an era have their own examples.

**Preview** shows the current date and time as you change the format, calendar, or language. If the format is invalid, correct it or choose **Default** before saving.

The app uses your interface language for month and weekday names. Enter `F` for a full date with the time, `D` for a long date, or a custom pattern such as `yyyy-MM-dd HH:mm:ss` (the default). For example, with Simplified Chinese and **Al-Hijri** selected, `yyyy年M月d日 dddd` displays December 16, 2026 as `1448年7月7日 星期三`. The Hebrew interface uses traditional Hebrew numerals for dates covered by the .NET Hebrew calendar.

The app can display dates before AD 1 and dates beyond the built-in .NET calendar tables. The same Julian and Gregorian rules apply as in the event editor. Some distant dates are estimates.

* For 1046 BC, `yyyy` displays `-1045` and `YYYY` displays `1046`. Use `YYYY gg` to include the era. In English, a year before the Hijra is marked `B.H.` in both the Al-Hijri and Persian calendars.
* A single `Y` still displays the year and month. Use `%Y` for just the year within its era, without padding.
* In the Al-Hijri, Persian, Hebrew, Indian National, and Ethiopian calendars, `D`, `f`, `F`, `M`/`m` and `Y`/`y` use the full month name in your interface language. In a custom pattern, use `MMMM` for the full name or `MMM` for the local short form, which can be numeric. For example, in Simplified Chinese, `yyyy年MMMMd日` displays the Al-Hijri date above as `1448年赖哲卜月7日`.
* Standard Persian date formats omit the era for years 1 and later. Use `gg` in a custom pattern to show it explicitly.
* Chinese lunisolar dates automatically mark leap months. For example, in Simplified Chinese, `yyyy年M月d日` displays March 22, 2023 as `2023年闰2月1日`. Use `MMM` or `MMMM` for the traditional month name, `闰二月`.
* In the Chinese, Japanese and Korean interfaces, the Chinese lunisolar calendar uses traditional day names for `D` and `DD` within a pattern. For example, `MMMDD` shows `正月初一` in Simplified Chinese on February 17, 2026. Use `%D` for the day alone. A standalone `D` still displays the long date.
* For the same date, `C` gives the heavenly stem `丙`, `CC` the earthly branch `午`, `CCC` the pair `丙午`, and `CCCC` the pair with its zodiac animal `丙午马`. These fields are empty in other calendars. In Chinese, Japanese and Korean, the lunisolar formats `D`, `f` and `F` include the lunar year, stem and branch, and traditional month and day. In Simplified Chinese, `F` displays `2026年（丙午）正月初一 星期二 13:05:09`, `M`/`m` gives `正月初一`, and `Y`/`y` gives `2026年（丙午）正月`.

### Searching for Events

Type part of an event name in the search box. Search ignores case and tries a literal match first. You can also use [regular expressions](https://en.wikipedia.org/wiki/Regular_expression). For example, `^\d` finds names that begin with a digit. Select **×** to clear the search. Very long, invalid, or slow expressions fall back to literal matching.

### Exporting and Importing Events

**Export** saves the selected events to a `.dc2e` file. With nothing selected, it exports every event visible in the list. **Clear the search box and deselect all events to export every event in the workspace.** Exports use the original file format (format 1) and contain readable event data. They leave out sync addresses, keys, and deletion history.

**Import** adds events from a format 1 or format 2 file to the current workspace. It skips event IDs (UUIDs) already in the list and ignores the file's deletions and sync settings. Saving an edit gives an event a new UUID, so importing an older copy can bring back the earlier version as a separate event.

**Opening a file directly** on desktop creates a separate workspace labeled **File:** followed by the full path. Edits go back to that file. You can switch to a local workspace in **Settings → Current Workspace**.

> Only open trusted files directly. A format 2 file can contain sync addresses and keys, and opening it can start syncing automatically. To copy events from someone else's file, use **Import**.

### Viewing an Event Countdown

On desktop, double-click an event in the list to open its own countdown window. The window shows the event name, target date and time, and the time remaining or elapsed in days, hours, minutes, and seconds. The timer updates every second, and the text scales when you resize the window. Click **Close Window** to return to the event list.

### Workspaces

A workspace has its own event list and sync addresses. For example, you can sync a family calendar between your phone and computer while keeping a work calendar on your computer only.

1. Open **Settings** (on Android, **Actions → Settings**).
2. Under **Current Workspace**, choose **Edit Workspaces → New**. Enter a unique name and choose **Confirm**.
3. Close the workspace editor, select the new workspace from the list, and choose **Save Settings**.

To switch lists, click or tap the workspace name on the main screen, then choose a workspace. A check mark identifies the current one. Switching clears the search and selection. You can also switch through **Settings → Current Workspace**.

**Edit Workspaces → Delete** removes the selected local workspace and its events after confirmation. It leaves online pages intact. The default **Days Counter 2** workspace cannot be deleted.

If the default workspace still uses format 1, the app creates `days_counter_database.json.format1.bak` alongside the database on startup. The next change saves the workspace in format 2, which tracks the last change, deleted event IDs, and any sync addresses and keys.

### Online Sync

#### Connect two devices

1. On the device with your events, open **Settings**, select the desired **Current Workspace**, and choose **Online Sync → New**.
2. Choose **Jian.la**, **Rentry**, or **note.ms**. Enter a distinctive, case-sensitive **Page Name** of at least 4 characters and a **Page Password** of at least 8 characters. Choose a password different from the page name. The app generates the web address from the site and page name.
3. Choose **Confirm** to check the page. Back in **Online Sync Addresses**, choose **Save** and wait for **Up to date**. Close the list and choose **Save Settings**.
4. On the second device, start with an empty workspace if you want to keep its existing events separate. Repeat the steps using the **same website, page name, and password**. The local workspace names can differ.

If you see **Page already in use**, choose a different page name. If you see **Incorrect password** when connecting a second device, check the site, spelling, capitalization, and password against the first device.

The active workspace syncs when you open it and after you add, edit, delete, or import events. While the main screen is open, the app also checks about once a minute, gradually slowing to about once every five minutes when nothing changes or checks keep failing.

To sync immediately, click or tap the sync status on the main screen. After all addresses sync successfully, the status shows the local completion time for that workspace. You can also choose **Save** in **Online Sync Addresses** to sync.

#### Check sync status and resolve conflicts

You can add several addresses to one workspace. Each receives an encrypted copy of the same event list. Check the main screen for the overall status or open **Online Sync** to inspect each address.

| Status          | Meaning                                                                                       |
| --------------- | --------------------------------------------------------------------------------------------- |
| **Up to date**  | The page has the latest data.                                                                 |
| **Out of date** | The page needs an update. Check again after the next sync.                                    |
| **Read failed** | The app could not read or decrypt the page. It skips that page and continues with the others. |

The app can merge independent additions automatically. For example, if you add a birthday on your phone and a trip on your computer while offline, both events can appear on both devices after syncing.

If **Resolve Sync Conflict** opens, select a version to review the proposed additions and removals, the selected event list, or the merged list. **Export Selected Version (.dc2e)** saves a copy before you decide. Choose **Merge with Current Workspace** to review and confirm the merge. Deleted IDs stay deleted. If both devices edited the same event, you may see both revisions in the merged list.

When several versions need review, the app saves all merges together after the last confirmation. Closing the window earlier discards the pending merges.

#### Disconnect a device or clear a page

In **Online Sync**, select an address and choose **Delete**. Confirming removes the address from this workspace immediately. Choose **No** at the next prompt to keep the page for other devices.

To remove the online copy, disconnect the other devices first so they cannot upload it again. On the last device, choose **Yes** when asked to clear the page, enter the original **Page Password**, and choose **Clear page**.

#### What gets stored

Days Counter 2 derives a key from your page password with Argon2id and encrypts the events, timestamp, and deleted IDs with AES-GCM before uploading them. The online copy excludes sync addresses and keys. The app derives a separate site password for Jian.la or edit code for Rentry. On note.ms, anyone with the URL can change or erase the encrypted text.

**Keep workspace files private.** They contain readable events and the derived sync keys. The app does not save the original page password, so keep it for connecting another device or clearing a page. Use **Export** to share events and keep an independent backup in case a site becomes unavailable.

### Customization

Open **Settings** to change these options. Choose **Default** beside a setting to reset it, then **Save Settings** to apply your changes. The interface language, text direction, and font change immediately when you save on desktop and Android.

* **Language** sets the interface language. English (United States) is the default.

  * English (United States)
  * Simplified Chinese (Chinese Mainland)
  * Arabic (Saudi Arabia)
  * German (Germany)
  * Spanish (Spain)
  * Persian (Iran)
  * French (France)
  * Hebrew (Israel)
  * Indonesian (Indonesia)
  * Japanese (Japan)
  * Korean (Republic of Korea)
  * Portuguese (Brazil)
  * Russian (Russia)
  * Swedish (Sweden)
  * Traditional Chinese (Hong Kong SAR)
  * Traditional Chinese (Chinese Taiwan)

* **Display Font** lets you choose a font installed on your device.

* **Current Workspace** selects the active [event list](#workspaces) and gives you access to its [sync addresses](#online-sync).

* **Background Color** sets the colors for **Future** (default `#66CCFF`), **Past** (default `#EE0000`), and **Distant** (default transparent) events. The first two default to an opacity of 160 out of 255. An event's custom color blends over this background.

* **Background Gradient** controls how the color fades toward **Distant** over the selected **Range (Days)**. Choose **Logarithm** (default), **Linear**, or **Disabled**. The default range is 1 to 1,000 days.

* **Show Destination Time** controls which events show their target date in the list. Choose **Always** (default), **Future Events Only**, or **None**.

* **Date Time Format** sets the [display calendar and date format](#displaying-dates).

## Android

Download the Android APK from [Releases](https://github.com/Ace-tyl/DaysCounter2/releases) on a device running Android 8.0 or later. Open the file to install it. If Android prompts you, allow the app you opened the APK from to install it.

* **Add an event.** Tap **Actions** at the bottom of the event list, then **New**. Enter a name, choose a calendar, and set the date, time, and time zone. The time zone picker shows UTC offsets. You can also set a repeat interval or an event color. Tap **Save** when finished.
* **View a countdown.** With no events selected, tap an event to open its details. Tap **Close Window** to return to the list or **Edit** to change the event.
* **Select, edit, or delete events.** Touch and hold an event to enter selection mode. Tap or hold an event to toggle its selection. Open **Actions** and choose **Edit** with one event selected, or **Delete** to remove the selected events after confirmation. The list countdowns pause while any event is selected. Tap **Done**, deselect all events, or use Android's Back control to resume them.
* **Import or export events.** Choose **Import** or **Export** from **Actions**, then use Android's file picker to open or save a `.dc2e` file. These files also work with the desktop app. If nothing is selected, **Export** includes the events currently shown by the search filter.
* **Change settings.** Open **Actions → Settings** to change the language, date format and display calendar, event colors, or font. Tap **Default** beside a setting to reset it, then **Save Settings** to apply your changes.
* **Sync with a computer or another phone.** Go to **Actions → Settings → Current Workspace** and follow [Connect two devices](#connect-two-devices). Return to the main screen to resume automatic checks after the app has been in the background.

## Credits

Days Counter 2 is built with [.NET 8](https://dotnet.microsoft.com/) and [Avalonia UI](https://avaloniaui.net/).

* [Costura.Fody](https://github.com/Fody/Costura)
* [MessageBox.Avalonia](https://github.com/CreateLab/MessageBox.Avalonia)
* [AvaloniaColorPicker](https://github.com/arklumpus/AvaloniaColorPicker)
* [Konscious.Security.Cryptography.Argon2](https://github.com/kmaragon/Konscious.Security.Cryptography)

The icon of the software is [Astesia](https://arknights.wiki.gg/wiki/Astesia) from [Arknights](https://www.arknights.global/) (modified since version 2.3).
