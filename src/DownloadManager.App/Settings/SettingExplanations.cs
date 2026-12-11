namespace DownloadManager.App.Settings;

/// <summary>What a group of settings does, in plain words, shown behind its info button and searched by the settings search.</summary>
public sealed record SettingExplanation(string Title, string What, string Default, string Example, string? Caution = null)
{
    public string AllText => string.Join(' ', Title, What, Default, Example, Caution);
}

public static class SettingExplanations
{
    /// <summary>Keyed by the name of the settings section it explains.</summary>
    public static IReadOnlyDictionary<string, SettingExplanation> BySection { get; } = new Dictionary<string, SettingExplanation>
    {
        ["AccentSection"] = new("Accent",
            "The colour used for highlights, the selected item, progress bars and focus rings everywhere in the app.",
            "Teal.",
            "Pick amber to make progress bars and buttons warm yellow."),
        ["MotionSection"] = new("Motion",
            "Turns animations on or off: entrances, the celebration effects, the tour's pulse and the super confirmation's shake.",
            "On, unless Windows is set to show fewer animations.",
            "Turn it off if movement is distracting; everything still works and appears in place.",
            "Windows' own animation setting always wins: if Windows turns animations off, they stay off here too."),
        ["AttentionSection"] = new("Attention modes",
            "Five separate interface accommodations: Focus dims everything except the queue and the selected download; Low stimulation stops motion and pop-ups except warnings; Time awareness shows how long the app has been open and since anything changed; One thing at a time shows a next action you choose; Momentum quietly mentions waiting downloads that have not moved for a while.",
            "All off.",
            "Turn on only Time awareness to see 'Open 1 h 20 min · last change 12 min ago' at the bottom of the window.",
            "Nothing is hidden: dimmed parts work as usual and come back to full strength when you point at them. Momentum's 'Not now' keeps it quiet for an hour."),
        ["StartupSection"] = new("Startup and tray",
            "Whether the app starts when you sign in to Windows, whether it starts hidden in the notification area, and what closing the window does.",
            "Starts with Windows, hidden, and closing keeps it running in the notification area.",
            "Turn off 'Start with Windows' if you only download now and then.",
            "If closing does not keep the app running, closing the window stops running downloads after asking."),
        ["DownloadsSection"] = new("Downloads",
            "How many files download at once, how many connections each file uses, how many files may come from one host at a time, and a speed cap for the whole PC.",
            "4 at once, 4 chunks per file, no per-host limit, no speed cap.",
            "Set the cap to 5 MiB/s to leave room for video calls; a schedule or Brother Mode can tighten it further.",
            "Some hosts block or slow down many connections; lower the chunks or per-host number if downloads fail."),
        ["ExtractionSection"] = new("Extract archives",
            "Unpacks ZIP, 7z, RAR, TAR and GZip archives once every part has finished, trying each saved password in turn.",
            "On, into a folder named after the archive, keeping the archives.",
            "Turn on 'Delete archives after successful extraction' to save space once you trust the results.",
            "Deleted archives cannot be extracted again; they go only after a fully successful extraction."),
        ["FileExistsSection"] = new("If a file exists",
            "What happens when a new download would have the same name as a file already in its folder.",
            "Ask each time.",
            "Choose 'Keep both' to save the new file as name (2).ext without asking.",
            "'Overwrite' replaces the old file as soon as the download finishes."),
        ["SchedulerSection"] = new("Scheduler",
            "Timed actions: start or pause everything, or set the speed cap or the number of parallel downloads, daily, on weekdays or once.",
            "No entries.",
            "Add 'Every day 01:00 · Start all' and 'Every day 07:00 · Pause all' to download overnight only."),
        ["FolderWatchSection"] = new("Folder watch",
            "Watches a folder for .crawljob files, the format JDownloader uses, and adds their links. Processed files move to an 'added' subfolder.",
            "On, watching the folderwatch folder inside your download folder.",
            "Save a .crawljob from another tool into the folder and its links appear in the LinkGrabber.",
            "Jobs with autoStart=true start downloading without asking."),
        ["AboutSection"] = new("About and help",
            "The running version, the changelog, setup and the tour, notifications, the settings history, and exporting or importing settings.",
            "Not a setting.",
            "Use Settings history to undo a change you regret."),
        ["EventActionsSection"] = new("Event actions",
            "Runs a program, shows a notification or opens the folder when a download or package finishes, fails or is extracted, and decides when finished downloads leave the list.",
            "No actions; finished downloads stay in the list.",
            "Add 'Package finished · Open the folder' to see each finished package.",
            "A program you add runs with your Windows account's permissions; only add programs you trust."),
        ["ClickNLoadSection"] = new("Click'n'Load",
            "Listens on 127.0.0.1:9666, the address JDownloader uses, so websites with a Click'n'Load button can send their links here.",
            "On.",
            "Press a site's Click'n'Load button and its links appear in the LinkGrabber for review.",
            "Only this PC can reach the listener, and links never start without you."),
        ["FiltersSection"] = new("LinkGrabber filters",
            "Rules that leave matching links unchecked in the LinkGrabber, by name, address, host or size, with plain text or regular expressions.",
            "No rules.",
            "Use the 'Skip sample videos' preset to uncheck files named like sample.mkv."),
    };
}
