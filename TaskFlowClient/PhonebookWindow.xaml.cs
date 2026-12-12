using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace TaskFlowClient;

public partial class PhonebookWindow : Window
{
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

    private void AddContactButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var phone = PhoneBox.Text.Trim();

        if (name.Length == 0)
        {
            SetStatus("Введите имя контакта.", true);
            NameBox.Focus();
            return;
        }
        if (phone.Length == 0)
        {
            SetStatus("Введите телефон контакта.", true);
            PhoneBox.Focus();
            return;
        }

        contacts.Add(new Contact { Name = name, Phone = phone });
        SaveContacts();

        NameBox.Clear();
        PhoneBox.Clear();
        NameBox.Focus();

        ContactsList.ItemsSource = contacts.OrderBy(c => c.Name).ToList();
        SetStatus($"Контакт «{name}» добавлен.", false);
    }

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
