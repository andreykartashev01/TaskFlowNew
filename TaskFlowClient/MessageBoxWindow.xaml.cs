using System.Windows;

namespace TaskFlowClient;

public enum MsgBoxResult
{
    Ok,
    Yes,
    No
}

public partial class MessageBoxWindow : Window
{
    public MsgBoxResult Result { get; private set; } = MsgBoxResult.Ok;

    public MessageBoxWindow(string title, string message)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        IconText.Text = "!"; // Info — по умолчанию
    }

    public MessageBoxWindow(string title, string message, bool question)
        : this(title, message)
    {
        if (question)
        {
            IconText.Text = "?";
            OkButton.Visibility = Visibility.Collapsed;
            YesButton.Visibility = Visibility.Visible;
            NoButton.Visibility = Visibility.Visible;
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MsgBoxResult.Ok;
        DialogResult = true;
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MsgBoxResult.Yes;
        DialogResult = true;
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MsgBoxResult.No;
        DialogResult = true;
    }
}
