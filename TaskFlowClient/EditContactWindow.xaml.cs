using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;

namespace TaskFlowClient;

public partial class EditContactWindow : Window
{
    public PhonebookWindow.Contact EditedContact { get; } = new();

    private readonly PhonebookWindow.Contact _original;

    public EditContactWindow(PhonebookWindow.Contact contact)
    {
        InitializeComponent();
        _original = contact;
        NameBox.Text = contact.Name;
        PhoneBox.Text = contact.Phone;
        SipNumberBox.Text = contact.SipNumber;
        NameBox.Focus();
        NameBox.SelectAll();
    }

    // В поле телефона — только цифры, +, скобки, дефис и пробел
    private void PhoneBox_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9\+\-\(\)\s]$");

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        string phone = PhoneBox.Text.Trim();
        string sip = SipNumberBox.Text.Trim();

        if (name.Length == 0)
        {
            MsgBox.Info("Введите имя контакта.", "Проверка");
            NameBox.Focus();
            return;
        }
        if (phone.Length == 0 && sip.Length == 0)
        {
            MsgBox.Info("Введите номер телефона или SIP-номер.", "Проверка");
            PhoneBox.Focus();
            return;
        }

        EditedContact.Id = _original.Id;
        EditedContact.Name = name;
        EditedContact.Phone = phone;
        EditedContact.SipNumber = sip;
        EditedContact.Email = _original.Email;
        EditedContact.Note = _original.Note;

        DialogResult = true;
    }
}
