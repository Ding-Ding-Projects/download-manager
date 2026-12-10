using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DownloadManager.Core.Text;

namespace DownloadManager.App.RegexTools;

public sealed record RegexBlock(string Insert, string Label, string Meaning, int CaretBack = 0);

public sealed record RegexBlockGroup(string Name, IReadOnlyList<RegexBlock> Blocks);

/// <summary>
/// The builder that opens beside one search field. The pattern box and the field stay in step both ways: typing in
/// either updates the other, and the field's regex switch is turned on while a pattern is being built.
/// </summary>
public partial class RegexBuilderPanel : UserControl
{
    public static readonly IReadOnlyList<RegexBlockGroup> AllBlocks =
    [
        new("Characters",
        [
            new(".", "any character", "Any character except a line break"),
            new(@"\d", "digit", "0 to 9 and other Unicode digits"),
            new(@"\w", "word character", "A letter, digit or underscore"),
            new(@"\s", "white space", "A space, tab or line break"),
            new(@"\D", "not a digit", "Any character except a digit"),
            new(@"\W", "not a word character", "Any character except a letter, digit or underscore"),
            new(@"\S", "not white space", "Any character except white space"),
            new(@"\p{L}", "any letter", "A letter in any language"),
            new(@"\p{N}", "any number", "A number character in any script"),
            new(@"é", "Unicode code point", "Replace the four hexadecimal digits with the code point you need"),
            new(@"\t", "tab", "A tab character")
        ]),
        new("Sets",
        [
            new("[]", "one of these", "Type the allowed characters inside the brackets", 1),
            new("[^]", "none of these", "Type the characters that must not appear", 1),
            new("[a-z]", "range", "Any character from a to z"),
            new("[0-9a-f]", "hexadecimal digit", "0 to 9 or a to f"),
            new("[a-z-[aeiou]]", "subtract a set", "Letters a to z except vowels (.NET set subtraction)")
        ]),
        new("Where",
        [
            new("^", "start", "The start of the text, or of a line in multiline mode"),
            new("$", "end", "The end of the text, or of a line in multiline mode"),
            new(@"\b", "word boundary", "Between a word character and something else"),
            new(@"\B", "not a word boundary", "Anywhere that is not a word boundary"),
            new(@"\A", "very start", "The very start of the text, even in multiline mode"),
            new(@"\z", "very end", "The very end of the text")
        ]),
        new("Groups",
        [
            new("()", "capture", "Captures what it matches as a numbered group", 1),
            new("(?:)", "group without capture", "Groups without capturing", 1),
            new("(?<name>)", "named capture", "Captures as a group you name; change name", 1),
            new("(?>)", "atomic group", "Never gives back characters once matched; stops runaway backtracking", 1),
            new("|", "or", "The part before or the part after"),
            new(@"\1", "same as group 1", "The same text group 1 matched"),
            new(@"\k<name>", "same as named group", "The same text the named group matched"),
            new("(?(name)yes|no)", "condition", "Matches yes if the named group matched, otherwise no")
        ]),
        new("Repeat",
        [
            new("*", "zero or more", "As many as possible"),
            new("+", "one or more", "As many as possible"),
            new("?", "optional", "Zero or one"),
            new("{3}", "exactly n", "Change 3 to the count you need"),
            new("{2,5}", "between", "From 2 to 5 times"),
            new("{2,}", "at least", "2 or more times"),
            new("*?", "zero or more, lazy", "As few as possible"),
            new("+?", "one or more, lazy", "As few as possible")
        ]),
        new("Look around",
        [
            new("(?=)", "followed by", "The text ahead must match, without taking it", 1),
            new("(?!)", "not followed by", "The text ahead must not match", 1),
            new("(?<=)", "preceded by", "The text before must match", 1),
            new("(?<!)", "not preceded by", "The text before must not match", 1)
        ]),
        new("Download examples",
        [
            new(@"\.(mp4|mkv|webm)$", "video files", "Names ending in .mp4, .mkv or .webm"),
            new(@"\.part\d+\.rar$", "multi-part archive", "Names like name.part1.rar"),
            new(@"^https?://(www\.)?example\.com/", "one website", "Addresses on example.com; change the host"),
            new(@"\b\d{3,4}p\b", "video quality", "720p, 1080p, 2160p and so on")
        ])
    ];

