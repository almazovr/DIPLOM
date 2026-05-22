// 📁 DIPLOM/LoginWindow.xaml.cs
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DIPLOM.Models;
using DIPLOM.Services;
using System.Diagnostics;
using API.Models;

namespace DIPLOM;

public partial class LoginWindow : Window
{
    // 🔹 Используем статический экземпляр (без readonly для expression-bodied property)
    private ApiService _api => ApiService.Instance;

    // 🔹 Свойства для передачи данных в MainWindow
    public User? AuthenticatedUser { get; private set; }
    public string? TargetPage { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        LoginBox.Focus();
    }

    // 🔹 Кнопка "Войти"
    private async void Login_Click(object sender, RoutedEventArgs e) => await PerformLogin();

    // 🔹 Enter в окне → вход
    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; _ = PerformLogin(); }
    }

    // 🔹 Enter в полях ввода → вход
    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; _ = PerformLogin(); }
    }

    // 🔹 Основная логика входа
    private async Task PerformLogin()
    {
        string login = LoginBox.Text.Trim();
        string pass = PasswordBox.Password;

        if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(pass))
        {
            ShowError("⚠️ Введите логин и пароль");
            return;
        }

        // Блокируем интерфейс на время запроса
        BtnLogin.IsEnabled = false;
        BtnLogin.Content = "⏳ Вход...";
        ErrorText.Visibility = Visibility.Collapsed;

        try
        {
            // 🔹 LoginAsync работает через статический экземпляр
            var user = await _api.LoginAsync(login, pass);

            if (user != null)
            {
                AuthenticatedUser = user;
                TargetPage = GetTargetPageByRole(user.RoleId);
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError("❌ Неверный логин или пароль");
                PasswordBox.Clear();
                PasswordBox.Focus();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ Ошибка при входе: {ex.Message}");
            ShowError($"🔌 Ошибка подключения: {ex.Message}");
        }
        finally
        {
            // Разблокируем интерфейс
            BtnLogin.IsEnabled = true;
            BtnLogin.Content = "🔐 Войти";
        }
    }

    // 🔹 Определение целевой страницы по роли пользователя
    private string GetTargetPageByRole(int? roleId) => roleId switch
    {
        1 => "ManagerPanel",
        5 => "AdminPanel",
        6 => "ClientProfile",
        3 => "SellerPanel",
        4 => "WarehousePanel",
        _ => "MainWindow"
    };

    // 🔹 Переход к регистрации
    private void BtnRegister_Click(object sender, RoutedEventArgs e)
    {
        var registerWin = new RegisterWindow { Owner = this };
        if (registerWin.ShowDialog() == true)
        {
            MessageBox.Show("🎉 Регистрация успешна! Теперь вы можете войти.",
                "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            LoginBox.Focus();
        }
    }

    // 🔹 Отмена / Закрытие окна
    private void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }

    // 🔹 Показ ошибки
    private void ShowError(string msg) { ErrorText.Text = msg; ErrorText.Visibility = Visibility.Visible; }
}