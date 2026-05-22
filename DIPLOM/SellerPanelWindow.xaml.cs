// 📁 DIPLOM/SellerPanelWindow.xaml.cs
using API.Models;
using DIPLOM.Models;
using DIPLOM.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DIPLOM
{
    public partial class SellerPanelWindow : Window
    {
        private readonly User _currentUser;
        private readonly MainWindow _mainWindow;

        // 🔹 Используем статический экземпляр (без readonly для expression-bodied property)
        private ApiService _apiService => ApiService.Instance;

        private List<OrderAdminDto> _currentOrders = new();
        private OrderAdminDto? _selectedOrder;

        // 🔹 КОНСТАНТЫ: статусы, доступные кассиру
        // 🔹 Статус "Отменен" (10) намеренно исключён из списка
        private static readonly int[] ALLOWED_SELLER_STATUSES = { 8, 9, 11 }; // Готовится, Готов, Выдан

        // 🔹 Конструктор без параметра ApiService
        public SellerPanelWindow(User user, MainWindow mainWindow)
        {
            InitializeComponent();
            _currentUser = user;
            _mainWindow = mainWindow;
            TxtSellerInfo.Text = $"Кассир: {_currentUser.Login}";
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();
        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadOrdersAsync();

        // 🔹 Загрузка заказов
        private async Task LoadOrdersAsync()
        {
            try
            {
                var orders = await _apiService.GetOrdersAsync();

                if (orders == null)
                {
                    MessageBox.Show("❌ Не удалось загрузить заказы", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                _currentOrders = orders.Select(o => new OrderAdminDto
                {
                    Id = o.Id,
                    UserId = o.UserId.HasValue ? o.UserId.Value : 0,
                    UserName = o.UserName ?? $"Пользователь #{(o.UserId.HasValue ? o.UserId.Value : 0)}",
                    StatusId = o.StatusId.HasValue ? o.StatusId.Value : 1,
                    StatusName = o.StatusName ?? "Новый",
                    TotalAmount = o.TotalAmount,
                    CreatedAt = o.CreatedAt,
                    Comment = o.Comment
                }).OrderByDescending(o => o.CreatedAt).ToList();

                OrdersGrid.ItemsSource = _currentOrders;
                Debug.WriteLine($"✅ Загружено {_currentOrders.Count} заказов");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadOrdersAsync: {ex.Message}");
                MessageBox.Show($"❌ Ошибка загрузки заказов: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 🔹 Обновление списка
        private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await LoadOrdersAsync();

        // 🔹 Просмотр товаров в заказе
        private async void BtnViewOrderItems_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("⚠️ Выберите заказ для просмотра товаров", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                Debug.WriteLine($"🔍 Запрос деталей заказа #{_selectedOrder.Id}");
                var orderDetails = await _apiService.GetOrderByIdAsync(_selectedOrder.Id);

                // 🔹 Диагностика ответа
                if (orderDetails == null)
                {
                    Debug.WriteLine("❌ orderDetails = null");
                    MessageBox.Show("❌ Не удалось загрузить детали заказа", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                Debug.WriteLine($"✅ orderDetails загруен. OrderItems: {orderDetails.OrderItems?.Count ?? 0} шт.");

                if (orderDetails.OrderItems == null)
                {
                    Debug.WriteLine("❌ orderDetails.OrderItems = null");
                    MessageBox.Show("❌ Список товаров пуст (null)", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                if (!orderDetails.OrderItems.Any())
                {
                    Debug.WriteLine("⚠️ orderDetails.OrderItems — пустой список");
                    MessageBox.Show("⚠️ В заказе нет товаров", "Информация",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 🔹 Выводим первый товар для проверки имён свойств
                var firstItem = orderDetails.OrderItems.First();
                Debug.WriteLine($"📦 Первый товар:");
                Debug.WriteLine($"   ProductName: '{firstItem.ProductName}'");
                Debug.WriteLine($"   ProductBrand: '{firstItem.ProductBrand}'");
                Debug.WriteLine($"   PriceAtTime: {firstItem.PriceAtTime}");
                Debug.WriteLine($"   Quantity: {firstItem.Quantity}");

                var itemsWindow = new OrderItemsWindow(_selectedOrder, orderDetails.OrderItems.ToList()) { Owner = this };
                itemsWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 🔹 Изменение статуса заказа — 🔹 🔹 🔹 ИСПРАВЛЕНО: без возможности отмены
        private async void BtnChangeStatus_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("⚠️ Выберите заказ для изменения статуса", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 🔹 🔹 🔹 ЗАПРЕТ: нельзя менять статус уже отменённого или выданного заказа
            if (_selectedOrder.StatusId == 3 || _selectedOrder.StatusId == 4) // Отменен или Выдан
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

                // 🔹 🔹 🔹 ФИЛЬТРАЦИЯ: оставляем только статусы, доступные кассиру
                var allowedStatuses = allStatuses
                    .Where(s => ALLOWED_SELLER_STATUSES.Contains(s.Id))
                    .ToList();

                if (!allowedStatuses.Any())
                {
                    MessageBox.Show("❌ Нет доступных статусов для изменения", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                int currentStatusId = _selectedOrder.StatusId;

                // 🔹 Если текущий статус не в списке разрешённых, не показываем диалог
                if (!ALLOWED_SELLER_STATUSES.Contains(currentStatusId) && currentStatusId != 10)
                {
                    MessageBox.Show($"⚠️ Текущий статус \"{_selectedOrder.StatusName}\" не может быть изменён кассиром",
                        "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var statusDialog = new OrderStatusDialog(allowedStatuses, currentStatusId);

                if (statusDialog.ShowDialog() == true && statusDialog.SelectedStatusId.HasValue)
                {
                    // 🔹 🔹 🔹 ДОПОЛНИТЕЛЬНАЯ ПРОВЕРКА: на всякий случай блокируем отмену на клиенте
                    if (statusDialog.SelectedStatusId.Value == 3) // ID статуса "Отменен"
                    {
                        MessageBox.Show("❌ Отмена заказа доступна только администратору", "Доступ запрещён",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    bool success = await _apiService.UpdateOrderStatusAsync(_selectedOrder.Id, statusDialog.SelectedStatusId.Value);

                    if (success)
                    {
                        MessageBox.Show($"✅ Статус заказа #{_selectedOrder.Id} успешно изменён!",
                            "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                        await LoadOrdersAsync();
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

        // 🔹 Выбор заказа в таблице
        private void OrdersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (OrdersGrid.SelectedItem is OrderAdminDto order)
            {
                _selectedOrder = order;

                // 🔹 Блокируем кнопку смены статуса для завершённых заказов
                bool isFinalStatus = order.StatusId == 3 || order.StatusId == 4; // Отменен или Выдан
                BtnChangeStatus.IsEnabled = !isFinalStatus;
                BtnViewOrderItems.IsEnabled = true;

                TxtSelectionInfo.Text = isFinalStatus
                    ? $"Выбран заказ #{order.Id} (статус: {order.StatusName})"
                    : $"Выбран заказ #{order.Id} на сумму {order.TotalAmount:C0}";
            }
            else
            {
                _selectedOrder = null;
                BtnChangeStatus.IsEnabled = false;
                BtnViewOrderItems.IsEnabled = false;
                TxtSelectionInfo.Text = "";
            }
        }
    }

    // 🔹 Окно просмотра товаров в заказе (без изменений)
    public class OrderItemsWindow : Window
    {
        public OrderItemsWindow(OrderAdminDto order, List<OrderItem> orderItems)
        {
            Title = $"📦 Заказ #{order.Id} - Товары";
            Width = 700;
            Height = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Owner = Application.Current.MainWindow;
            Background = Brushes.White;

            var mainGrid = new Grid { Margin = new Thickness(20) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var lblTitle = new TextBlock { Text = $"📋 Заказ #{order.Id}", FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
            Grid.SetRow(lblTitle, 0); mainGrid.Children.Add(lblTitle);

            var infoPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
            infoPanel.Children.Add(new TextBlock { Text = $"👤 Клиент: {order.UserName}", FontSize = 13 });
            infoPanel.Children.Add(new TextBlock { Text = $"💰 Сумма: {order.TotalAmount:C0}", FontSize = 13 });
            infoPanel.Children.Add(new TextBlock { Text = $"📅 Дата: {order.CreatedAt:dd.MM.yyyy HH:mm}", FontSize = 13 });
            infoPanel.Children.Add(new TextBlock { Text = $"📊 Статус: {order.StatusName}", FontSize = 13, FontWeight = FontWeights.SemiBold });
            Grid.SetRow(infoPanel, 1); mainGrid.Children.Add(infoPanel);

            var lblItems = new TextBlock { Text = $"🛒 Товары ({orderItems.Count}):", FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(lblItems, 2); mainGrid.Children.Add(lblItems);

            var itemsGrid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, RowBackground = Brushes.White, AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(249, 249, 249)), FontSize = 12 };

            itemsGrid.Columns.Add(new DataGridTextColumn { Header = "Товар", Binding = new System.Windows.Data.Binding("ProductName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            itemsGrid.Columns.Add(new DataGridTextColumn { Header = "Бренд", Binding = new System.Windows.Data.Binding("ProductBrand"), Width = new DataGridLength(120) });
            itemsGrid.Columns.Add(new DataGridTextColumn { Header = "Цена", Binding = new System.Windows.Data.Binding("PriceAtTime") { StringFormat = "{0:C0} ₽" }, Width = new DataGridLength(100) });
            itemsGrid.Columns.Add(new DataGridTextColumn { Header = "Кол-во", Binding = new System.Windows.Data.Binding("Quantity"), Width = new DataGridLength(70) });
            itemsGrid.Columns.Add(new DataGridTextColumn { Header = "Сумма", Binding = new System.Windows.Data.Binding("TotalPrice") { StringFormat = "{0:C0} ₽" }, Width = new DataGridLength(100) });

            itemsGrid.ItemsSource = orderItems.Select(oi => new { oi.ProductName, oi.ProductBrand, oi.PriceAtTime, oi.Quantity, TotalPrice = oi.PriceAtTime * oi.Quantity }).ToList();
            Grid.SetRow(itemsGrid, 2); mainGrid.Children.Add(itemsGrid);

            decimal total = orderItems.Sum(oi => oi.PriceAtTime * oi.Quantity);
            var lblTotal = new TextBlock { Text = $"💵 Итого: {total:C0} ₽", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80)), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 10) };
            Grid.SetRow(lblTotal, 3); mainGrid.Children.Add(lblTotal);

            var btnClose = new Button { Content = "Закрыть", Width = 100, Height = 35, Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)), Foreground = Brushes.White, BorderThickness = new Thickness(0), FontSize = 14, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            btnClose.Click += (s, e) => Close();
            Grid.SetRow(btnClose, 3); mainGrid.Children.Add(btnClose);

            Content = mainGrid;
        }
    }

    // 🔹 DTO для отображения заказа (если нет в Models)
    
}