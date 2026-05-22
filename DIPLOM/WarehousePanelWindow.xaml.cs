// 📁 DIPLOM/WarehousePanelWindow.xaml.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using DIPLOM.Models;
using DIPLOM.Services;
using API.Models;

namespace DIPLOM
{
    public partial class WarehousePanelWindow : Window
    {
        private readonly User _currentUser;
        private readonly MainWindow _mainWindow;
        private readonly Func<Task>? _onDataChangedCallback;

        // 🔹 Используем статический экземпляр (без readonly для expression-bodied property)
        private ApiService _apiService => ApiService.Instance;

        private List<Product> _allProducts = new();
        private Product? _selectedProduct;

        // 🔹 Конструктор без параметра ApiService
        public WarehousePanelWindow(User user, MainWindow mainWindow, Func<Task>? onDataChangedCallback = null)
        {
            InitializeComponent();
            _currentUser = user;
            _mainWindow = mainWindow;
            _onDataChangedCallback = onDataChangedCallback;
            TxtWarehouseInfo.Text = $"Склад: {_currentUser.Login}";
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();
        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();

        private async void BtnAllProducts_Click(object sender, RoutedEventArgs e) { SetActiveButton(sender as Button); TxtSectionTitle.Text = "📦 Все товары на складе"; await LoadProductsAsync(); }
        private async void BtnLowStock_Click(object sender, RoutedEventArgs e) { SetActiveButton(sender as Button); TxtSectionTitle.Text = "⚠️ Товары с низким остатком"; await LoadLowStockProductsAsync(); }

        private async void BtnHistory_Click(object sender, RoutedEventArgs e)
        {
            SetActiveButton(sender as Button); TxtSectionTitle.Text = "📋 История склада";
            if (_selectedProduct == null) { MessageBox.Show("⚠️ Выберите товар для просмотра истории", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var history = await _apiService.GetStockHistoryAsync(_selectedProduct.Id);
            if (history != null && history.Any())
            {
                string historyText = $"📋 История для «{_selectedProduct.Name}»:\n\n";
                foreach (var move in history.OrderByDescending(m => m.CreatedAt).Take(20))
                {
                    string sign = move.QuantityChange > 0 ? "+" : "";
                    string typeText = move.MovementType switch { "in" => "📥 Приход", "out" => "📤 Расход", "order" => "🛒 Заказ", _ => "✏️ Корректировка" };
                    historyText += $"{move.CreatedAt:dd.MM HH:mm} | {typeText} | {sign}{move.QuantityChange} | {move.Comment}\n";
                }
                MessageBox.Show(historyText, "История склада", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else MessageBox.Show("📭 История пуста", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_allProducts.Any()) await LoadProductsAsync();
                var saveDialog = new SaveFileDialog { Filter = "CSV файлы (*.csv)|*.csv", FileName = $"warehouse_export_{DateTime.Now:yyyy-MM-dd}.csv", Title = "Экспорт остатков" };
                if (saveDialog.ShowDialog() == true)
                {
                    using var writer = new StreamWriter(saveDialog.FileName, false, Encoding.UTF8);
                    writer.WriteLine("ID;Товар;Бренд;Цена;Остаток;Мин.остаток;Статус");
                    foreach (var p in _allProducts) { string status = (p.IsActive ?? false) ? "Активен" : "Неактивен"; writer.WriteLine($"{p.Id};\"{p.Name}\";\"{p.Brand}\";{p.Price};{p.StockQuantity};{p.MinStockThreshold};{status}"); }
                    MessageBox.Show($"✅ Экспортировано {_allProducts.Count} товаров!", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex) { MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private async void BtnAddStock_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedProduct == null) { MessageBox.Show("⚠️ Выберите товар", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var dialog = new AddStockDialog(_selectedProduct);
            if (dialog.ShowDialog() == true && dialog.Quantity > 0)
            {
                if (await _apiService.AddStockAsync(_selectedProduct.Id, dialog.Quantity, _currentUser.Id, dialog.Comment))
                {
                    MessageBox.Show($"✅ Добавлено {dialog.Quantity} шт. «{_selectedProduct.Name}»", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadProductsAsync(); await NotifyDataChangedAsync();
                }
                else MessageBox.Show("❌ Не удалось добавить товар", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnViewHistory_Click(object sender, RoutedEventArgs e) => BtnHistory_Click(sender, e);

        private async Task LoadProductsAsync()
        {
            try { var products = await _apiService.GetProductsAsync(); if (products != null) { _allProducts = products.OrderBy(p => p.Name).ToList(); ProductsGrid.ItemsSource = _allProducts; TxtSectionTitle.Text = $"📦 Все товары ({_allProducts.Count})"; } }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка: {ex.Message}"); }
        }

        private async Task LoadLowStockProductsAsync()
        {
            try { var products = await _apiService.GetProductsAsync(); if (products != null) { _allProducts = products.Where(p => p.StockQuantity <= p.MinStockThreshold).OrderBy(p => p.StockQuantity).ToList(); ProductsGrid.ItemsSource = _allProducts; TxtSectionTitle.Text = $"⚠️ Низкий остаток ({_allProducts.Count})"; } }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка: {ex.Message}"); }
        }

        private void ProductsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ProductsGrid.SelectedItem is Product product) { _selectedProduct = product; BtnAddStock.IsEnabled = true; BtnViewHistory.IsEnabled = true; string statusColor = product.StockQuantity == 0 ? "🔴" : product.StockQuantity <= product.MinStockThreshold ? "🟡" : "🟢"; TxtSelectionInfo.Text = $"{statusColor} {product.Name}: {product.StockQuantity} шт."; }
            else { _selectedProduct = null; BtnAddStock.IsEnabled = false; BtnViewHistory.IsEnabled = false; TxtSelectionInfo.Text = ""; }
        }

        private void SetActiveButton(Button? clickedButton)
        {
            var buttons = new[] { BtnAllProducts, BtnLowStock, BtnHistory, BtnExport };
            foreach (var btn in buttons) { if (btn != null) { btn.Background = new SolidColorBrush(Color.FromRgb(245, 245, 245)); btn.Foreground = new SolidColorBrush(Color.FromRgb(66, 66, 66)); } }
            if (clickedButton != null) { clickedButton.Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)); clickedButton.Foreground = Brushes.White; }
        }

        private async Task NotifyDataChangedAsync() { if (_onDataChangedCallback != null) await _onDataChangedCallback.Invoke(); }
    }

    // ========================================================================
    // 🔹 Диалог добавления товара на склад
    // ========================================================================
    public class AddStockDialog : Window
    {
        public int Quantity { get; private set; }
        public string? Comment { get; private set; }
        public AddStockDialog(Product product)
        {
            Title = $"📥 Добавить «{product.Name}» на склад"; Width = 400; Height = 280; WindowStartupLocation = WindowStartupLocation.CenterOwner; Owner = Application.Current.MainWindow; ResizeMode = ResizeMode.NoResize; Background = Brushes.White;
            var grid = new Grid { Margin = new Thickness(20) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var lblCurrent = new TextBlock { Text = $"Текущий остаток: {product.StockQuantity} шт.", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) }; Grid.SetRow(lblCurrent, 0); grid.Children.Add(lblCurrent);
            var lblQty = new TextBlock { Text = "Количество для добавления *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) }; Grid.SetRow(lblQty, 1); grid.Children.Add(lblQty);
            var txtQty = new TextBox { Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) }; Grid.SetRow(txtQty, 2); grid.Children.Add(txtQty);
            var lblComment = new TextBlock { Text = "Комментарий (необязательно)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) }; Grid.SetRow(lblComment, 3); grid.Children.Add(lblComment);
            var txtComment = new TextBox { Margin = new Thickness(0, 0, 0, 16), Padding = new Thickness(6), Height = 60, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetRow(txtComment, 4); grid.Children.Add(txtComment);
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnCancel = new Button { Content = "Отмена", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.LightGray };
            var btnAdd = new Button { Content = "Добавить", Width = 80, Height = 30, Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)), Foreground = Brushes.White };
            btnCancel.Click += (s, e) => DialogResult = false;
            btnAdd.Click += (s, e) => { if (int.TryParse(txtQty.Text, out var qty) && qty > 0) { Quantity = qty; Comment = txtComment.Text.Trim(); DialogResult = true; } else MessageBox.Show("❌ Введите корректное количество", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); };
            btnPanel.Children.Add(btnCancel); btnPanel.Children.Add(btnAdd); Grid.SetRow(btnPanel, 5); grid.Children.Add(btnPanel); Content = grid;
        }
    }
}