    private readonly RegexBuilderBinding _binding;
    private bool _syncing;

    internal RegexBuilderPanel(RegexBuilderBinding binding)
    {
        InitializeComponent();
        _binding = binding;
        EngineText.Text = RegexInspector.EngineName;
        EngineText.ToolTip = RegexInspector.EngineName + ". Every search in this app uses this engine, with a time limit on each match.";
        foreach (var (letter, name, meaning) in RegexInspector.InlineOptions)
        {
            var box = new CheckBox { Content = name, Tag = letter, ToolTip = meaning, Margin = new Thickness(0, 0, 14, 4) };
            box.Click += Option_Click;
            OptionPanel.Children.Add(box);
        }
        TokenGroups.ItemsSource = AllBlocks;
        Load();
    }

    internal void Load()
    {
        _syncing = true;
        PatternBox.Text = _binding.Field.Text;
        _syncing = false;
        Refresh();
        RefreshSaved();
    }

    internal void FocusPattern()
    {
        PatternBox.Focus();
        PatternBox.CaretIndex = PatternBox.Text.Length;
    }

    private void Refresh()
    {
        var pattern = PatternBox.Text;
        var (on, off, _) = RegexInspector.SplitOptions(pattern);
        foreach (CheckBox box in OptionPanel.Children)
        {
            var letter = (char)box.Tag;
            box.IsChecked = letter == 'i' ? !off.Contains('i') : on.Contains(letter);
        }
        var error = pattern.Length == 0 ? null : RegexInspector.Validate(pattern);
        ErrorText.Text = error is null ? string.Empty : "Not a valid pattern: " + error;
        ErrorText.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
        RiskList.ItemsSource = error is null ? RegexInspector.Risks(pattern) : Array.Empty<string>();
        TokenList.ItemsSource = RegexInspector.Explain(pattern);
        RunTest();
    }

    private void RunTest()
    {
        var pattern = PatternBox.Text;
        if (SampleBox.Text.Length == 0 || pattern.Length == 0)
        {
            TestSummary.Text = "Type some sample text above to see what matches.";
            MatchList.ItemsSource = null;
            return;
        }
        var replacement = ReplaceBox.Text.Length > 0 ? ReplaceBox.Text : null;
        var result = RegexInspector.Test(pattern, SampleBox.Text, replacement);
        if (result.Error is { } error)
        {
            TestSummary.Text = "The pattern is not valid, so nothing was tested.";
            MatchList.ItemsSource = null;
            return;
        }
        var zeroWidth = result.Matches.Count(match => match.Length == 0);
        var summary = result.Matches.Count switch
        {
            0 => "No match.",
            1 => "1 match",
            _ => $"{result.Matches.Count}{(result.Matches.Count >= RegexInspector.MaxMatches ? "+" : "")} matches"
        };
        if (zeroWidth > 0) summary += $", {zeroWidth} of them empty (zero-width)";
        summary += $" · {result.Elapsed.TotalMilliseconds.ToString("0.###", CultureInfo.CurrentCulture)} ms";
        if (result.TimedOut) summary += $" · stopped after {RegexInspector.MatchTimeout.TotalMilliseconds} ms: this pattern backtracks too much on this text";
        if (result.Truncated) summary += $" · only the first {RegexInspector.MaxSampleLength:N0} characters were tested";
        if (result.Replaced is { } replaced) summary += Environment.NewLine + "After replace: " + (replaced.Length > 400 ? replaced[..400] + "…" : replaced);
        TestSummary.Text = summary;
        MatchList.ItemsSource = result.Matches.Select((match, index) => new
        {
            Number = index + 1,
            At = $"{match.Index}–{match.Index + match.Length}",
            Value = match.Length == 0 ? "(empty)" : match.Value,
            Groups = string.Join("  ", match.Groups.Select(group => $"{group.Name}={(group.Success ? group.Value : "—")}"))
        }).ToList();
    }

