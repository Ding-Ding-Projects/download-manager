using System.Windows;
using System.Windows.Input;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Dialogs;

/// <summary>Asks for one value, checks it with the given validator, and only closes when it is valid.</summary>
public partial class TextPromptDialog : Window
{
    private readonly Func<string, string?> _validate;

    public TextPromptDialog(string title, string hint, string value, string okLabel, Func<string, string?> validate)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        Title = title;
        TitleText.Text = title;
        HintText.Text = hint;
        ValueBox.Text = value;
        OkButton.Content = okLabel;
        _validate = validate;
        Loaded += (_, _) =>
        {
            ValueBox.Focus();
            // Select the name without its extension, as File Explorer does.
            var dot = value.LastIndexOf('.');
            if (dot > 0) ValueBox.Select(0, dot); else ValueBox.SelectAll();
        };
    }

    public string Value => ValueBox.Text.Trim();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_validate(Value) is { } problem)
        {
            ErrorText.Text = problem;
            ErrorText.Visibility = Visibility.Visible;
            Motion.Shake(ValueBox);
            return;
        }
        DialogResult = true;
    }

    private void ValueBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Ok_Click(sender, e);
    }
}
