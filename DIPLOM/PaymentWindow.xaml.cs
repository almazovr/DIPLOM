// 📁 Views/PaymentWindow.xaml.cs
using DIPLOM.Models;
using DIPLOM.Services;
using DIPLOM.Helpers;  // 👈 Для AppSettings
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DIPLOM.Views;

public partial class PaymentWindow : Window
{
    private readonly ApiService _apiService;
    private readonly Order _order;
    private readonly string? _authToken;  // 👈 Токен из AppSettings
    private string _confirmationUrl = string.Empty;
    private bool _isPaymentCompleted = false;
    private CancellationTokenSource? _pollingCts;

    // 🔹 Элементы управления
    private StackPanel? _loadingPanel;
    private StackPanel? _paymentPanel;
    private TextBlock? _txtStatus;
    private TextBlock? _txtOrderInfo;
    private Button? _btnPay;
    private Button? _btnRefresh;

    public PaymentWindow(ApiService apiService, Order order)
    {
        InitializeComponent();
        _apiService = apiService;
        _order = order;

        // 👇 🔹 🔹 🔹 Получаем токен из AppSettings
        _authToken = string.IsNullOrWhiteSpace(AppSettings.AuthToken)
            ? null
            : AppSettings.AuthToken;

        // 🔹 Инициализация элементов
        _txtOrderInfo = FindName("txtOrderInfo") as TextBlock;
        _loadingPanel = FindName("loadingPanel") as StackPanel;
        _paymentPanel = FindName("paymentPanel") as StackPanel;
        _txtStatus = FindName("txtStatus") as TextBlock;
        _btnPay = FindName("btnPay") as Button;
        _btnRefresh = FindName("btnRefresh") as Button;

        if (_txtOrderInfo != null)
            _txtOrderInfo.Text = $"Заказ №{order.Id} на сумму {order.TotalAmount:C0} ₽";

        Loaded += PaymentWindow_Loaded;
        Closed += PaymentWindow_Closed;
    }

    private void PaymentWindow_Closed(object? sender, EventArgs e)
    {
        _pollingCts?.Cancel();
        _pollingCts?.Dispose();
    }

