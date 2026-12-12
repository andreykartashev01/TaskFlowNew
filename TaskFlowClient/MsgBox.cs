using System.Windows;

namespace TaskFlowClient;

public static class MsgBox
{
    public static void Info(string title, string message)
    {
        new MessageBoxWindow(title, message).ShowDialog();
    }

    public static bool Confirm(string title, string message)
    {
        var w = new MessageBoxWindow(title, message, question: true);
        w.ShowDialog();
        return w.Result == MsgBoxResult.Yes;
    }
}
