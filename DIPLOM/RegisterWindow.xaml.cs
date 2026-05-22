// 📁 DIPLOM/RegisterWindow.xaml.cs
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using DIPLOM.Services;

namespace DIPLOM
{
    public partial class RegisterWindow : Window
    {
        // 🔹 Используем статический экземпляр (без readonly для expression-bodied property)
        private ApiService _apiService => ApiService.Instance;

        private string? _pendingLogin;
        private string? _pendingEmail;
        private string? _pendingPassword;

        public RegisterWindow()
        {
            InitializeComponent();
            // 🔹 НЕ создаём новый экземпляр — используем ApiService.Instance
        }

        // 🔹 ШАГ 1: Отправка кода
        private async void BtnSendCode_Click(object sender, RoutedEventArgs e)
        {
            ClearMessages();

            if (!ValidateStep1()) return;

            BtnSendCode.IsEnabled = false;
            BtnSendCode.Content = "⏳ Отправка...";

            try
            {
                _pendingLogin = TxtLogin.Text.Trim();
                _pendingEmail = TxtEmail.Text.Trim();
                _pendingPassword = TxtPassword.Password;

                var success = await _apiService.RequestVerificationCodeAsync(_pendingLogin, _pendingEmail);

                if (success)
                {
                    Step1Panel.Visibility = Visibility.Collapsed;
                    Step2Panel.Visibility = Visibility.Visible;
                    TxtEmailHint.Text = $"На почту: {_pendingEmail}";
                    TxtCode.Focus();
                }
                else
                {
                    ShowError("❌ Не удалось отправить код. Проверьте email и попробуйте снова.");
                }
            }
            catch (System.Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка отправки кода: {ex.Message}");
                ShowError($"❌ Ошибка: {ex.Message}");
            }
            finally
            {
                BtnSendCode.IsEnabled = true;
                BtnSendCode.Content = "📧 Получить код подтверждения";
            }
        }

        private void TxtCode_TextChanged(object sender, TextChangedEventArgs e) => BtnRegister.IsEnabled = TxtCode.Text.Length == 6;

        // 🔹 ШАГ 2: Завершение регистрации
        private async void BtnRegister_Click(object sender, RoutedEventArgs e)
        {
            ClearMessages();

            if (string.IsNullOrWhiteSpace(TxtCode.Text) || TxtCode.Text.Length != 6)
            {
                ShowError("❌ Введите 6-значный код из письма");
                return;
            }

            BtnRegister.IsEnabled = false;
            BtnRegister.Content = "⏳ Регистрация...";

            try
            {
                var user = await _apiService.VerifyAndRegisterAsync(
                    _pendingLogin!,
                    _pendingEmail!,
                    _pendingPassword!,
                    TxtCode.Text.Trim().ToUpper());

                if (user != null)
                {
                    ShowSuccess($"✅ Регистрация успешна!\nДобро пожаловать, {user.Login}!");
                    DialogResult = true;
                    Close();
                }
                else
                {
                    ShowError("❌ Не удалось завершить регистрацию. Проверьте код и попробуйте снова.");
                }
            }
            catch (System.Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка регистрации: {ex.Message}");
                ShowError($"❌ Ошибка: {ex.Message}");
            }
            finally
            {
                BtnRegister.IsEnabled = TxtCode.Text.Length == 6;
                BtnRegister.Content = "✅ Зарегистрироваться";
            }
        }

        private bool ValidateStep1()
        {
            if (string.IsNullOrWhiteSpace(TxtLogin.Text) || TxtLogin.Text.Length < 3)
            {
                ShowError("❌ Логин должен содержать минимум 3 символа");
                TxtLogin.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(TxtEmail.Text) || !IsValidEmail(TxtEmail.Text))
            {
                ShowError("❌ Введите корректный email");
                TxtEmail.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(TxtPassword.Password) || TxtPassword.Password.Length < 6)
            {
                ShowError("❌ Пароль должен содержать минимум 6 символов");
                TxtPassword.Focus();
                return false;
            }

            if (TxtPassword.Password != TxtPasswordConfirm.Password)
            {
                ShowError("❌ Пароли не совпадают");
                TxtPasswordConfirm.Focus();
                return false;
            }

            return true;
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                return Regex.IsMatch(email,
                    @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
                    RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(250));
            }
            catch
            {
                return false;
            }
        }

        private void ShowError(string message) { TxtError.Text = message; TxtError.Visibility = Visibility.Visible; TxtSuccess.Visibility = Visibility.Collapsed; }
        private void ShowSuccess(string message) { TxtSuccess.Text = message; TxtSuccess.Visibility = Visibility.Visible; TxtError.Visibility = Visibility.Collapsed; }
        private void ClearMessages() { TxtError.Visibility = Visibility.Collapsed; TxtSuccess.Visibility = Visibility.Collapsed; }

        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();
        private void BtnLogin_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
    }
}