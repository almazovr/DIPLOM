// 📁 DIPLOM/ManagerPanelWindow.xaml.cs
using API.Models;
using DIPLOM.Models;
using DIPLOM.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DIPLOM
{
    public partial class ManagerPanelWindow : Window
    {
        private readonly User _currentUser;
        private readonly MainWindow _mainWindow;
        private ApiService _apiService => ApiService.Instance;
        private readonly Func<Task>? _onDataChangedCallback;

        private List<OrderAdminDto> _currentOrders = new();
        private OrderAdminDto? _selectedOrder;
        private List<ProductGridDto> _currentProducts = new();
        private List<ProductExportDto> _productsForExport = new();

        // 🔹 🔹 🔹 КОНСТАНТЫ: роли и статусы
        private const int ROLE_CASHIER = 1;
        private static readonly int[] ALLOWED_MANAGER_STATUSES = { 8, 9, 11 };
        private const int STATUS_ISSUED = 11;

        private DateTime _reportDateFrom = DateTime.Now.AddDays(-7);
        private DateTime _reportDateTo = DateTime.Now;

        public ManagerPanelWindow(User user, MainWindow mainWindow, Func<Task>? onDataChangedCallback = null)
        {
            InitializeComponent();
            _currentUser = user;
            _mainWindow = mainWindow;
            _onDataChangedCallback = onDataChangedCallback;
            TxtManagerInfo.Text = $"Менеджер/Кассир: {_currentUser.Login} ({_currentUser.Email}) [Role: {_currentUser.RoleId}]";
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();
        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();

        private async void BtnOrders_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "📋 Управление заказами";
            OrderButtons.Visibility = Visibility.Visible;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
            await LoadOrdersForGridAsync();
        }

        private async void BtnProducts_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "📦 Просмотр товаров";
            OrderButtons.Visibility = Visibility.Collapsed;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
            await LoadProductsForGridAsync();
        }

        private void BtnCashierReport_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "📊 Отчёт по кассирам";
            OrderButtons.Visibility = Visibility.Collapsed;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
            ShowCashierReportPanel();
        }

        private async void BtnExportCashierReportMenu_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "📥 Выгрузка отчёта по кассирам";
            OrderButtons.Visibility = Visibility.Collapsed;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
            await QuickExportCashierReportAsync();
        }

        // 🔹 Проверка наличия кассиров в системе
        private async Task<bool> CheckCashiersExistAsync()
        {
            try
            {
                var users = await _apiService.GetUsersAsync();
                if (users == null) return false;

                var cashiers = users.Where(u => u.RoleId == ROLE_CASHIER).ToList();

                Debug.WriteLine($"👥 Найдено кассиров: {cashiers.Count}");
                foreach (var c in cashiers)
                {
                    Debug.WriteLine($"   • {c.Login} (ID={c.Id})");
                }

                if (!cashiers.Any())
                {
                    MessageBox.Show(
                        $"⚠️ В системе не найдено пользователей с ролью \"Кассир\" (RoleId={ROLE_CASHIER}).",
                        "Кассиры не найдены",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка проверки кассиров: {ex.Message}");
                return false;
            }
        }

        // 🔹 Фильтрация заказов по кассирам (для предпросмотра)
        private async Task<List<OrderAdminDto>?> GetOrdersByCashiersAsync(DateTime dateFrom, DateTime dateTo)
        {
            try
            {
                var allOrders = await _apiService.GetOrdersAsync();
                if (allOrders == null) return null;

                // 🔹 🔹 🔹 КОНВЕРТАЦИЯ В UTC для корректного сравнения:
                var dateFromUtc = dateFrom.Date.ToUniversalTime();
                var dateToUtc = dateTo.Date.AddDays(1).AddTicks(-1).ToUniversalTime();

                Debug.WriteLine($"🔍 Фильтр: StatusId={STATUS_ISSUED}, CashierId.HasValue, Date UTC [{dateFromUtc:yyyy-MM-dd HH:mm}] — [{dateToUtc:yyyy-MM-dd HH:mm}]");

                var filtered = allOrders
                    .Where(o =>
                    {
                        // 🔹 Подробная отладка каждого заказа
                        bool statusOk = o.StatusId == STATUS_ISSUED;
                        bool cashierOk = o.CashierId.HasValue;
                        bool dateOk = o.CreatedAt >= dateFromUtc && o.CreatedAt <= dateToUtc;

                        if (statusOk && cashierOk)
                        {
                            Debug.WriteLine($"   📦 Заказ #{o.Id}: Status={o.StatusId}, CashierId={o.CashierId}, CreatedAt={o.CreatedAt}, InRange={dateOk}");
                        }

                        return statusOk && cashierOk && dateOk;
                    })
                    .ToList();

                Debug.WriteLine($"✅ Найдено {filtered.Count} заказов по кассирам (после UTC-фильтра)");

                return filtered.Select(o => new OrderAdminDto
                {
                    Id = o.Id,
                    UserId = o.UserId ?? 0,
                    UserName = o.UserName ?? "Неизвестно",
                    CashierId = o.CashierId,
                    CashierName = o.CashierName,
                    StatusId = o.StatusId ?? 0,
                    StatusName = o.StatusName ?? "Неизвестно",
                    TotalAmount = o.TotalAmount,
                    CreatedAt = o.CreatedAt,
                    Comment = o.Comment
                }).ToList();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetOrdersByCashiersAsync: {ex.Message}");
                return null;
            }
        }

        private async Task QuickExportCashierReportAsync()
        {
            bool hasCashiers = await CheckCashiersExistAsync();
            if (!hasCashiers)
            {
                ShowCashierReportPanel();
                return;
            }

            var periodDialog = new PeriodSelectDialog(_reportDateFrom, _reportDateTo);
            periodDialog.Owner = this;
            if (periodDialog.ShowDialog() != true) return;

            _reportDateFrom = periodDialog.DateFrom;
            _reportDateTo = periodDialog.DateTo;

            var saveDialog = new SaveFileDialog
            {
                Filter = "CSV файлы (*.csv)|*.csv",
                FileName = $"cashier_report_{_reportDateFrom:yyyy-MM-dd}_to_{_reportDateTo:yyyy-MM-dd}.csv",
                Title = "Экспорт отчёта по кассирам",
                DefaultExt = ".csv",
                AddExtension = true
            };

            if (saveDialog.ShowDialog() != true) return;

            TxtContent.Visibility = Visibility.Visible;
            TxtContent.Text = $"💾 Экспорт отчёта по кассирам...\n\nПериод: {_reportDateFrom:dd.MM.yyyy} — {_reportDateTo:dd.MM.yyyy}\nСтатус: Выдан (ID={STATUS_ISSUED})\nПроверка данных...";
            OrdersGrid.Visibility = Visibility.Collapsed;
            ProductsGrid.Visibility = Visibility.Collapsed;

            try
            {
                var cashierOrders = await GetOrdersByCashiersAsync(_reportDateFrom, _reportDateTo);

                if (cashierOrders == null || !cashierOrders.Any())
                {
                    var result = MessageBox.Show(
                        $"⚠️ Не найдено заказов со статусом \"Выдан\" за период:\n" +
                        $"{_reportDateFrom:dd.MM.yyyy} — {_reportDateTo:dd.MM.yyyy}\n\n" +
                        $"Продолжить экспорт (будет создан пустой файл)?",
                        "Нет данных",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (result != MessageBoxResult.Yes)
                    {
                        ShowCashierReportPanel();
                        return;
                    }
                }

                var success = await _apiService.DownloadCashierReportCsvAsync(
                    _currentUser.Id,
                    _reportDateFrom,
                    _reportDateTo,
                    STATUS_ISSUED,
                    saveDialog.FileName);

                if (success)
                {
                    var result = MessageBox.Show(
                        $"✅ Отчёт успешно сохранён:\n\n{saveDialog.FileName}\n\nОткрыть файл?",
                        "Экспорт завершён",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (result == MessageBoxResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = saveDialog.FileName,
                            UseShellExecute = true
                        });
                    }
                }
                else
                {
                    MessageBox.Show("❌ Ошибка при сохранении файла", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ShowCashierReportPanel();
            }
        }

        private void ShowCashierReportPanel()
        {
            TxtContent.Visibility = Visibility.Visible;
            OrdersGrid.Visibility = Visibility.Collapsed;
            ProductsGrid.Visibility = Visibility.Collapsed;

            string reportPanel = $@"
📊 ОТЧЁТ ПО РАБОТЕ КАССИРОВ

🗓️ Период:
   [{_reportDateFrom:dd.MM.yyyy}] — [{_reportDateTo:dd.MM.yyyy}]

📋 Статус для отчёта:
   ✅ Выдан (ID: {STATUS_ISSUED})

👥 Фильтр:
   • Только пользователи с ролью ""Кассир"" (RoleId={ROLE_CASHIER})
   • Только заказы со статусом ""Выдан""

💡 Нажмите «Сформировать» для просмотра данных
   или «Экспорт в CSV» для скачивания файла.

[Кнопки ниже]
";
            TxtContent.Text = reportPanel;
            TxtContent.FontFamily = new FontFamily("Segoe UI");
            TxtContent.FontSize = 13;

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 30, 0, 0)
            };

            var btnGenerate = new Button
            {
                Content = "📊 Сформировать отчёт",
                Width = 200,
                Height = 35,
                Margin = new Thickness(5),
                Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            btnGenerate.Click += BtnGenerateReport_Click;

            var btnExport = new Button
            {
                Content = "💾 Экспорт в CSV",
                Width = 180,
                Height = 35,
                Margin = new Thickness(5),
                Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            btnExport.Click += BtnExportCashierReport_Click;

            var btnPeriod = new Button
            {
                Content = "🗓️ Выбрать период",
                Width = 160,
                Height = 35,
                Margin = new Thickness(5),
                Background = new SolidColorBrush(Color.FromRgb(156, 39, 176)),
                Foreground = Brushes.White,
                Cursor = Cursors.Hand
            };
            btnPeriod.Click += BtnSelectPeriod_Click;

            buttonPanel.Children.Add(btnGenerate);
            buttonPanel.Children.Add(btnExport);
            buttonPanel.Children.Add(btnPeriod);

            var mainGrid = TxtContent.Parent as Grid;
            if (mainGrid != null && mainGrid.RowDefinitions.Count > 2)
            {
                var contentArea = mainGrid.Children.OfType<ScrollViewer>().FirstOrDefault();
                if (contentArea != null)
                {
                    var innerGrid = contentArea.Content as Grid;
                    if (innerGrid != null && !innerGrid.Children.Contains(buttonPanel))
                    {
                        innerGrid.Children.Add(buttonPanel);
                        Grid.SetRow(buttonPanel, 2);
                    }
                }
            }
        }

        private void BtnSelectPeriod_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PeriodSelectDialog(_reportDateFrom, _reportDateTo);
            dialog.Owner = this;
            if (dialog.ShowDialog() == true)
            {
                _reportDateFrom = dialog.DateFrom;
                _reportDateTo = dialog.DateTo;
                MessageBox.Show(
                    $"✅ Период установлен:\n{_reportDateFrom:dd.MM.yyyy} — {_reportDateTo:dd.MM.yyyy}",
                    "Период отчёта",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                ShowCashierReportPanel();
            }
        }

        private async void BtnGenerateReport_Click(object sender, RoutedEventArgs e)
        {
            bool hasCashiers = await CheckCashiersExistAsync();
            if (!hasCashiers) return;

            var periodDialog = new PeriodSelectDialog(_reportDateFrom, _reportDateTo);
            periodDialog.Owner = this;
            if (periodDialog.ShowDialog() != true) return;

            _reportDateFrom = periodDialog.DateFrom;
            _reportDateTo = periodDialog.DateTo;

            TxtContent.Text = "🔄 Загрузка данных...\n\n🔍 Отладка:";

            try
            {
                // 🔹 Получаем все заказы
                var allOrders = await _apiService.GetOrdersAsync();
                Debug.WriteLine($"📦 Всего заказов с API: {allOrders?.Count ?? 0}");
                TxtContent.Text += $"\n• Всего заказов: {allOrders?.Count ?? 0}";

                // 🔹 Фильтруем по кассирам и дате (с конвертацией в UTC)
                var dateFromUtc = _reportDateFrom.Date.ToUniversalTime();
                var dateToUtc = _reportDateTo.Date.AddDays(1).AddTicks(-1).ToUniversalTime();

                var cashierOrders = allOrders?
                    .Where(o => o.StatusId == STATUS_ISSUED
                             && o.CashierId.HasValue
                             && o.CreatedAt >= dateFromUtc
                             && o.CreatedAt <= dateToUtc)
                    .ToList();

                Debug.WriteLine($"👥 Заказов с CashierId в периоде: {cashierOrders?.Count ?? 0}");
                TxtContent.Text += $"\n• С кассиром в периоде: {cashierOrders?.Count ?? 0}";

                // 🔹 Выводим примеры для отладки
                if (cashierOrders != null && cashierOrders.Any())
                {
                    TxtContent.Text += "\n\n📋 Примеры заказов:";
                    foreach (var o in cashierOrders.Take(5))
                    {
                        var localTime = o.CreatedAt?.ToLocalTime();
                        TxtContent.Text += $"\n  • #{o.Id}: CashierId={o.CashierId}, Name={o.CashierName}, UTC={o.CreatedAt:yyyy-MM-dd HH:mm}, Local={localTime:dd.MM HH:mm}";
                        Debug.WriteLine($"   Order #{o.Id}: CashierId={o.CashierId}, CashierName={o.CashierName}, CreatedAt(UTC)={o.CreatedAt}, CreatedAt(Local)={localTime}");
                    }
                }

                // 🔹 Запрашиваем агрегированный отчёт с сервера
                var report = await _apiService.GetCashierReportAsync(
                    _currentUser.Id,
                    _reportDateFrom,  // 🔹 Передаём локальные даты — сервер сам конвертирует
                    _reportDateTo,
                    STATUS_ISSUED);

                Debug.WriteLine($"📊 Строк в агрегированном отчёте: {report?.Count ?? 0}");
                TxtContent.Text += $"\n\n• Строк в отчёте с сервера: {report?.Count ?? 0}";

                if (report == null || !report.Any())
                {
                    TxtContent.Text += $"\n\n❌ Отчёт пуст. Возможные причины:\n" +
                                     $"• Бэкенд не делает .Include(o => o.Cashier) для CashierName\n" +
                                     $"• Метод отчёта на сервере не реализован корректно";
                    return;
                }

                // 🔹 Формируем вывод отчёта
                var sb = new StringBuilder();
                sb.AppendLine($"📊 ОТЧЁТ ПО КАССИРАМ");
                sb.AppendLine($"Период: {_reportDateFrom:dd.MM.yyyy} — {_reportDateTo:dd.MM.yyyy}");
                sb.AppendLine(new string('─', 70));
                sb.AppendLine($"{"Дата",-12} {"Кассир",-22} {"Заказов",10} {"Сумма (₽)",15}");
                sb.AppendLine(new string('─', 70));

                decimal grandTotal = 0;
                int grandCount = 0;

                foreach (var row in report)
                {
                    sb.AppendLine($"{row.WorkDate:dd.MM.yyyy,-12} {row.CashierName,-22} {row.OrdersCount,10:N0} {row.TotalAmount,15:N2}");
                    grandTotal += row.TotalAmount;
                    grandCount += row.OrdersCount;
                }

                sb.AppendLine(new string('─', 70));
                sb.AppendLine($"{"ИТОГО",-45} {grandCount,10:N0} {grandTotal,15:N2} ₽");

                TxtContent.Text = sb.ToString();
                TxtContent.FontFamily = new FontFamily("Consolas");
                TxtContent.FontSize = 11;
            }
            catch (Exception ex)
            {
                TxtContent.Text = $"❌ Ошибка: {ex.Message}\n\nStackTrace:\n{ex.StackTrace}";
                Debug.WriteLine($"💥 Ошибка отчёта: {ex}");
            }
        }

        private async void BtnExportCashierReport_Click(object sender, RoutedEventArgs e)
        {
            bool hasCashiers = await CheckCashiersExistAsync();
            if (!hasCashiers) return;

            var periodDialog = new PeriodSelectDialog(_reportDateFrom, _reportDateTo);
            periodDialog.Owner = this;
            if (periodDialog.ShowDialog() != true) return;

            _reportDateFrom = periodDialog.DateFrom;
            _reportDateTo = periodDialog.DateTo;

            var saveDialog = new SaveFileDialog
            {
                Filter = "CSV файлы (*.csv)|*.csv",
                FileName = $"cashier_report_{_reportDateFrom:yyyy-MM-dd}_to_{_reportDateTo:yyyy-MM-dd}.csv",
                Title = "Экспорт отчёта по кассирам",
                DefaultExt = ".csv",
                AddExtension = true
            };

            if (saveDialog.ShowDialog() != true) return;

            try
            {
                TxtContent.Text = "💾 Сохранение...";

                var cashierOrders = await GetOrdersByCashiersAsync(_reportDateFrom, _reportDateTo);

                if (cashierOrders == null || !cashierOrders.Any())
                {
                    var result = MessageBox.Show(
                        $"⚠️ Не найдено заказов со статусом \"Выдан\" за выбранный период.\n\n" +
                        $"Продолжить экспорт (будет создан пустой файл)?",
                        "Нет данных",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (result != MessageBoxResult.Yes)
                    {
                        ShowCashierReportPanel();
                        return;
                    }
                }

                var success = await _apiService.DownloadCashierReportCsvAsync(
                    _currentUser.Id,
                    _reportDateFrom,
                    _reportDateTo,
                    STATUS_ISSUED,
                    saveDialog.FileName);

                if (success)
                {
                    var result = MessageBox.Show(
                        $"✅ Отчёт успешно сохранён:\n\n{saveDialog.FileName}\n\nОткрыть файл?",
                        "Экспорт завершён",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (result == MessageBoxResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = saveDialog.FileName,
                            UseShellExecute = true
                        });
                    }
                }
                else
                {
                    MessageBox.Show("❌ Ошибка при сохранении файла", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ShowCashierReportPanel();
            }
        }

        private async void BtnReports_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "📊 Отчёты";
            ShowTextContent("🔄 Загрузка данных для отчётов...");

            try
            {
                var ordersTask = _apiService.GetOrdersAsync();
                var productsTask = _apiService.GetProductsAsync();
                await Task.WhenAll(ordersTask, productsTask);

                // 🔹 ИСПРАВЛЕНО: явное создание списка вместо new()
                var orders = ordersTask.Result != null ? ordersTask.Result : new List<OrderDto>();
                var products = productsTask.Result != null ? productsTask.Result : new List<Product>();

                int totalOrders = orders.Count;
                int completedOrders = orders.Count(o => o.StatusName == "Выполнен" || o.StatusName == "Закрыт");
                decimal totalRevenue = orders.Sum(o => o.TotalAmount);
                decimal averageCheck = totalOrders > 0 ? totalRevenue / totalOrders : 0;

                int totalProducts = products.Count;
                int activeProducts = products.Count(p => p.IsActive == true);
                decimal totalProductValue = products.Sum(p => p.Price);

                string reportText = $@"
📊 Общая статистика

📦 Заказы:
   • Всего заказов: {totalOrders:N0}
   • Выполнено: {completedOrders:N0}
   • В работе: {totalOrders - completedOrders:N0}
   • Общая выручка: {totalRevenue:C0} ₽
   • Средний чек: {averageCheck:C0} ₽

🛒 Товары:
   • Всего товаров: {totalProducts:N0}
   • Активных: {activeProducts:N0}
   • Неактивных: {totalProducts - activeProducts:N0}
   • Общая стоимость: {totalProductValue:C0} ₽

📅 Данные актуальны на: {DateTime.Now:dd.MM.yyyy HH:mm}
";
                ShowTextContent(reportText.Trim());
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка загрузки отчётов: {ex.Message}");
                ShowTextContent($"❌ Ошибка: {ex.Message}");
            }
        }

        private async void BtnExportOrders_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_currentOrders.Any()) await LoadOrdersForGridAsync();
                if (!_currentOrders.Any())
                {
                    MessageBox.Show("❌ Нет данных для экспорта", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var saveDialog = new SaveFileDialog
                {
                    Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
                    FileName = $"orders_export_{DateTime.Now:yyyy-MM-dd_HH-mm}.csv",
                    Title = "Экспорт заказов"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    bool success = ExportOrdersToCsv(_currentOrders, saveDialog.FileName);
                    MessageBox.Show(success
                        ? $"✅ Успешно экспортировано {_currentOrders.Count} заказов!"
                        : "❌ Ошибка при сохранении файла",
                        success ? "Экспорт завершён" : "Ошибка",
                        MessageBoxButton.OK,
                        success ? MessageBoxImage.Information : MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnExportProducts_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_currentProducts.Any()) await LoadProductsForGridAsync();
                if (!_currentProducts.Any())
                {
                    MessageBox.Show("❌ Нет данных для экспорта", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var saveDialog = new SaveFileDialog
                {
                    Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
                    FileName = $"products_export_{DateTime.Now:yyyy-MM-dd_HH-mm}.csv",
                    Title = "Экспорт товаров"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    bool success = ExportProductsToCsv(_currentProducts, saveDialog.FileName);
                    MessageBox.Show(success
                        ? $"✅ Успешно экспортировано {_currentProducts.Count} товаров!"
                        : "❌ Ошибка при сохранении файла",
                        success ? "Экспорт завершён" : "Ошибка",
                        MessageBoxButton.OK,
                        success ? MessageBoxImage.Information : MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool ExportOrdersToCsv(List<OrderAdminDto> orders, string filePath)
        {
            try
            {
                using var writer = new StreamWriter(filePath, false, Encoding.UTF8);
                writer.WriteLine("ID;Пользователь;Статус;Сумма;Дата;Комментарий");

                foreach (var o in orders)
                {
                    string EscapeCsv(string value) => $"\"{(value ?? "").Replace("\"", "\"\"").Replace(";", ",")}\"";
                    writer.WriteLine($"{o.Id};" +
                        $"{EscapeCsv(o.UserName)};" +
                        $"{EscapeCsv(o.StatusName)};" +
                        $"{o.TotalAmount};" +
                        $"{(o.CreatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "")};" +
                        $"{EscapeCsv(o.Comment)}");
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка ExportOrdersToCsv: {ex.Message}");
                return false;
            }
        }

        private bool ExportProductsToCsv(List<ProductGridDto> products, string filePath)
        {
            try
            {
                using var writer = new StreamWriter(filePath, false, Encoding.UTF8);
                writer.WriteLine("ID;Название;Бренд;Цена;Категория;Активен;Изображение");

                foreach (var p in products)
                {
                    string EscapeCsv(string value) => $"\"{(value ?? "").Replace("\"", "\"\"").Replace(";", ",")}\"";
                    writer.WriteLine($"{p.Id};" +
                        $"{EscapeCsv(p.Name)};" +
                        $"{EscapeCsv(p.Brand)};" +
                        $"{p.Price};" +
                        $"{EscapeCsv(p.CategoryName)};" +
                        $"{(p.IsActive ? "Да" : "Нет")};" +
                        $"{EscapeCsv(p.Image)}");
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка ExportProductsToCsv: {ex.Message}");
                return false;
            }
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button);
            TxtSectionTitle.Text = "⚙️ Настройки";
            ShowTextContent(@"⚙️ Настройки менеджера:

🔐 Учётная запись:
• Смена пароля
• Редактирование профиля

🏪 Настройки зала:
• Управление столами
• Настройка категорий меню

🔔 Уведомления:
• Email-уведомления
• SMS-уведомления");
        }

        // 🔹 Изменение статуса заказа с передачей CashierId
        private async void BtnChangeOrderStatus_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("⚠️ Выберите заказ для изменения статуса", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_selectedOrder.StatusId == 3 || _selectedOrder.StatusId == STATUS_ISSUED)
            {
                MessageBox.Show("⚠️ Нельзя изменить статус завершённого заказа", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var allStatuses = await _apiService.GetOrderStatusesAsync();
                if (allStatuses == null || !allStatuses.Any())
                {
                    MessageBox.Show("❌ Не удалось загрузить список статусов", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var allowedStatuses = allStatuses
                    .Where(s => ALLOWED_MANAGER_STATUSES.Contains(s.Id))
                    .ToList();

                if (!allowedStatuses.Any())
                {
                    MessageBox.Show("❌ Нет доступных статусов для изменения", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                int currentStatusId = _selectedOrder.StatusId;

                if (!ALLOWED_MANAGER_STATUSES.Contains(currentStatusId) && currentStatusId != 10)
                {
                    MessageBox.Show($"⚠️ Текущий статус \"{_selectedOrder.StatusName}\" не может быть изменён менеджером",
                        "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var statusDialog = new OrderStatusDialog(allowedStatuses, currentStatusId);

                if (statusDialog.ShowDialog() == true && statusDialog.SelectedStatusId.HasValue)
                {
                    if (statusDialog.SelectedStatusId.Value == 10)
                    {
                        MessageBox.Show("❌ Отмена заказа доступна только администратору", "Доступ запрещён",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    int? cashierId = null;
                    if (statusDialog.SelectedStatusId.Value == STATUS_ISSUED)
                    {
                        cashierId = _currentUser.Id;
                        Debug.WriteLine($"🔑 Назначен кассир ID={cashierId} (Role={_currentUser.RoleId}) для заказа #{_selectedOrder.Id}");
                    }

                    bool success = await _apiService.UpdateOrderStatusAsync(
                        _selectedOrder.Id,
                        statusDialog.SelectedStatusId.Value,
                        cashierId);

                    if (success)
                    {
                        MessageBox.Show($"✅ Статус заказа #{_selectedOrder.Id} успешно изменён!",
                            "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                        await LoadOrdersForGridAsync();
                        await NotifyDataChangedAsync();
                    }
                    else
                    {
                        MessageBox.Show("❌ Не удалось обновить статус заказа", "Ошибка",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка изменения статуса",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadOrdersForGridAsync()
        {
            try
            {
                TxtContent.Visibility = Visibility.Collapsed;
                ProductsGrid.Visibility = Visibility.Collapsed;
                OrdersGrid.Visibility = Visibility.Visible;

                var orders = await _apiService.GetOrdersAsync();

                if (orders == null)
                {
                    ShowTextContent("❌ Не удалось загрузить заказы");
                    return;
                }

                _currentOrders = orders.Select(o => new OrderAdminDto
                {
                    Id = o.Id,
                    UserId = o.UserId.HasValue ? o.UserId.Value : 0,
                    UserName = o.UserName ?? $"Пользователь #{(o.UserId.HasValue ? o.UserId.Value : 0)}",

                    // 🔹 Заполняем поля кассира
                    CashierId = o.CashierId,
                    CashierName = o.CashierName,

                    StatusId = o.StatusId.HasValue ? o.StatusId.Value : 1,
                    StatusName = o.StatusName ?? "Новый",
                    TotalAmount = o.TotalAmount,
                    CreatedAt = o.CreatedAt,
                    Comment = o.Comment
                }).OrderByDescending(o => o.CreatedAt).ToList();

                OrdersGrid.ItemsSource = _currentOrders;
                TxtSectionTitle.Text = $"📋 Заказы ({_currentOrders.Count})";

                _selectedOrder = null;
                BtnChangeOrderStatus.IsEnabled = false;
                TxtSelectionInfo.Text = "";

                Debug.WriteLine($"✅ Загружено {_currentOrders.Count} заказов");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadOrdersForGridAsync: {ex.Message}");
                ShowTextContent($"❌ Ошибка загрузки заказов: {ex.Message}");
            }
        }

        private async Task LoadProductsForGridAsync()
        {
            try
            {
                TxtContent.Visibility = Visibility.Collapsed;
                OrdersGrid.Visibility = Visibility.Collapsed;
                ProductsGrid.Visibility = Visibility.Visible;

                var productsTask = _apiService.GetProductsAsync();
                var categoriesTask = _apiService.GetCategoriesAsync();
                await Task.WhenAll(productsTask, categoriesTask);

                var products = productsTask.Result;
                var categories = categoriesTask.Result ?? new List<ProductCategory>();

                if (products != null)
                {
                    var categoryDict = categories.ToDictionary(c => c.Id, c => c.Name);
                    _currentProducts = products.Select(p => new ProductGridDto
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Brand = p.Brand ?? "—",
                        Price = p.Price,
                        CategoryName = categoryDict.TryGetValue(p.CategoryId ?? 0, out var catName) ? catName : "—",
                        IsActive = p.IsActive ?? false,
                        Image = p.Image ?? ""
                    }).ToList();

                    ProductsGrid.ItemsSource = _currentProducts;
                    TxtSectionTitle.Text = $"📦 Товары ({_currentProducts.Count})";
                }
                else
                {
                    ShowTextContent("❌ Не удалось загрузить товары");
                }
            }
            catch (Exception ex)
            {
                ShowTextContent($"❌ Ошибка: {ex.Message}");
            }
        }

        private void OrdersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (OrdersGrid.SelectedItem is OrderAdminDto order)
            {
                _selectedOrder = order;
                bool isFinalStatus = order.StatusId == 3 || order.StatusId == STATUS_ISSUED;
                BtnChangeOrderStatus.IsEnabled = !isFinalStatus;
                TxtSelectionInfo.Text = isFinalStatus
                    ? $"Выбран заказ #{order.Id} (статус: {order.StatusName})"
                    : $"Выбран заказ #{order.Id}";
                TxtSelectionInfo.Visibility = Visibility.Visible;
            }
            else
            {
                _selectedOrder = null;
                BtnChangeOrderStatus.IsEnabled = false;
                TxtSelectionInfo.Visibility = Visibility.Collapsed;
            }
        }

        private void SetActiveButton(Button? clickedButton)
        {
            var menuButtons = new[] {
                FindName("BtnOrders") as Button,
                FindName("BtnProducts") as Button,
                FindName("BtnCashierReport") as Button,
                FindName("BtnExportCashierReportMenu") as Button,
                FindName("BtnReports") as Button,
                FindName("BtnExportOrders") as Button,
                FindName("BtnExportProducts") as Button,
                FindName("BtnSettings") as Button
            }.OfType<Button>();

            foreach (var btn in menuButtons)
            {
                if (btn != null)
                {
                    btn.Background = new SolidColorBrush(Color.FromRgb(245, 245, 245));
                    btn.Foreground = new SolidColorBrush(Color.FromRgb(66, 66, 66));
                }
            }
            if (clickedButton != null)
            {
                clickedButton.Background = new SolidColorBrush(Color.FromRgb(33, 150, 243));
                clickedButton.Foreground = Brushes.White;
            }
        }

        private void ShowTextContent(string text)
        {
            TxtContent.Text = text;
            TxtContent.Visibility = Visibility.Visible;
            TxtContent.FontFamily = new FontFamily("Segoe UI");
            TxtContent.FontSize = 13;
            OrdersGrid.Visibility = Visibility.Collapsed;
            ProductsGrid.Visibility = Visibility.Collapsed;
            OrderButtons.Visibility = Visibility.Collapsed;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
        }

        private async Task NotifyDataChangedAsync()
        {
            if (_onDataChangedCallback != null) await _onDataChangedCallback.Invoke();
        }
    }
}