    private async void PaymentWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await CreatePaymentAsync();
    }

    private async Task CreatePaymentAsync()
    {
        SetLoadingState(true, "Создание платежа...");

        try
        {
            var paymentRequest = new API.Models.YooKassa.PaymentRequest
            {
                OrderId = _order.Id.ToString(),
                Amount = _order.TotalAmount,
                Currency = "RUB",
                Description = $"Оплата заказа №{_order.Id} в кафе"
            };

            // 👇 Передаём токен
            var response = await _apiService.CreatePaymentAsync(paymentRequest, _authToken);

            SetLoadingState(false, null);

            if (response != null && !string.IsNullOrEmpty(response.ConfirmationUrl))
            {
                _confirmationUrl = response.ConfirmationUrl;
                ShowPaymentReady(response);
                StartPaymentPolling(_authToken);
            }
            else
            {
                ShowError("❌ Не удалось создать платёж");
                DialogResult = false;
                Close();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 CreatePaymentAsync: {ex}");
            SetLoadingState(false, null);
            ShowError($"Ошибка: {ex.Message}");
            DialogResult = false;
            Close();
        }
    }

    private void ShowPaymentReady(API.Models.YooKassa.PaymentResponse response)
    {
        if (_paymentPanel != null) _paymentPanel.Visibility = Visibility.Visible;
        if (_txtStatus != null)
        {
            _txtStatus.Text = $"✅ Платёж создан!\nID: {response.PaymentId}\nНажмите для оплаты.";
            _txtStatus.Foreground = Brushes.DarkGreen;
        }
        Debug.WriteLine($"✅ Платёж создан: {response.PaymentId}, статус: {response.Status}");
    }

    private void ShowError(string message)
    {
        if (_txtStatus != null)
        {
            _txtStatus.Text = message;
            _txtStatus.Foreground = Brushes.Red;
        }
        MessageBox.Show(message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void SetLoadingState(bool isLoading, string? statusText)
    {
        if (_loadingPanel != null) _loadingPanel.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
        if (_paymentPanel != null) _paymentPanel.Visibility = isLoading ? Visibility.Collapsed : Visibility.Visible;
        if (_txtStatus != null && statusText != null)
        {
            _txtStatus.Text = statusText;
            _txtStatus.Foreground = isLoading ? Brushes.Gray : Brushes.Black;
        }
        if (_btnPay != null) _btnPay.IsEnabled = !isLoading;
        if (_btnRefresh != null) _btnRefresh.IsEnabled = !isLoading;
    }

    private void BtnPay_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_confirmationUrl))
        {
            ShowError("❌ Ссылка на оплату не получена");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_confirmationUrl) { UseShellExecute = true });
            Debug.WriteLine($"🌐 Открыта оплата: {_confirmationUrl}");

            if (_btnPay != null) _btnPay.IsEnabled = false;
            if (_txtStatus != null)
            {
                _txtStatus.Text = "⏳ Ожидание подтверждения оплаты...";
                _txtStatus.Foreground = Brushes.Blue;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 Ошибка открытия браузера: {ex.Message}");
            MessageBox.Show(
                $"Не удалось открыть браузер.\n\nСкопируйте ссылку вручную:\n{_confirmationUrl}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
        }
    }

    private void StartPaymentPolling(string? token)
    {
        _pollingCts?.Cancel();
        _pollingCts = new CancellationTokenSource();
        var tokenLocal = _pollingCts.Token;

        _ = Task.Run(async () =>
        {
            const int maxAttempts = 60;
            const int delayMs = 5000;

            for (int attempt = 1; attempt <= maxAttempts && !tokenLocal.IsCancellationRequested; attempt++)
            {
                try
                {
                    Debug.WriteLine($"🔄 Проверка статуса: попытка {attempt}/{maxAttempts}");

                    var status = await _apiService.CheckOrderPaymentStatusAsync(_order.Id, token);

                    if (status == null)
                    {
                        Debug.WriteLine($"⚠️ Не удалось получить статус (попытка {attempt})");
                        await Task.Delay(delayMs, tokenLocal);
                        continue;
                    }

                    Debug.WriteLine($"📊 Статус платежа: {status.PaymentStatus} (IsPaid={status.IsPaid})");

                    if (status.IsPaid)
                    {
                        _isPaymentCompleted = true;
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            MessageBox.Show(
                                $"✅ Оплата успешно завершена!\nЗаказ №{_order.Id}\nСумма: {status.Amount:C0}",
                                "Успех",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information
                            );
                            DialogResult = true;
                            Close();
                        });
                        return;
                    }
                    else if (status.IsCanceled)
                    {
                        _isPaymentCompleted = true;
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            MessageBox.Show("❌ Оплата отменена", "Отмена",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                            DialogResult = false;
                            Close();
                        });
                        return;
                    }

                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (_txtStatus != null)
                        {
                            _txtStatus.Text = status.PaymentStatus switch
                            {
                                "pending" => "⏳ Ожидает оплаты...",
                                "waiting_for_capture" => "🔄 Подтверждение банком...",
                                _ => $"ℹ️ Статус: {status.PaymentStatus}"
                            };
                        }
                    });
                }
                catch (OperationCanceledException)
                {
                    Debug.WriteLine("🔄 Опрос статуса отменён");
                    return;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"💥 Ошибка при проверке статуса: {ex.Message}");
                }

                await Task.Delay(delayMs, tokenLocal);
            }

            if (!_isPaymentCompleted && !tokenLocal.IsCancellationRequested)
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    var result = MessageBox.Show(
                        "⏳ Время ожидания истекло.\n\nПроверить статус вручную?",
                        "Проверка оплаты",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );
                    if (result == MessageBoxResult.Yes) BtnRefresh_Click(null, null);
                });
            }
        }, tokenLocal);
    }

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        SetLoadingState(true, "Проверка статуса...");

        try
        {
            var status = await _apiService.CheckOrderPaymentStatusAsync(_order.Id, _authToken);

            SetLoadingState(false, null);

            if (status == null)
            {
                ShowError("❌ Не удалось получить статус заказа");
                return;
            }

            string message = status.PaymentStatus switch
            {
                "succeeded" => $"✅ Заказ оплачен!\nСумма: {status.Amount:C0}",
                "pending" => $"⏳ Ожидает оплаты...\nСумма: {status.Amount:C0}",
                "canceled" => "❌ Оплата отменена",
                "waiting_for_capture" => "🔄 Платёж подтверждается банком...",
                _ => $"ℹ️ Статус: {status.PaymentStatus}"
            };

            var icon = status.IsPaid ? MessageBoxImage.Information :
                       status.IsCanceled ? MessageBoxImage.Warning : MessageBoxImage.Question;

            MessageBox.Show(message, "Статус оплаты", MessageBoxButton.OK, icon);

            if (status.IsPaid)
            {
                _isPaymentCompleted = true;
                DialogResult = true;
                Close();
            }
        }
        catch (Exception ex)
        {
            SetLoadingState(false, null);
            Debug.WriteLine($"💥 BtnRefresh_Click: {ex.Message}");
            ShowError($"Ошибка: {ex.Message}");
        }
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Закрыть окно оплаты?\nЗаказ останется в статусе «Ожидает оплаты».",
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No
        );

        if (result == MessageBoxResult.Yes)
        {
            _pollingCts?.Cancel();
            DialogResult = false;
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _pollingCts?.Cancel();
        _pollingCts?.Dispose();
        base.OnClosed(e);
        Debug.WriteLine($"🔚 PaymentWindow закрыт. Заказ #{_order.Id}, оплачен: {_isPaymentCompleted}");
    }
}