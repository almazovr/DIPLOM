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
using System.Windows.Media.Imaging;
using static DIPLOM.Services.ApiService;

namespace DIPLOM;

public partial class AdminPanelWindow : Window
{
    private readonly User? _currentUser;
    private readonly Func<Task>? _onDataChangedCallback;

    private ApiService _apiService => ApiService.Instance;

    private List<ProductExportDto> _productsForExport = new();
    private List<ProductGridDto> _currentProducts = new();
    private ProductGridDto? _selectedProduct;

    private List<OrderAdminDto> _currentOrders = new();
    private OrderAdminDto? _selectedOrder;

    private List<UserGridDto> _currentUsers = new();
    private UserGridDto? _selectedUser;
    private List<Role> _availableRoles = new();

    public AdminPanelWindow(User? user, Func<Task>? onDataChangedCallback = null)
    {
        InitializeComponent();
        _currentUser = user;
        _onDataChangedCallback = onDataChangedCallback;

        if (_currentUser != null)
        {
            TxtAdminInfo.Text = $"Администратор: {_currentUser.Login} ({_currentUser.Email})";
        }
    }

    private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();

    private async void BtnUsers_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "👥 Управление пользователями";
        ProductButtons.Visibility = Visibility.Collapsed;
        OrderButtons.Visibility = Visibility.Collapsed;
        UserButtons.Visibility = Visibility.Visible;
        TxtSelectionInfo.Visibility = Visibility.Collapsed;
        await LoadUsersForGridAsync();
    }

    private async void BtnStats_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "📊 Статистика";
        ShowTextContent("🔄 Загрузка статистики...");

        try
        {
            var stats = await _apiService.GetAdminStatsAsync();
            if (stats == null)
            {
                Debug.WriteLine("⚠️ Эндпоинт /api/Admin/stats не доступен, используем локальный расчёт");
                stats = await _apiService.CalculateAdminStatsLocallyAsync();
            }

            if (stats != null)
            {
                string statsText = $@"
📈 Общая статистика системы

👥 Пользователи
   • Всего зарегистрировано: {stats.TotalUsers:N0}

📦 Заказы
   • Всего оформлено: {stats.TotalOrders:N0}

💰 Финансы
   • Средний чек: {stats.AverageCheck:C0} ₽

🍽️ Популярное блюдо
   • {stats.MostPopularProduct ?? "Нет данных"}
   • Заказано: {stats.PopularProductOrders} раз

📅 Данные актуальны на: {DateTime.Now:dd.MM.yyyy HH:mm}
";
                ShowTextContent(statsText.Trim());
            }
            else
            {
                ShowTextContent("❌ Не удалось загрузить статистику. Проверьте подключение к серверу.");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 Ошибка загрузки статистики: {ex.Message}");
            ShowTextContent($"❌ Ошибка: {ex.Message}");
        }
    }

    private async void BtnProducts_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "📦 Управление товарами";
        ProductButtons.Visibility = Visibility.Visible;
        OrderButtons.Visibility = Visibility.Collapsed;
        UserButtons.Visibility = Visibility.Collapsed;
        TxtSelectionInfo.Visibility = Visibility.Collapsed;
        await LoadProductsForGridAsync();
    }

    private async void BtnOrders_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "📋 Управление заказами";
        ProductButtons.Visibility = Visibility.Collapsed;
        OrderButtons.Visibility = Visibility.Visible;
        UserButtons.Visibility = Visibility.Collapsed;
        TxtSelectionInfo.Visibility = Visibility.Collapsed;
        await LoadOrdersForGridAsync();
    }

    private async Task NotifyDataChangedAsync()
    {
        if (_onDataChangedCallback != null) await _onDataChangedCallback.Invoke();
    }

    // ==========================================
    // 🔹 УПРАВЛЕНИЕ ПОЛЬЗОВАТЕЛЯМИ
    // ==========================================

    private async Task LoadUsersForGridAsync()
    {
        try
        {
            TxtContent.Visibility = Visibility.Collapsed;
            ProductsGrid.Visibility = Visibility.Collapsed;
            OrdersGrid.Visibility = Visibility.Collapsed;

            var usersTask = _apiService.GetUsersAsync();
            var rolesTask = _apiService.GetRolesAsync();
            await Task.WhenAll(usersTask, rolesTask);

            var users = usersTask.Result;
            _availableRoles = rolesTask.Result ?? new List<Role>();

            if (users == null)
            {
                ShowTextContent("❌ Не удалось загрузить пользователей");
                return;
            }

            var roleDict = _availableRoles.ToDictionary(r => r.Id, r => r.Name);
            _currentUsers = users.Select(u => new UserGridDto
            {
                Id = u.Id,
                Login = u.Login,
                Email = u.Email,
                Phone = u.Phone ?? "—",
                RoleName = roleDict.TryGetValue(u.RoleId ?? 0, out var roleName) ? roleName : "—",
                RoleId = u.RoleId ?? 0,
                IsActive = u.IsActive ?? true,
                CreatedAt = u.CreatedAt
            }).ToList();

            TxtSectionTitle.Text = $"👥 Пользователи ({_currentUsers.Count})";
            _selectedUser = null;
            TxtSelectionInfo.Text = "";
            Debug.WriteLine($"✅ Загружено {_currentUsers.Count} пользователей");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 Ошибка LoadUsersForGridAsync: {ex.Message}");
            ShowTextContent($"❌ Ошибка загрузки пользователей: {ex.Message}");
        }
    }

    private async void BtnExportUsers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_currentUsers.Any()) await LoadUsersForGridAsync();
            if (!_currentUsers.Any())
            {
                MessageBox.Show("❌ Нет данных для экспорта", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var saveDialog = new SaveFileDialog
            {
                Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
                FileName = $"users_export_{DateTime.Now:yyyy-MM-dd_HH-mm}.csv",
                Title = "Экспорт пользователей"
            };

            if (saveDialog.ShowDialog() == true)
            {
                bool success = ExportUsersToCsv(_currentUsers, saveDialog.FileName);
                MessageBox.Show(success
                    ? $"✅ Успешно экспортировано {_currentUsers.Count} пользователей!"
                    : "❌ Ошибка при сохранении файла",
                    success ? "Экспорт завершён" : "Ошибка", MessageBoxButton.OK,
                    success ? MessageBoxImage.Information : MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool ExportUsersToCsv(List<UserGridDto> users, string filePath)
    {
        try
        {
            using var writer = new StreamWriter(filePath, false, Encoding.UTF8);
            writer.WriteLine("ID;Логин;Email;Телефон;Роль;Активен;Дата создания");
            foreach (var u in users)
            {
                string EscapeCsv(string value) => $"\"{(value ?? "").Replace("\"", "\"\"").Replace(";", ",")}\"";
                writer.WriteLine($"{u.Id};" +
                    $"{EscapeCsv(u.Login)};" +
                    $"{EscapeCsv(u.Email)};" +
                    $"{EscapeCsv(u.Phone)};" +
                    $"{EscapeCsv(u.RoleName)};" +
                    $"{(u.IsActive ? "Да" : "Нет")};" +
                    $"{u.CreatedAt:yyyy-MM-dd HH:mm:ss}");
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 Ошибка ExportUsersToCsv: {ex.Message}");
            return false;
        }
    }

    private async void BtnCreateUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_availableRoles.Any())
                _availableRoles = await _apiService.GetRolesAsync() ?? new List<Role>();

            if (!_availableRoles.Any())
            {
                MessageBox.Show("❌ Не удалось загрузить список ролей", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var dialog = new UserEditDialog(_availableRoles);
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                var createDto = new UserCreateDto
                {
                    Login = dialog.Result.Login,
                    Email = dialog.Result.Email,
                    Password = dialog.Password,
                    Phone = dialog.Result.Phone != "—" ? dialog.Result.Phone : null,
                    RoleId = dialog.SelectedRoleId,
                    IsActive = dialog.Result.IsActive
                };

                var createdUser = await _apiService.CreateUserAsync(createDto);
                if (createdUser != null)
                {
                    MessageBox.Show($"✅ Пользователь «{createdUser.Login}» успешно создан!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    await NotifyDataChangedAsync();
                    await LoadUsersForGridAsync();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось создать пользователя на сервере", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains("users_login_key") || ex.Message.Contains("уникальности") || ex.Message.Contains("уже существует"))
            {
                MessageBox.Show("❌ Пользователь с таким логином или email уже существует!\n\nПожалуйста, выберите другой логин или email.", "Дубликат данных", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка создания", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    // ==========================================
    // 🔹 УПРАВЛЕНИЕ ТОВАРАМИ
    // ==========================================

    private async void BtnCreateProduct_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var categories = await _apiService.GetCategoriesAsync();
            if (categories == null)
            {
                MessageBox.Show("❌ Не удалось загрузить категории", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var dialog = new ProductEditDialog(categories);
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                var createDto = new ProductCreateDto
                {
                    Name = dialog.Result.Name,
                    Brand = dialog.Result.Brand != "—" ? dialog.Result.Brand : null,
                    Price = dialog.Result.Price,
                    NewPrice = dialog.Result.NewPrice,  // 🔹 НОВАЯ ЦЕНА
                    CategoryId = dialog.SelectedCategoryId,
                    IsActive = dialog.Result.IsActive,
                    Description = "",
                    Image = dialog.ImageUrl,
                    Attributes = null
                };

                var createdProduct = await _apiService.CreateProductAsync(createDto);
                if (createdProduct != null)
                {
                    MessageBox.Show($"✅ Товар «{createdProduct.Name}» успешно создан!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    await NotifyDataChangedAsync();
                    await LoadProductsForGridAsync();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось создать товар на сервере", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка создания", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnEditProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProduct == null)
        {
            MessageBox.Show("⚠️ Выберите товар для редактирования", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var categories = await _apiService.GetCategoriesAsync();
            if (categories == null) return;

            var dialog = new ProductEditDialog(categories, _selectedProduct);
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                var updateDto = new ProductUpdateDto
                {
                    Name = dialog.Result.Name,
                    Brand = dialog.Result.Brand != "—" ? dialog.Result.Brand : null,
                    Price = dialog.Result.Price,
                    NewPrice = dialog.Result.NewPrice,  // 🔹 НОВАЯ ЦЕНА
                    CategoryId = dialog.SelectedCategoryId,
                    IsActive = dialog.Result.IsActive,
                    Description = "",
                    Image = dialog.ImageUrl,
                    Attributes = null
                };

                bool success = await _apiService.UpdateProductAsync(_selectedProduct.Id, updateDto);
                if (success)
                {
                    MessageBox.Show($"✅ Товар «{dialog.Result.Name}» успешно обновлён!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    await NotifyDataChangedAsync();
                    await LoadProductsForGridAsync();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось обновить товар на сервере", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка редактирования", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnDeleteProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProduct == null)
        {
            MessageBox.Show("⚠️ Выберите товар для удаления", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = MessageBox.Show(
            $"Вы действительно хотите удалить товар:\n\n📦 {_selectedProduct.Name}\n💰 {_selectedProduct.Price:C0} ₽\n\nЭто действие нельзя отменить!",
            "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

        if (result != MessageBoxResult.Yes) return;

        try
        {
            bool success = await _apiService.DeleteProductAsync(_selectedProduct.Id);
            if (success)
            {
                MessageBox.Show($"✅ Товар «{_selectedProduct.Name}» успешно удалён!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                await NotifyDataChangedAsync();
                await LoadProductsForGridAsync();
            }
            else
            {
                MessageBox.Show("❌ Не удалось удалить товар на сервере", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка удаления", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ==========================================
    // 🔹 УПРАВЛЕНИЕ ЗАКАЗАМИ
    // ==========================================

    private async void BtnChangeOrderStatus_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedOrder == null)
        {
            MessageBox.Show("⚠️ Выберите заказ для изменения статуса", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var statuses = await _apiService.GetOrderStatusesAsync();
            if (statuses == null || !statuses.Any())
            {
                MessageBox.Show("❌ Не удалось загрузить список статусов", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            int currentStatusId = _selectedOrder.StatusId;
            var statusDialog = new OrderStatusDialog(statuses, currentStatusId);

            if (statusDialog.ShowDialog() == true && statusDialog.SelectedStatusId.HasValue)
            {
                bool success = await _apiService.UpdateOrderStatusAsync(_selectedOrder.Id, statusDialog.SelectedStatusId.Value);
                if (success)
                {
                    MessageBox.Show($"✅ Статус заказа #{_selectedOrder.Id} успешно изменён!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadOrdersForGridAsync();
                    await NotifyDataChangedAsync();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось обновить статус заказа", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка изменения статуса", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task LoadProductsForGridAsync()
    {
        try
        {
            TxtContent.Visibility = Visibility.Collapsed;
            ProductsGrid.Visibility = Visibility.Visible;
            OrdersGrid.Visibility = Visibility.Collapsed;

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
                    NewPrice = p.NewPrice,  // 🔹 НОВАЯ ЦЕНА
                    CategoryName = categoryDict.TryGetValue(p.CategoryId ?? 0, out var catName) ? catName : "—",
                    IsActive = p.IsActive ?? false,
                    Image = p.Image ?? ""
                }).ToList();

                ProductsGrid.ItemsSource = _currentProducts;
                TxtSectionTitle.Text = $"📦 Товары ({_currentProducts.Count})";
                _selectedProduct = null;
                BtnEditProduct.IsEnabled = false;
                BtnDeleteProduct.IsEnabled = false;
                TxtSelectionInfo.Text = "";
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
            Debug.WriteLine($"✅ Загружено {_currentOrders.Count} заказов для отображения");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"💥 Ошибка LoadOrdersForGridAsync: {ex.Message}");
            ShowTextContent($"❌ Ошибка загрузки заказов: {ex.Message}");
        }
    }

    private void OrdersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is OrderAdminDto order)
        {
            _selectedOrder = order;
            BtnChangeOrderStatus.IsEnabled = true;
            TxtSelectionInfo.Text = $"Выбран заказ #{order.Id}";
            TxtSelectionInfo.Visibility = Visibility.Visible;
        }
        else
        {
            _selectedOrder = null;
            BtnChangeOrderStatus.IsEnabled = false;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
        }
    }

    private void ProductsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is ProductGridDto product)
        {
            _selectedProduct = product;
            BtnEditProduct.IsEnabled = true;
            BtnDeleteProduct.IsEnabled = true;
            TxtSelectionInfo.Text = $"Выбран: {product.Name}";
            TxtSelectionInfo.Visibility = Visibility.Visible;
        }
        else
        {
            _selectedProduct = null;
            BtnEditProduct.IsEnabled = false;
            BtnDeleteProduct.IsEnabled = false;
            TxtSelectionInfo.Visibility = Visibility.Collapsed;
        }
    }

    // ==========================================
    // 🔹 ЭКСПОРТ ТОВАРОВ
    // ==========================================

    private async void BtnExportProducts_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "📥 Выгрузка товаров";

        try
        {
            ShowTextContent("🔄 Загрузка данных товаров...");
            var productsTask = _apiService.GetProductsAsync();
            var categoriesTask = _apiService.GetCategoriesAsync();
            await Task.WhenAll(productsTask, categoriesTask);

            var products = productsTask.Result;
            var categories = categoriesTask.Result ?? new List<ProductCategory>();

            if (products == null || !products.Any())
            {
                MessageBox.Show("❌ Не удалось загрузить товары или список пуст", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var categoryDict = categories.ToDictionary(c => c.Id, c => c.Name);
            _productsForExport = products.Select(p => new ProductExportDto
            {
                Id = p.Id,
                Name = p.Name,
                Brand = p.Brand ?? "",
                Price = p.Price,
                CategoryName = categoryDict.TryGetValue(p.CategoryId ?? 0, out var catName) ? catName : "Без категории",
                IsActive = p.IsActive ?? false,
                Description = p.Description ?? "",
                Image = p.Image ?? "",
                CreatedAt = p.CreatedAt
            }).ToList();

            var saveDialog = new SaveFileDialog
            {
                Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
                FileName = $"products_export_{DateTime.Now:yyyy-MM-dd_HH-mm}.csv",
                Title = "Экспорт товаров"
            };

            if (saveDialog.ShowDialog() == true)
            {
                bool success = ExportToCsv(_productsForExport, saveDialog.FileName);
                MessageBox.Show(success
                    ? $"✅ Успешно экспортировано {_productsForExport.Count} товаров!"
                    : "❌ Ошибка при сохранении файла",
                    success ? "Экспорт завершён" : "Ошибка", MessageBoxButton.OK,
                    success ? MessageBoxImage.Information : MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка экспорта", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool ExportToCsv(List<ProductExportDto> products, string filePath)
    {
        try
        {
            using var writer = new StreamWriter(filePath, false, Encoding.UTF8);
            writer.WriteLine("ID;Название;Бренд;Цена;Категория;Активен;Описание;Изображение;Дата создания");
            foreach (var p in products)
            {
                string EscapeCsv(string value) => $"\"{(value ?? "").Replace("\"", "\"\"").Replace(";", ",")}\"";
                writer.WriteLine($"{p.Id};{EscapeCsv(p.Name)};{EscapeCsv(p.Brand)};{p.Price};" +
                    $"{EscapeCsv(p.CategoryName)};{(p.IsActive ? "Да" : "Нет")};{EscapeCsv(p.Description)};" +
                    $"{EscapeCsv(p.Image)};{p.CreatedAt:yyyy-MM-dd HH:mm:ss}");
            }
            return true;
        }
        catch { return false; }
    }

    // ==========================================
    // 🔹 НАСТРОЙКИ И ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ
    // ==========================================

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "⚙️ Настройки системы";
        ShowTextContent("⚙️ Настройки системы:\n\n🔐 Безопасность:\n• Смена пароля администратора\n• Двухфакторная аутентификация");
    }

    private void SetActiveButton(Button? clickedButton)
    {
        var menuButtons = new[] {
        FindName("BtnUsers") as Button,
        FindName("BtnStats") as Button,
        FindName("BtnProducts") as Button,
        FindName("BtnOrders") as Button,
        FindName("BtnReviews") as Button,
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
            clickedButton.Background = new SolidColorBrush(Color.FromRgb(227, 242, 253));
            clickedButton.Foreground = new SolidColorBrush(Color.FromRgb(25, 118, 210));
        }
    }

    private void ShowTextContent(string text)
    {
        TxtContent.Text = text;
        TxtContent.Visibility = Visibility.Visible;
        ProductsGrid.Visibility = Visibility.Collapsed;
        OrdersGrid.Visibility = Visibility.Collapsed;
        ProductButtons.Visibility = Visibility.Collapsed;
        OrderButtons.Visibility = Visibility.Collapsed;
        UserButtons.Visibility = Visibility.Collapsed;
        TxtSelectionInfo.Visibility = Visibility.Collapsed;
    }

    private void BtnReviews_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(sender as Button);
        TxtSectionTitle.Text = "⭐ Управление отзывами";

        var reviewWindow = new AdminReviewWindow();
        reviewWindow.Owner = this;
        reviewWindow.ShowDialog();
    }
}

// ========================================================================
// 🔹 ДИАЛОГ ТОВАРА (ОБНОВЛЁН: добавлено поле для новой цены)
// ========================================================================
public class ProductEditDialog : Window
{
    public ProductGridDto? Result { get; private set; }
    public int? SelectedCategoryId { get; private set; }
    public string? ImageUrl { get; private set; }

    public ProductEditDialog(List<ProductCategory> categories, ProductGridDto? existing = null)
    {
        bool isEdit = existing != null;
        Title = isEdit ? "✏️ Редактировать товар" : "➕ Создать товар";
        Width = 520;
        Height = isEdit ? 580 : 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.White;

        var scrollViewer = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var grid = new Grid { Margin = new Thickness(20) };

        int row = 0;
        for (int i = 0; i <= 12; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var lblName = new TextBlock { Text = "Название *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblName, row++); grid.Children.Add(lblName);
        var txtName = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        Grid.SetRow(txtName, row++); grid.Children.Add(txtName);

        var lblBrand = new TextBlock { Text = "Бренд", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblBrand, row++); grid.Children.Add(lblBrand);
        var txtBrand = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        Grid.SetRow(txtBrand, row++); grid.Children.Add(txtBrand);

        var lblPrice = new TextBlock { Text = "Базовая цена (₽) *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblPrice, row++); grid.Children.Add(lblPrice);
        var txtPrice = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6), Tag = "0" };
        txtPrice.PreviewTextInput += (s, e) => e.Handled = !System.Text.RegularExpressions.Regex.IsMatch(e.Text, "^\\d*\\.?\\d*$");
        Grid.SetRow(txtPrice, row++); grid.Children.Add(txtPrice);

        // 🔹 🔹 🔹 НОВАЯ ЦЕНА СО СКИДКОЙ
        var lblNewPrice = new TextBlock { Text = "Цена со скидкой (₽)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblNewPrice, row++); grid.Children.Add(lblNewPrice);
        var txtNewPrice = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6), Tag = "0" };
        txtNewPrice.PreviewTextInput += (s, e) => e.Handled = !System.Text.RegularExpressions.Regex.IsMatch(e.Text, "^\\d*\\.?\\d*$");
        Grid.SetRow(txtNewPrice, row++); grid.Children.Add(txtNewPrice);
        var lblNewPriceHint = new TextBlock { Text = "Оставьте пустым, если скидки нет", FontSize = 10, Foreground = Brushes.Gray, Margin = new Thickness(0, -8, 0, 8) };
        Grid.SetRow(lblNewPriceHint, row++); grid.Children.Add(lblNewPriceHint);

        var lblCategory = new TextBlock { Text = "Категория", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblCategory, row++); grid.Children.Add(lblCategory);
        var cbCategory = new ComboBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        cbCategory.ItemsSource = categories.Select(c => new { c.Id, c.Name });
        cbCategory.DisplayMemberPath = "Name";
        cbCategory.SelectedValuePath = "Id";
        Grid.SetRow(cbCategory, row++); grid.Children.Add(cbCategory);

        var lblImage = new TextBlock { Text = "🔗 URL изображения", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
        Grid.SetRow(lblImage, row++); grid.Children.Add(lblImage);
        var txtImageUrl = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6), Tag = "https://example.com/image.jpg" };
        txtImageUrl.GotFocus += (s, e) => { if (txtImageUrl.Text == txtImageUrl.Tag.ToString()) txtImageUrl.Text = ""; };
        txtImageUrl.LostFocus += (s, e) => { if (string.IsNullOrWhiteSpace(txtImageUrl.Text)) txtImageUrl.Text = txtImageUrl.Tag.ToString(); };
        txtImageUrl.Text = txtImageUrl.Tag.ToString();
        Grid.SetRow(txtImageUrl, row++); grid.Children.Add(txtImageUrl);

        var chkActive = new CheckBox { Content = "Товар активен", IsChecked = true, Margin = new Thickness(0, 0, 0, 16) };
        Grid.SetRow(chkActive, row++); grid.Children.Add(chkActive);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = "Отмена", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.LightGray };
        var btnSave = new Button { Content = "Сохранить", Width = 80, Height = 30, Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)), Foreground = Brushes.White };
        btnCancel.Click += (s, e) => DialogResult = false;

        btnSave.Click += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text) || !decimal.TryParse(txtPrice.Text, out var price))
            {
                MessageBox.Show("❌ Заполните название и укажите корректную базовую цену", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 🔹 Парсинг новой цены (может быть пустой)
            decimal? newPrice = null;
            if (!string.IsNullOrWhiteSpace(txtNewPrice.Text) && txtNewPrice.Text != "0" && decimal.TryParse(txtNewPrice.Text, out var np))
            {
                if (np >= price)
                {
                    MessageBox.Show("⚠️ Цена со скидкой должна быть меньше базовой цены!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                newPrice = np;
            }

            if (!string.IsNullOrWhiteSpace(txtImageUrl.Text) && txtImageUrl.Text != txtImageUrl.Tag.ToString())
                ImageUrl = txtImageUrl.Text.Trim();

            SelectedCategoryId = cbCategory.SelectedValue as int?;

            Result = new ProductGridDto
            {
                Id = existing?.Id ?? 0,
                Name = txtName.Text.Trim(),
                Brand = txtBrand.Text.Trim(),
                Price = price,
                NewPrice = newPrice,  // 🔹 Сохраняем новую цену
                CategoryName = cbCategory.SelectedValue != null ? categories.FirstOrDefault(c => c.Id == (int)cbCategory.SelectedValue)?.Name ?? "—" : "—",
                IsActive = chkActive.IsChecked ?? true,
                Image = ImageUrl ?? ""
            };
            DialogResult = true;
        };

        btnPanel.Children.Add(btnCancel);
        btnPanel.Children.Add(btnSave);
        Grid.SetRow(btnPanel, row++); grid.Children.Add(btnPanel);

        scrollViewer.Content = grid;
        Content = scrollViewer;

        if (existing != null)
        {
            txtName.Text = existing.Name;
            txtBrand.Text = existing.Brand != "—" ? existing.Brand : "";
            txtPrice.Text = existing.Price.ToString();

            // 🔹 Заполнение новой цены
            if (existing.NewPrice.HasValue && existing.NewPrice.Value > 0)
            {
                txtNewPrice.Text = existing.NewPrice.Value.ToString();
            }

            chkActive.IsChecked = existing.IsActive;
            var cat = categories.FirstOrDefault(c => c.Name == existing.CategoryName);
            if (cat != null) cbCategory.SelectedValue = cat.Id;
            if (!string.IsNullOrEmpty(existing.Image) && existing.Image.StartsWith("http"))
            {
                txtImageUrl.Text = existing.Image;
                ImageUrl = existing.Image;
            }
        }
    }
}

// ========================================================================
// 🔹 ДИАЛОГ ПОЛЬЗОВАТЕЛЯ (без изменений)
// ========================================================================
public class UserEditDialog : Window
{
    public UserGridDto? Result { get; private set; }
    public string? Password { get; private set; }
    public int? SelectedRoleId { get; private set; }

    public UserEditDialog(List<Role> roles, UserGridDto? existing = null)
    {
        bool isEdit = existing != null;
        Title = isEdit ? "✏️ Редактировать пользователя" : "➕ Создать пользователя";
        Width = 500;
        Height = isEdit ? 480 : 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.White;

        var grid = new Grid { Margin = new Thickness(20) };
        int row = 0;
        for (int i = 0; i <= 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var lblLogin = new TextBlock { Text = "Логин *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblLogin, row++); grid.Children.Add(lblLogin);
        var txtLogin = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        Grid.SetRow(txtLogin, row++); grid.Children.Add(txtLogin);

        var lblEmail = new TextBlock { Text = "Email *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblEmail, row++); grid.Children.Add(lblEmail);
        var txtEmail = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        Grid.SetRow(txtEmail, row++); grid.Children.Add(txtEmail);

        PasswordBox? txtPassword = null;
        if (!isEdit)
        {
            var lblPassword = new TextBlock { Text = "Пароль *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
            Grid.SetRow(lblPassword, row++); grid.Children.Add(lblPassword);
            txtPassword = new PasswordBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
            Grid.SetRow(txtPassword, row++); grid.Children.Add(txtPassword);
        }

        var lblPhone = new TextBlock { Text = "Телефон", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblPhone, row++); grid.Children.Add(lblPhone);
        var txtPhone = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        Grid.SetRow(txtPhone, row++); grid.Children.Add(txtPhone);

        var lblRole = new TextBlock { Text = "Роль", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(lblRole, row++); grid.Children.Add(lblRole);
        var cbRole = new ComboBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        cbRole.ItemsSource = roles.Select(r => new { r.Id, r.Name });
        cbRole.DisplayMemberPath = "Name";
        cbRole.SelectedValuePath = "Id";
        Grid.SetRow(cbRole, row++); grid.Children.Add(cbRole);

        var chkActive = new CheckBox { Content = "Пользователь активен", IsChecked = true, Margin = new Thickness(0, 0, 0, 16) };
        Grid.SetRow(chkActive, row++); grid.Children.Add(chkActive);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = "Отмена", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.LightGray };
        var btnSubmit = new Button { Content = "Сохранить", Width = 80, Height = 30, Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)), Foreground = Brushes.White };
        btnCancel.Click += (s, ev) => DialogResult = false;
        btnSubmit.Click += (s, ev) =>
        {
            if (string.IsNullOrWhiteSpace(txtLogin.Text) || string.IsNullOrWhiteSpace(txtEmail.Text)) { MessageBox.Show("❌ Заполните логин и email", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (!isEdit && txtPassword != null && string.IsNullOrWhiteSpace(txtPassword.Password)) { MessageBox.Show("❌ Укажите пароль", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            SelectedRoleId = cbRole.SelectedValue as int?;
            Result = new UserGridDto { Id = existing?.Id ?? 0, Login = txtLogin.Text.Trim(), Email = txtEmail.Text.Trim(), Phone = txtPhone.Text.Trim(), RoleName = cbRole.SelectedValue != null ? roles.FirstOrDefault(r => r.Id == (int)cbRole.SelectedValue)?.Name ?? "—" : "—", RoleId = SelectedRoleId ?? 0, IsActive = chkActive.IsChecked ?? true };
            if (!isEdit && txtPassword != null) Password = txtPassword.Password;
            DialogResult = true;
        };
        btnPanel.Children.Add(btnCancel);
        btnPanel.Children.Add(btnSubmit);
        Grid.SetRow(btnPanel, row++); grid.Children.Add(btnPanel);
        Content = grid;

        if (existing != null)
        {
            txtLogin.Text = existing.Login;
            txtEmail.Text = existing.Email;
            txtPhone.Text = existing.Phone != "—" ? existing.Phone : "";
            chkActive.IsChecked = existing.IsActive;
            var role = roles.FirstOrDefault(r => r.Name == existing.RoleName);
            if (role != null) cbRole.SelectedValue = role.Id;
        }
    }
}

// ========================================================================
// 🔹 DTO-классы (ОБНОВЛЕНО: добавлены поля для скидки)
// ========================================================================
public class ProductGridDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public decimal Price { get; set; }

    // 🔹 🔹 🔹 НОВАЯ ЦЕНА СО СКИДКОЙ
    public decimal? NewPrice { get; set; }

    public string CategoryName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string Image { get; set; } = string.Empty;

    // 🔹 Вычисляемые свойства для отображения скидки
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasDiscount => NewPrice.HasValue && NewPrice.Value > 0 && NewPrice.Value < Price;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int DiscountPercent => HasDiscount
        ? (int)Math.Round((1m - NewPrice.Value / Price) * 100m)
        : 0;
}