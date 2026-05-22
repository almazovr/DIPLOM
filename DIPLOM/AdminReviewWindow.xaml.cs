// 📁 DIPLOM/AdminReviewWindow.xaml.cs
using DIPLOM.Models;
using DIPLOM.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DIPLOM
{
    public partial class AdminReviewWindow : Window
    {
        private ApiService _apiService => ApiService.Instance;
        private List<ReviewGridDto> _allReviews = new();
        private List<Product> _allProducts = new();
        private ReviewGridDto? _selectedReview;

        public AdminReviewWindow()
        {
            InitializeComponent();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            TxtStatus.Text = "🔄 Загрузка данных...";
            await LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                // 🔹 Загружаем товары для фильтра
                _allProducts = await _apiService.GetProductsAsync() ?? new List<Product>();
                CmbProducts.Items.Clear();
                CmbProducts.Items.Add(new ComboBoxItem { Content = "Все товары", Tag = 0 });
                foreach (var p in _allProducts.OrderBy(p => p.Name))
                {
                    CmbProducts.Items.Add(new ComboBoxItem
                    {
                        Content = p.Name,
                        Tag = p.Id
                    });
                }
                CmbProducts.SelectedIndex = 0;

                // 🔹 Загружаем отзывы
                await LoadReviewsAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadDataAsync: {ex.Message}");
                TxtStatus.Text = $"❌ Ошибка: {ex.Message}";
            }
        }

        private async Task LoadReviewsAsync()
        {
            try
            {
                var reviews = await _apiService.GetReviewsAsync();
                if (reviews == null)
                {
                    TxtStatus.Text = "❌ Не удалось загрузить отзывы";
                    return;
                }

                // 🔹 Преобразуем в формат для таблицы
                _allReviews = reviews.Select(r => new ReviewGridDto
                {
                    Id = r.Id,
                    UserName = r.UserName,
                    ProductName = r.ProductName,
                    ProductId = r.ProductId,  // 🔹 Важно для фильтрации!
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    IsActive = true
                }).OrderByDescending(r => r.CreatedAt).ToList();

                ApplyFilters();
                TxtStatus.Text = $"✅ Загружено {_allReviews.Count} отзывов";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadReviewsAsync: {ex.Message}");
                TxtStatus.Text = $"❌ Ошибка: {ex.Message}";
            }
        }

        private void ApplyFilters()
        {
            var selectedProduct = CmbProducts.SelectedItem as ComboBoxItem;
            int productId = selectedProduct?.Tag is int id ? id : 0;

            var filtered = productId == 0
                ? _allReviews
                : _allReviews.Where(r => r.ProductId == productId).ToList();

            DgReviews.ItemsSource = filtered;
            TxtStatus.Text = $"📊 Показано {filtered.Count} из {_allReviews.Count} отзывов";
        }

        private void CmbProducts_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => ApplyFilters();

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            TxtStatus.Text = "🔄 Обновление...";
            await LoadReviewsAsync();
        }

        private void DgReviews_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedReview = DgReviews.SelectedItem as ReviewGridDto;
            BtnDelete.IsEnabled = _selectedReview != null;
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedReview == null) return;

            var result = MessageBox.Show(
                $"Удалить отзыв #{_selectedReview.Id}?\n\n" +
                $"Пользователь: {_selectedReview.UserName}\n" +
                $"Товар: {_selectedReview.ProductName}\n" +
                $"Комментарий: {_selectedReview.Comment}",
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                bool success = await _apiService.DeleteReviewAsync(_selectedReview.Id);
                if (success)
                {
                    MessageBox.Show("✅ Отзыв успешно удалён", "Успешно",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    _allReviews.RemoveAll(r => r.Id == _selectedReview.Id);
                    ApplyFilters();
                    _selectedReview = null;
                    BtnDelete.IsEnabled = false;
                }
                else
                {
                    MessageBox.Show("❌ Не удалось удалить отзыв", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка BtnDelete_Click: {ex.Message}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();
    }
}