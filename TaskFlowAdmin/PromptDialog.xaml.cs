using System.Windows;

namespace TaskFlowAdmin;

public partial class PromptDialog : Window
{
    public string Answer => AnswerBox.Text;

    public PromptDialog(string title, string label, string initial)
    {
        InitializeComponent();
        Title = title;
        LabelText.Text = label;
        AnswerBox.Text = initial;
        AnswerBox.SelectAll();
        AnswerBox.Focus();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e) =>
        DialogResult = true;
}
