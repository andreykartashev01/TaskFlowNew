using System;
using System.Windows;
using System.Windows.Threading;

namespace TaskFlowClient
{
    public partial class CallWindow : Window
    {
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private DateTime _started;

        public CallWindow(string number, bool incoming)
        {
            InitializeComponent();
            NumberText.Text = number;
            StatusText.Text = incoming ? "Входящий звонок" : "Вызов…";
            AnswerBtn.Visibility = incoming ? Visibility.Visible : Visibility.Collapsed;

            var svc = SipCallService.Instance;
            svc.StatusChanged += s => Dispatcher.BeginInvoke(() => StatusText.Text = s);
            svc.CallStarted += () => Dispatcher.BeginInvoke(() =>
            {
                StatusText.Text = "Соединено";
                _started = DateTime.Now;
                _timer.Start();
            });
            svc.CallEnded += () => Dispatcher.BeginInvoke(Close);

            _timer.Tick += (_, _) =>
                TimeText.Text = (DateTime.Now - _started).ToString(@"mm\:ss");

            Closed += (_, _) => _timer.Stop();
        }

        private void Answer_Click(object sender, RoutedEventArgs e)
        {
            AnswerBtn.Visibility = Visibility.Collapsed;
            StatusText.Text = "Соединение…";
            SipCallService.Instance.AnswerIncoming();
        }

        private void Hangup_Click(object sender, RoutedEventArgs e) =>
            SipCallService.Instance.Hangup();
    }
}