    private void Pattern_Changed(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        _binding.Apply(PatternBox.Text);
        Refresh();
    }

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        var (on, off, body) = RegexInspector.SplitOptions(PatternBox.Text);
        foreach (CheckBox box in OptionPanel.Children)
        {
            var letter = (char)box.Tag;
            on.Remove(letter);
            off.Remove(letter);
            if (letter == 'i')
            {
                if (box.IsChecked != true) off.Add('i');
            }
            else if (box.IsChecked == true) on.Add(letter);
        }
        Replace(RegexInspector.JoinOptions(on, off, body));
    }

    private void Replace(string pattern, int? caret = null)
    {
        PatternBox.Text = pattern;
        PatternBox.CaretIndex = caret ?? pattern.Length;
        PatternBox.Focus();
    }

    private void Insert(string text, int caretBack)
    {
        var start = PatternBox.SelectionStart;
        var selected = PatternBox.SelectedText;
        string pattern;
        int caret;
        if (caretBack > 0 && selected.Length > 0)
        {
            // Wrap the selection: the selected text goes where the caret would have been.
            var split = text.Length - caretBack;
            pattern = PatternBox.Text.Remove(start, selected.Length).Insert(start, text[..split] + selected + text[split..]);
            caret = start + split + selected.Length + caretBack;
        }
        else
        {
            pattern = PatternBox.Text.Remove(start, selected.Length).Insert(start, text);
            caret = start + text.Length - caretBack;
        }
        Replace(pattern, caret);
    }

    private void Block_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RegexBlock block) Insert(block.Insert, block.CaretBack);
    }

    private void InsertLiteral_Click(object sender, RoutedEventArgs e)
    {
        if (TokenSearch.Text.Length > 0) Insert(System.Text.RegularExpressions.Regex.Escape(TokenSearch.Text), 0);
    }

    private void TokenSearch_Changed(object sender, TextChangedEventArgs e)
    {
        var query = TokenSearch.Text.Trim();
        TokenGroups.ItemsSource = query.Length == 0
            ? AllBlocks
            : AllBlocks.Select(group => group with
            {
                Blocks = group.Blocks.Where(block => block.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                                     block.Insert.Contains(query, StringComparison.Ordinal) ||
                                                     block.Meaning.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList()
            }).Where(group => group.Blocks.Count > 0).ToList();
    }

    private void Sample_Changed(object sender, TextChangedEventArgs e) => RunTest();

    private void RefreshSaved()
    {
        var query = SavedSearch.Text.Trim();
        SavedList.ItemsSource = RegexHistoryStore.Instance.For(_binding.Key)
            .Where(entry => query.Length == 0 || entry.Pattern.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void SavedSearch_Changed(object sender, TextChangedEventArgs e) => RefreshSaved();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (PatternBox.Text.Length == 0) return;
        RegexHistoryStore.Instance.Save(_binding.Key, PatternBox.Text);
        RefreshSaved();
    }

    private void UseSaved()
    {
        if (SavedList.SelectedItem is RegexHistoryEntry entry) Replace(entry.Pattern);
    }

    private void Saved_DoubleClick(object sender, MouseButtonEventArgs e) => UseSaved();

    private void Saved_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { UseSaved(); e.Handled = true; }
        else if (e.Key == Key.Delete && SavedList.SelectedItem is RegexHistoryEntry { Saved: true } entry)
        {
            RegexHistoryStore.Instance.Forget(_binding.Key, entry.Pattern);
            RefreshSaved();
            e.Handled = true;
        }
    }

    private void CopyText(string text)
    {
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.COMException) { }
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => CopyText(PatternBox.Text);
    private void CopyCSharp_Click(object sender, RoutedEventArgs e) => CopyText(RegexInspector.AsCSharp(PatternBox.Text));
    private void CopyJavaScript_Click(object sender, RoutedEventArgs e) => CopyText(RegexInspector.AsJavaScript(PatternBox.Text));

    private void PlainText_Click(object sender, RoutedEventArgs e) => _binding.Close(plainText: true);

    private void Done_Click(object sender, RoutedEventArgs e) => _binding.Close(plainText: false);

    private void Panel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _binding.Close(plainText: false);
            e.Handled = true;
        }
    }
}
