// 📁 DIPLOM/MainWindow.xaml.cs
using API.Models;
using DIPLOM.Models;
using DIPLOM.Converters;
using DIPLOM.Services;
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
    public partial class MainWindow : Window
    {
        // 🔹 Используем статический экземпляр ApiService (синглтон)
        private ApiService _apiService => ApiService.Instance;

        private List<Product> _allProducts = new();
        private List<ProductCategory> _allCategories = new();

        private readonly Dictionary<int, FrameworkElement> _categoryAnchors = new();
        private readonly Dictionary<int, Button> _categoryButtons = new();
        private Button _allButton;

        private bool _isLoading;
        private int _currentCategoryId = 0;
        private int _selectedCategoryId = 0;
        private User? _currentUser;

        public MainWindow()
        {
            InitializeComponent();
            // 🔹 Не создаём новый экземпляр — используем синглтон через свойство выше
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshDataAsync();
            UpdateAuthUI();
        }

        // 🔹 ПУБЛИЧНЫЙ МЕТОД: Обновление данных (вызывается из дочерних окон)
        public async Task RefreshDataAsync()
        {
            if (_isLoading) return;
            _isLoading = true;

            try
            {
                UpdateStatus("🔄 Обновление данных...", Brushes.Gray);

                var pTask = LoadProductsAsync();
                var cTask = LoadCategoriesAsync();
                await Task.WhenAll(pTask, cTask);

                if (_allProducts.Any() && _allCategories.Any())
                {
                    DisplayGroupedProducts();
                    MainScroll.ScrollChanged += MainScroll_ScrollChanged;
                }
            }
            finally
            {
                _isLoading = false;
            }
        }

        private async Task LoadProductsAsync()
        {
            var products = await _apiService.GetProductsAsync();
            if (products != null)
            {
                _allProducts = products;
                UpdateStatus($"✅ Загружено {products.Count} товаров", Brushes.Green);
            }
            else
            {
                UpdateStatus("❌ Не удалось загрузить товары", Brushes.Red);
            }
        }

        private async Task LoadCategoriesAsync()
        {
            var categories = await _apiService.GetCategoriesAsync();
            if (categories == null) return;

            _allCategories = categories;
            var panel = FindName("FilterPanel") as StackPanel;
            if (panel == null) return;

            panel.Children.Clear();
            _categoryButtons.Clear();

            _allButton = new Button
            {
                Content = "🏠 Все",
                Tag = 0,
                Style = FindResource("CategoryButtonActiveStyle") as Style
            };
            _allButton.Click += CategoryFilter_Click;
            panel.Children.Add(_allButton);

            foreach (var cat in _allCategories.OrderBy(c => c.Order ?? 999))
            {
                var btn = new Button
                {
                    Content = cat.Name,
                    Tag = cat.Id,
                    Style = FindResource("CategoryButtonStyle") as Style
                };
                btn.Click += CategoryFilter_Click;
                _categoryButtons[cat.Id] = btn;
                panel.Children.Add(btn);
            }
        }

        private void DisplayGroupedProducts()
        {
            _categoryAnchors.Clear();
            var displayList = new List<CategoryWithProducts>();

            var productsToDisplay = _selectedCategoryId == 0
                ? _allProducts
                : _allProducts.Where(p => p.CategoryId == _selectedCategoryId).ToList();

            // 🔹 СКЛАД: Скрываем товары с 0 остатком для обычных пользователей
            if (_currentUser?.RoleId != 5 && _currentUser?.RoleId != 8)
            {
                productsToDisplay = productsToDisplay.Where(p => p.StockQuantity > 0).ToList();
            }

            var grouped = productsToDisplay
                .GroupBy(p => p.CategoryId)
                .OrderBy(g => _allCategories.FirstOrDefault(c => c.Id == g.Key)?.Order ?? 999);

            foreach (var group in grouped)
            {
                var cat = _allCategories.FirstOrDefault(c => c.Id == group.Key);
                if (cat != null)
                {
                    displayList.Add(new CategoryWithProducts
                    {
                        Id = cat.Id,
                        Name = cat.Name,
                        Description = cat.Description,
                        Products = group.OrderBy(p => p.Name).ToList()
                    });
                }
            }

            ProductsGrid.ItemsSource = displayList;
            ProductsGrid.UpdateLayout();
            UpdateCategoryAnchors();
        }

        private void UpdateCategoryAnchors()
        {
            _categoryAnchors.Clear();

            foreach (var item in ProductsGrid.Items)
            {
                if (item is CategoryWithProducts category)
                {
                    var container = ProductsGrid.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                    if (container != null)
                    {
                        _categoryAnchors[category.Id] = container;
                    }
                }
            }
        }

        private void CategoryFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int catId)
            {
                _selectedCategoryId = catId;
                _currentCategoryId = catId;

                UpdateActiveCategoryButton(catId);
                DisplayGroupedProducts();

                if (catId == 0)
                {
                    MainScroll?.ScrollToTop();
                    UpdateStatus("📋 Все товары", Brushes.Gray);
                }
                else if (_categoryAnchors.TryGetValue(catId, out var anchor))
                {
                    anchor.BringIntoView();
                    var catName = _allCategories.FirstOrDefault(c => c.Id == catId)?.Name;
                    UpdateStatus($"📁 {catName}", Brushes.Gray);
                }
                else
                {
                    MainScroll?.ScrollToTop();
                }
            }
        }

        private void MainScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_selectedCategoryId != 0) return;
            if (!_categoryAnchors.Any()) return;

            var scrollViewer = sender as ScrollViewer;
            if (scrollViewer == null) return;

            double viewportTop = scrollViewer.VerticalOffset;
            double viewportBottom = viewportTop + scrollViewer.ViewportHeight;

            int visibleCategoryId = 0;
            double maxVisibility = 0;

            foreach (var kvp in _categoryAnchors)
            {
                var anchor = kvp.Value;
                var transform = anchor.TransformToVisual(scrollViewer);
                var position = transform.Transform(new Point(0, 0));

                double headerTop = position.Y;
                double headerBottom = headerTop + anchor.ActualHeight;

                double visiblePart = 0;
                if (headerBottom > viewportTop && headerTop < viewportBottom)
                {
                    visiblePart = System.Math.Min(headerBottom, viewportBottom) - System.Math.Max(headerTop, viewportTop);
                }

                if (visiblePart > maxVisibility)
                {
                    maxVisibility = visiblePart;
                    visibleCategoryId = kvp.Key;
                }
            }

            if (visibleCategoryId != _currentCategoryId)
            {
                _currentCategoryId = visibleCategoryId;
                UpdateActiveCategoryButton(visibleCategoryId);
            }
        }

        private void UpdateActiveCategoryButton(int categoryId)
        {
            if (_allButton != null)
            {
                _allButton.Style = categoryId == 0
                    ? FindResource("CategoryButtonActiveStyle") as Style
                    : FindResource("CategoryButtonStyle") as Style;
            }

            foreach (var kvp in _categoryButtons)
            {
                kvp.Value.Style = kvp.Key == categoryId
                    ? FindResource("CategoryButtonActiveStyle") as Style
                    : FindResource("CategoryButtonStyle") as Style;
            }
        }

        // ==========================================
        // 🔹 ОБРАБОТЧИКИ СОБЫТИЙ
        // ==========================================

        private void ProductCard_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is Product product)
            {
                // 🔹 Проверка: если товара нет на складе — не открывать детальное окно (для клиентов)
                if ((_currentUser?.RoleId != 5 && _currentUser?.RoleId != 8) && product.StockQuantity <= 0)
                {
                    MessageBox.Show("⚠️ Товар временно отсутствует на складе", "Нет в наличии",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                this.Hide();
                var detailWindow = new ProductDetailWindow(product.Id, this);
                detailWindow.Show();
            }
        }

        private async void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (_currentUser == null)
            {
                MessageBox.Show("⚠️ Для добавления в корзину необходимо войти в систему", "Требуется авторизация",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                BtnLogin_Click(sender, e);
                return;
            }

            if (sender is Button btn && btn.Tag is int productId)
            {
                var product = _allProducts.FirstOrDefault(p => p.Id == productId);
                if (product != null)
                {
                    // 🔹 Проверка наличия на складе
                    if (product.StockQuantity <= 0)
                    {
                        MessageBox.Show("⚠️ Товар отсутствует на складе", "Нет в наличии",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    try
                    {
                        var result = await _apiService.AddToCartAsync(_currentUser.Id, product.Id, 1);
                        if (result != null)
                            MessageBox.Show($"✅ «{product.Name}» добавлен в корзину!", "Успешно",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        else
                            MessageBox.Show("❌ Не удалось добавить товар в корзину", "Ошибка",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    catch (System.Exception ex)
                    {
                        MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private async void BtnToggleFavorite_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (_currentUser == null)
            {
                MessageBox.Show("⚠️ Для добавления в избранное необходимо войти в систему", "Требуется авторизация",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                BtnLogin_Click(sender, e);
                return;
            }

            if (sender is Button btn && btn.Tag is int productId)
            {
                var product = _allProducts.FirstOrDefault(p => p.Id == productId);
                if (product == null) return;

                try
                {
                    bool isInFavorites = await _apiService.IsInFavoritesAsync(_currentUser.Id, productId);
                    if (isInFavorites)
                    {
                        var favorites = await _apiService.GetFavoritesByUserIdAsync(_currentUser.Id);
                        var favItem = favorites?.FirstOrDefault(f => f.ProductId == productId);
                        if (favItem != null && await _apiService.RemoveFromFavoritesAsync(favItem.Id))
                        {
                            btn.Content = "🤍";
                            btn.ToolTip = "Добавить в избранное";
                            MessageBox.Show($"❌ «{product.Name}» удалён из избранного", "Удалено",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                    else
                    {
                        if (await _apiService.AddToFavoritesAsync(_currentUser.Id, productId))
                        {
                            btn.Content = "❤️";
                            btn.ToolTip = "Убрать из избранного";
                            MessageBox.Show($"✅ «{product.Name}» добавлен в избранное!", "Успешно",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnCart_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser == null)
            {
                MessageBox.Show("⚠️ Для просмотра корзины необходимо войти в систему", "Требуется авторизация",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                BtnLogin_Click(sender, e);
                return;
            }
            OpenWindowWithRefresh(new ClientProfileWindow(_currentUser, this, RefreshDataAsync));
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            var loginWin = new LoginWindow { Owner = this };
            if (loginWin.ShowDialog() == true && loginWin.AuthenticatedUser != null)
            {
                _currentUser = loginWin.AuthenticatedUser;

                // 🔹 🔹 🔹 ОТЛАДКА: добавьте эти строки
                Debug.WriteLine($"🎯 DEBUG: User={_currentUser.Login}, RoleId={_currentUser.RoleId}, TargetPage='{loginWin.TargetPage}'");

                UpdateAuthUI();
                NavigateToRolePage(loginWin.TargetPage);
            }
        }

        private void BtnAdminPanel_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser != null && _currentUser.RoleId == 5)
            {
                OpenAdminPanel();
            }
            else
            {
                var loginWin = new LoginWindow { Owner = this };
                if (loginWin.ShowDialog() == true && loginWin.AuthenticatedUser != null)
                {
                    _currentUser = loginWin.AuthenticatedUser;
                    UpdateAuthUI();
                    if (_currentUser.RoleId == 5) OpenAdminPanel();
                    else MessageBox.Show("⚠️ Доступ только для Admin", "Доступ запрещён",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BtnProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser == null) return;

            if (_currentUser.RoleId == 1)       // 🔹 Менеджер
                OpenManagerPanel();
            else if (_currentUser.RoleId == 6)  // 🔹 Клиент
                OpenClientProfile();
            else if (_currentUser.RoleId == 5)  // 🔹 Админ
                OpenAdminPanel();
            else if (_currentUser.RoleId == 3)  // 🔹 Кассир (Seller)
                OpenSellerPanel();
            else if (_currentUser.RoleId == 4)  // 🔹 Склад
                OpenWarehousePanel();
            else
            {
                string roleName = GetRoleNameById(_currentUser.RoleId);
                MessageBox.Show($"Панель для роли '{roleName}' в разработке", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Вы действительно хотите выйти из профиля?", "Подтверждение выхода",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                LogoutUser();
            }
        }

        // ==========================================
        // 🔹 ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ
        // ==========================================

        public void LogoutUser()
        {
            _currentUser = null;
            UpdateAuthUI();
            UpdateStatus("👋 Вы вышли из системы", Brushes.Gray);
        }

        public User? GetCurrentUser() => _currentUser;

        // 🔹 УНИВЕРСАЛЬНЫЙ МЕТОД: Открытие окна с авто-обновлением данных
        private void OpenWindowWithRefresh(Window window)
        {
            window.Closed += (s, args) =>
            {
                this.Show();
                this.Activate();
                _ = RefreshDataAsync(); // 🔹 Авто-обновление после закрытия
            };
            this.Hide();
            window.Show();
        }

        private void OpenAdminPanel()
        {
            OpenWindowWithRefresh(new AdminPanelWindow(_currentUser, RefreshDataAsync));
        }

        private void OpenManagerPanel()
        {
            OpenWindowWithRefresh(new ManagerPanelWindow(_currentUser, this, RefreshDataAsync));
        }

        private void OpenSellerPanel()
        {
            if (_currentUser == null || _currentUser.RoleId != 3)
            {
                MessageBox.Show("⚠️ Доступ только для кассиров", "Доступ запрещён",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            OpenWindowWithRefresh(new SellerPanelWindow(_currentUser, this));
        }

        private void OpenClientProfile()
        {
            if (_currentUser == null || _currentUser.RoleId != 3)
            {
                MessageBox.Show("⚠️ Доступ только для клиентов", "Доступ запрещён",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            OpenWindowWithRefresh(new ClientProfileWindow(_currentUser, this, RefreshDataAsync));
        }

        // 🔹 Открытие панели склада
        private void OpenWarehousePanel()
        {
            if (_currentUser == null || _currentUser.RoleId != 4)
            {
                MessageBox.Show("⚠️ Доступ только для склада", "Доступ запрещён",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            OpenWindowWithRefresh(new WarehousePanelWindow(_currentUser, this, RefreshDataAsync));
        }

        private void UpdateAuthUI()
        {
            if (_currentUser != null)
            {
                BtnLogin.Visibility = Visibility.Collapsed;
                PanelUser.Visibility = Visibility.Visible;
                TxtUser.Text = $"{_currentUser.Login} • {GetRoleNameById(_currentUser.RoleId)}";

                // 🔹 Показываем корзину для клиентов и кассиров
                if (BtnCart != null)
                {
                    BtnCart.Visibility = (_currentUser.RoleId == 6 || _currentUser.RoleId == 3)
                        ? Visibility.Visible : Visibility.Collapsed;
                }

                // 🔹 Профиль доступен: Админ (5), Менеджер (2), Клиент (6), Кассир (7), Склад (8)
                if (BtnProfile != null)
                {
                    BtnProfile.Visibility = (_currentUser.RoleId == 5 || _currentUser.RoleId == 2 ||
                                            _currentUser.RoleId == 6 || _currentUser.RoleId == 3 ||
                                            _currentUser.RoleId == 4)
                        ? Visibility.Visible : Visibility.Collapsed;
                }

                // 🔹 Админ-панель только для админов
                if (BtnAdminPanel != null)
                    BtnAdminPanel.Visibility = _currentUser.RoleId == 5 ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                BtnLogin.Visibility = Visibility.Visible;
                PanelUser.Visibility = Visibility.Collapsed;
                if (BtnAdminPanel != null) BtnAdminPanel.Visibility = Visibility.Collapsed;
                if (BtnProfile != null) BtnProfile.Visibility = Visibility.Collapsed;
                if (BtnCart != null) BtnCart.Visibility = Visibility.Collapsed;
            }
        }

        private string GetRoleNameById(int? roleId) => roleId switch
        {
            1 => "ManagerPanel",
            5 => "AdminPanel",
            6 => "ClientProfile",
            3 => "SellerPanel",
            4 => "WarehousePanel",
            _ => "MainWindow"
        };

        private void NavigateToRolePage(string? targetPage)
        {
            switch (targetPage)
            {
                case "AdminPanel": OpenAdminPanel(); break;
                case "ManagerPanel": OpenManagerPanel(); break;
                case "ClientProfile": OpenClientProfile(); break;
                case "SellerPanel": OpenSellerPanel(); break;
                case "WarehousePanel": OpenWarehousePanel(); break;
                default:
                    if (_currentUser?.RoleId == 1) OpenManagerPanel();
                    else if (_currentUser?.RoleId == 6) OpenClientProfile();
                    else if (_currentUser?.RoleId == 3) OpenSellerPanel();
                    else if (_currentUser?.RoleId == 4) OpenWarehousePanel();
                    else MessageBox.Show($"Добро пожаловать, {_currentUser?.Login}!", "Успешный вход",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    break;
            }
        }

        private void UpdateStatus(string text, Brush color)
        {
            if (Dispatcher.CheckAccess())
            {
                StatusText.Text = text;
                StatusText.Foreground = color;
            }
            else
            {
                Dispatcher.Invoke(() => { StatusText.Text = text; StatusText.Foreground = color; });
            }
        }

    } // 🔹 ЗАКРЫТИЕ КЛАССА MainWindow

    public class CategoryWithProducts
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<Product> Products { get; set; } = new();
    }

    public class ProductTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? HeaderTemplate { get; set; }
        public DataTemplate? ProductTemplate { get; set; }
        public override DataTemplate SelectTemplate(object item, DependencyObject container) =>
            item is CategoryWithProducts ? HeaderTemplate : ProductTemplate;
    }
}