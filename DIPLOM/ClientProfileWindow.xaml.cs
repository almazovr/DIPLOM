// 📁 DIPLOM/ClientProfileWindow.xaml.cs
using API.Models;
using DIPLOM.Models;
using DIPLOM.Services;
using DIPLOM.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static DIPLOM.Services.ApiService;

namespace DIPLOM
{
    public partial class ClientProfileWindow : Window
    {
        private readonly User _clientUser;
        private readonly MainWindow _mainWindow;
        private readonly Func<Task>? _onDataChangedCallback;

        // 🔹 Используем статический экземпляр
        private ApiService _apiService => ApiService.Instance;

        private List<CartItemDto> _cartItems = new();
        private List<FavoriteDto> _favorites = new();
        private List<Order> _orders = new();

        public ClientProfileWindow(User clientUser, MainWindow mainWindow, Func<Task>? onDataChangedCallback = null)
        {
            InitializeComponent();
            _clientUser = clientUser;
            _mainWindow = mainWindow;
            _onDataChangedCallback = onDataChangedCallback;
            LoadProfileData();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine($"🔹 ClientProfileWindow загружен для пользователя {_clientUser.Id}");
            await Task.Delay(100);
            await LoadCartDataAsync();
            await LoadFavoritesDataAsync();
            await LoadOrdersDataAsync();
        }

        private void LoadProfileData()
        {
            TxtUserInfo.Text = $"Клиент: {_clientUser.Login}";
            TxtLogin.Text = _clientUser.Login;
            TxtEmail.Text = _clientUser.Email;
            TxtPhone.Text = !string.IsNullOrEmpty(_clientUser.Phone) ? _clientUser.Phone : "Не указан";
            TxtOrdersEmpty.Text = "📋 У вас пока нет заказов.\nНачните делать заказы в каталоге!";
        }

        private async Task NotifyDataChangedAsync()
        {
            if (_onDataChangedCallback != null) await _onDataChangedCallback.Invoke();
        }

