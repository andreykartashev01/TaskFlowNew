using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace TaskFlowClient;

public partial class PhonebookWindow : Window
{
    public class Contact
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Note { get; set; } = "";
        public string SipNumber { get; set; } = "";
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly string userLogin;

    private List<Contact> contacts = new();

    private string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TaskFlow", $"phonebook_{userLogin}.json");

    public PhonebookWindow(string userLogin)
    {
        InitializeComponent();
        this.userLogin = userLogin;
        Loaded += (_, _) => LoadContacts();
    }

    private void LoadContacts()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                contacts = JsonSerializer.Deserialize<List<Contact>>(json)
                           ?? new List<Contact>();

                foreach (var c in contacts)
                    if (string.IsNullOrEmpty(c.Id))
                        c.Id = Guid.NewGuid().ToString();
            }
            else
            {
                contacts = new List<Contact>();
            }
        }
        catch (Exception ex)
        {
            contacts = new List<Contact>();
            SetStatus("Не удалось прочитать справочник: " + ex.Message, true);
        }

        ContactsList.ItemsSource = contacts.OrderBy(c => c.Name).ToList();
        SetStatus($"Контактов: {contacts.Count}.", false);
    }

    private void SaveContacts()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(contacts, Indented));
    }

    private void ContactsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ContactsList.SelectedItem is Contact c)
        {
            // В поле набора подставляем SIP-номер, а при его отсутствии — телефон
            DialBox.Text = !string.IsNullOrWhiteSpace(c.SipNumber) ? c.SipNumber : c.Phone;
        }
    }

    // ---------- Добавление ----------

    private void AddContactButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var phone = PhoneBox.Text.Trim();
        var sip = SipNumberBox.Text.Trim();

        if (name.Length == 0)
        {
            SetStatus("Введите имя контакта.", true);
            NameBox.Focus();
            return;
        }
        if (phone.Length == 0 && sip.Length == 0)
        {
            SetStatus("Введите телефон или SIP-номер контакта.", true);
            PhoneBox.Focus();
            return;
        }

        contacts.Add(new Contact { Name = name, Phone = phone, SipNumber = sip });
        SaveContacts();

        NameBox.Clear();
        PhoneBox.Clear();
        SipNumberBox.Clear();
        NameBox.Focus();

        ContactsList.ItemsSource = contacts.OrderBy(c => c.Name).ToList();
        SetStatus($"Контакт «{name}» добавлен.", false);
    }

    // ---------- Редактирование ----------

    private void EditContact_Click(object sender, RoutedEventArgs e)
    {
        if (ContactsList.SelectedItem is not Contact contact)
        {
            SetStatus("Выберите контакт в списке.", true);
            return;
        }

        var window = new EditContactWindow(contact) { Owner = this };
        if (window.ShowDialog() == true)
        {
            contact.Name = window.EditedContact.Name;
            contact.Phone = window.EditedContact.Phone;
            contact.SipNumber = window.EditedContact.SipNumber;

            SaveContacts();
            ContactsList.ItemsSource = contacts.OrderBy(c => c.Name).ToList();
            SetStatus($"Контакт «{contact.Name}» обновлён.", false);
        }
    }

    // ---------------- Набор номера --------------------------

    private async void DialButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DialBox.Text)) return;
        await StartCall(DialBox.Text.Trim());
    }

    private async void CallContact_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is Contact c)
        {
            var number = !string.IsNullOrWhiteSpace(c.SipNumber) ? c.SipNumber : c.Phone;
            if (string.IsNullOrWhiteSpace(number))
            {
                SetStatus($"У контакта «{c.Name}» нет номера для звонка.", true);
                return;
            }
            await StartCall(number);
        }
    }

    private async Task StartCall(string rawNumber)
    {
        var win = new CallWindow(rawNumber, false);
        win.Show();
        await SipCallService.Instance.CallAsync(rawNumber);
    }

    // ---------- Удаление ----------

    private void DeleteContactButton_Click(object sender, RoutedEventArgs e)
    {
        if (ContactsList.SelectedItem is not Contact contact)
        {
            SetStatus("Выберите контакт в списке.", true);
            return;
        }

        if (!MsgBox.Confirm("Подтверждение", $"Удалить контакт «{contact.Name}»?"))
            return;

        contacts.Remove(contact);
        SaveContacts();

        ContactsList.ItemsSource = contacts.OrderBy(c => c.Name).ToList();
        SetStatus($"Контакт «{contact.Name}» удалён.", false);
    }

    // ---------- Навигация и помощник ----------

    private void BackButton_Click(object sender, RoutedEventArgs e) => Close();

    private void SetStatus(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            isError
                ? System.Windows.Media.Color.FromRgb(0xC4, 0x48, 0x5A)
                : System.Windows.Media.Color.FromRgb(0x3D, 0x5A, 0x98));
    }
}