        // 🔹 🔹 🔹 ИСПРАВЛЕНО: Используем публичный метод вместо прямого доступа к приватным членам
        private async Task LoadCartDataAsync()
        {
            try
            {
                Debug.WriteLine($"🛒 Загрузка корзины для пользователя {_clientUser.Id}");
                var cartList = FindName("CartItemsList") as ItemsControl;
                if (cartList == null) { Debug.WriteLine("❌ CartItemsList не найден!"); return; }

                // 🔹 Используем публичный метод (он сам делает логирование и десериализацию)
                _cartItems = await _apiService.GetCartItemsByUserIdAsync(_clientUser.Id);

                Debug.WriteLine($"📥 API вернул: {_cartItems?.Count ?? 0} товаров");

                // 🔹 Логирование каждого товара
                if (_cartItems != null)
                {
                    foreach (var item in _cartItems)
                        Debug.WriteLine($"📦 Товар в корзине: Id={item.Id}, ProductId={item.ProductId}, Name={item.ProductName}, Qty={item.Quantity}, Price={item.ProductPrice}");
                }

                if (_cartItems == null || !_cartItems.Any()) { ShowCartEmpty(); return; }

                await Dispatcher.InvokeAsync(() =>
                {
                    cartList.ItemsSource = null;
                    cartList.ItemsSource = _cartItems;
                    CalculateCartTotal();
                    Debug.WriteLine("✅ CartItemsList.ItemsSource установлен");
                });
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка: {ex.Message}"); ShowCartEmpty(); }
        }

        private async Task LoadFavoritesDataAsync()
        {
            try
            {
                Debug.WriteLine($"❤️ Загрузка избранного для пользователя {_clientUser.Id}");
                var favList = FindName("FavoritesList") as ItemsControl;
                if (favList == null) return;

                _favorites = await _apiService.GetFavoritesByUserIdAsync(_clientUser.Id);
                if (_favorites == null || !_favorites.Any()) { ShowFavoritesEmpty(); return; }

                await Dispatcher.InvokeAsync(() =>
                {
                    favList.ItemsSource = null;
                    favList.ItemsSource = _favorites;
                    if (FindName("TxtFavoritesCount") is TextBlock txtCount)
                        txtCount.Text = _favorites.Count.ToString();
                });
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка: {ex.Message}"); ShowFavoritesEmpty(); }
        }

        private async Task LoadOrdersDataAsync()
        {
            try
            {
                Debug.WriteLine($"📋 Загрузка истории заказов для пользователя {_clientUser.Id}");

                var orders = await _apiService.GetOrdersByUserIdAsync(_clientUser.Id);

                // 🔹 Обрабатываем все случаи
                if (orders == null)
                {
                    ShowOrdersEmpty("❌ Не удалось загрузить историю заказов");
                    return;
                }

                if (!orders.Any())
                {
                    ShowOrdersEmpty("📋 У вас пока нет заказов.\nНачните делать заказы в каталоге!");
                    return;
                }

                // Фильтруем и сортируем
                _orders = orders
                    .Where(o => o.UserId == _clientUser.Id)
                    .OrderByDescending(o => o.CreatedAt)
                    .ToList();

                Debug.WriteLine($"✅ Загружено {_orders.Count} заказов");

                await Dispatcher.InvokeAsync(() =>
                {
                    if (FindName("OrdersList") is ItemsControl ordersList)
                    {
                        ordersList.ItemsSource = null;
                        ordersList.ItemsSource = _orders;
                    }
                    if (FindName("TxtOrdersEmpty") is TextBlock txtEmpty)
                        txtEmpty.Visibility = Visibility.Collapsed;
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadOrdersDataAsync: {ex.Message}");
                ShowOrdersEmpty($"❌ Ошибка загрузки: {ex.Message}");
            }
        }

        private string GetOrderStatusName(Order order)
        {
            if (order == null) return "Неизвестно";
            if (order.Status != null && !string.IsNullOrWhiteSpace(order.Status.Name)) return order.Status.Name;
            return "Новый";
        }

        private void ShowCartEmpty()
        {
            if (FindName("CartItemsList") is ItemsControl cartList) cartList.ItemsSource = null;
            if (FindName("TxtCartTotal") is TextBlock txtTotal) txtTotal.Text = "0 ₽";
            if (FindName("TxtCartEmpty") is TextBlock txtEmpty) txtEmpty.Visibility = Visibility.Visible;
        }

        private void ShowFavoritesEmpty()
        {
            if (FindName("FavoritesList") is ItemsControl favList) favList.ItemsSource = null;
            if (FindName("TxtFavoritesCount") is TextBlock txtCount) txtCount.Text = "0";
        }

        private void ShowOrdersEmpty(string message)
        {
            if (FindName("OrdersList") is ItemsControl ordersList) ordersList.ItemsSource = null;
            if (FindName("TxtOrdersEmpty") is TextBlock txtEmpty) { txtEmpty.Text = message; txtEmpty.Visibility = Visibility.Visible; }
        }

        private void CalculateCartTotal()
        {
            if (_cartItems != null && _cartItems.Any())
            {
                decimal total = _cartItems.Sum(i => i.ProductPrice * i.Quantity);
                if (FindName("TxtCartTotal") is TextBlock txtTotal) txtTotal.Text = $"{total:C0} ₽";
            }
            else { if (FindName("TxtCartTotal") is TextBlock txtTotal) txtTotal.Text = "0 ₽"; }
        }

        private async void BtnIncrease_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int cartItemId)
            {
                var item = _cartItems.FirstOrDefault(c => c.Id == cartItemId);
                if (item != null && await _apiService.UpdateCartItemAsync(item.Id, item.Quantity + 1))
                { await LoadCartDataAsync(); await NotifyDataChangedAsync(); }
                else MessageBox.Show("❌ Не удалось обновить количество", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnDecrease_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int cartItemId)
            {
                var item = _cartItems.FirstOrDefault(c => c.Id == cartItemId);
                if (item != null && item.Quantity > 1 && await _apiService.UpdateCartItemAsync(item.Id, item.Quantity - 1))
                { await LoadCartDataAsync(); await NotifyDataChangedAsync(); }
                else MessageBox.Show("❌ Не удалось обновить количество", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRemoveFromCart_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int cartItemId)
            {
                if (MessageBox.Show("Удалить товар из корзины?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    if (await _apiService.DeleteCartItemAsync(cartItemId)) { await LoadCartDataAsync(); await NotifyDataChangedAsync(); }
                    else MessageBox.Show("❌ Не удалось удалить товар", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnAddFromFavoriteToCart_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int productId)
            {
                try
                {
                    if (await _apiService.MoveFavoriteToCartAsync(_clientUser.Id, productId))
                    {
                        var favItem = _favorites.FirstOrDefault(f => f.ProductId == productId);
                        if (favItem != null)
                        {
                            MessageBox.Show($"✅ «{favItem.ProductName}» добавлен в корзину!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                            await LoadCartDataAsync(); await LoadFavoritesDataAsync(); await NotifyDataChangedAsync();
                        }
                    }
                    else MessageBox.Show("❌ Не удалось добавить товар в корзину", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch (Exception ex) { MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }

        private async void BtnRemoveFromFavorites_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int favoriteId)
            {
                if (MessageBox.Show("Убрать товар из избранного?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    if (!await _apiService.RemoveFromFavoritesAsync(favoriteId))
                        MessageBox.Show("❌ Не удалось удалить товар из избранного", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    else await LoadFavoritesDataAsync();
                }
            }
        }

        private async void BtnCheckout_Click(object sender, RoutedEventArgs e)
        {
            if (_cartItems == null || !_cartItems.Any())
            {
                MessageBox.Show("⚠️ Корзина пуста!", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal total = _cartItems.Sum(i => i.ProductPrice * i.Quantity);

            try
            {
                Debug.WriteLine($"🛒 Оформление заказа: пользователь {_clientUser.Id}, сумма {total:C0}");

                // 🔹 Создаём заказ
                var order = await _apiService.CreateOrderAsync(_clientUser.Id, "Ожидает оплаты");

                // 🔹 🔹 🔹 ПРОВЕРКА: если заказ не создан — показываем ошибку
                if (order == null)
                {
                    MessageBox.Show(
                        "❌ Не удалось создать заказ.\n\n" +
                        "Возможные причины:\n" +
                        "• Товар закончился на складе\n" +
                        "• Ошибка соединения с сервером\n\n" +
                        "Попробуйте позже или обратитесь в поддержку.",
                        "Ошибка оформления",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                Debug.WriteLine($"✅ Заказ #{order.Id} создан, переходим к оплате");

                // 🔹 Открываем окно оплаты
                var paymentWindow = new PaymentWindow(ApiService.Instance, order);
                var paymentResult = paymentWindow.ShowDialog();

                if (paymentResult == true)
                {
                    await _apiService.ClearCartAsync(_clientUser.Id);
                    MessageBox.Show($"✅ Заказ #{order.Id} успешно оплачен!", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    await LoadCartDataAsync();
                    await LoadOrdersDataAsync();
                    await NotifyDataChangedAsync();

                    if (FindName("OrdersTab") is TabItem ordersTab)
                        ordersTab.IsSelected = true;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка оформления: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnOrderDetails_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int orderId)
            {
                try
                {
                    var order = await _apiService.GetOrderByIdAsync(orderId);
                    if (order != null)
                    {
                        if (order.UserId != _clientUser.Id) { MessageBox.Show("❌ Доступ к этому заказу запрещён", "Ошибка доступа", MessageBoxButton.OK, MessageBoxImage.Error); return; }
                        string statusName = GetOrderStatusName(order);
                        string itemsList = order.OrderItems != null && order.OrderItems.Any() ? string.Join("\n", order.OrderItems.Select(i => $"• {i.ProductName} × {i.Quantity} = {i.PriceAtTime * i.Quantity:C0} ₽")) : "Список товаров недоступен";
                        MessageBox.Show($"📋 Заказ №{order.Id}\n\n📅 Дата: {(order.CreatedAt?.ToString("dd.MM.yyyy HH:mm") ?? "—")}\n📊 Статус: {statusName}\n💰 Сумма: {order.TotalAmount:C0} ₽\n\n📦 Состав заказа:\n{itemsList}\n\n💬 Комментарий: {order.Comment ?? "—"}", "Детали заказа", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else MessageBox.Show("❌ Не удалось загрузить детали заказа", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch (Exception ex) { MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }

        public async Task RefreshOrdersAsync() { await LoadOrdersDataAsync(); }
        private void BtnBackToCatalog_Click(object sender, RoutedEventArgs e) { _mainWindow.Show(); _mainWindow.Activate(); this.Close(); }
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Вы действительно хотите выйти из профиля?", "Подтверждение выхода", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            { _mainWindow.LogoutUser(); _mainWindow.Show(); _mainWindow.Activate(); this.Close(); }
        }
    }
}