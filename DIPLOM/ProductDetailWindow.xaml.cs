// 📁 DIPLOM/ProductDetailWindow.xaml.cs
using API.Models;
using DIPLOM.Models;
using DIPLOM.Services;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;

namespace DIPLOM
{
    public partial class ProductDetailWindow : Window
    {
        // 🔹 Используем статический экземпляр
        private ApiService _apiService => ApiService.Instance;

        private Product? _product;
        private int _quantity = 1;
        private readonly MainWindow _mainWindow;
        private readonly int _productId;
        private User? _currentUser;

        // 🔹 🔹 🔹 НОВЫЕ ПОЛЯ для отзывов
        private int _selectedRating = 0;
        private List<ReviewDto> _productReviews = new();

        public ProductDetailWindow(int productId, MainWindow mainWindow)
        {
            InitializeComponent();
            _productId = productId;
            _mainWindow = mainWindow;
            _currentUser = mainWindow.GetCurrentUser();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadProductDetailsAsync();

        private async Task LoadProductDetailsAsync()
        {
            TxtName.Text = "Загрузка...";

            _product = await _apiService.GetProductByIdAsync(_productId);
            if (_product == null)
            {
                MessageBox.Show("❌ Не удалось загрузить данные о товаре", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                CloseAndReturn();
                return;
            }

            FillProductData();

            // 🔹 Загружаем отзывы для этого товара
            await LoadProductReviewsAsync();

            if (_currentUser != null)
            {
                await LoadFavoriteStatusAsync();
                // 🔹 Показываем форму отзыва для авторизованных
                ReviewForm.Visibility = Visibility.Visible;
                BtnAddReview.Visibility = Visibility.Collapsed;
            }
            else
            {
                BtnFavorite.Visibility = Visibility.Collapsed;
                BtnFavorite.ToolTip = "Войдите, чтобы добавить в избранное";
                BtnAddReview.ToolTip = "Войдите, чтобы оставить отзыв";
                ReviewForm.Visibility = Visibility.Collapsed;
            }
        }

        // 🔹 Загрузка отзывов о товаре
        private async Task LoadProductReviewsAsync()
        {
            try
            {
                // 🔹 Загружаем отзывы
                _productReviews = await _apiService.GetReviewsByProductIdAsync(_productId) ?? new List<ReviewDto>();

                // 🔹 Отображаем отзывы
                IcReviews.ItemsSource = _productReviews.OrderByDescending(r => r.CreatedAt);

                // 🔹 Считаем средний рейтинг
                if (_productReviews.Any())
                {
                    double avg = _productReviews.Average(r => r.Rating);
                    TxtAverageRating.Text = $"{avg:F1}";
                    TxtReviewCount.Text = $"({_productReviews.Count} {(_productReviews.Count == 1 ? "отзыв" : "отзыва")})";
                }
                else
                {
                    TxtAverageRating.Text = "—";
                    TxtReviewCount.Text = "(пока нет отзывов)";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка LoadProductReviewsAsync: {ex.Message}");
                TxtAverageRating.Text = "—";
                TxtReviewCount.Text = "(ошибка загрузки)";
            }
        }

        // 🔹 Обработчик выбора звёзд рейтинга
        private void BtnStar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag && int.TryParse(tag, out int rating))
            {
                _selectedRating = rating;

                // 🔹 Визуальное выделение выбранных звёзд
                foreach (Button star in SpRating.Children.OfType<Button>())
                {
                    if (int.TryParse(star.Tag?.ToString(), out int starRating))
                    {
                        star.Foreground = starRating <= rating
                            ? new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x07))  // Жёлтый
                            : Brushes.Gray;
                    }
                }

                TxtSelectedRating.Text = $"{rating} из 5";
                BtnSubmitReview.IsEnabled = !string.IsNullOrWhiteSpace(TxtReviewComment.Text)
                    && TxtReviewComment.Text != "Ваш комментарий..."
                    && _selectedRating > 0;
            }
        }

        // 🔹 Обработчик фокуса для поля комментария
        private void TxtReviewComment_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtReviewComment.Text == "Ваш комментарий...")
            {
                TxtReviewComment.Text = "";
                TxtReviewComment.Foreground = Brushes.Black;
            }
        }

        private void TxtReviewComment_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtReviewComment.Text))
            {
                TxtReviewComment.Text = "Ваш комментарий...";
                TxtReviewComment.Foreground = Brushes.Gray;
            }
            BtnSubmitReview.IsEnabled = !string.IsNullOrWhiteSpace(TxtReviewComment.Text)
                && TxtReviewComment.Text != "Ваш комментарий..."
                && _selectedRating > 0;
        }

        // 🔹 Показать форму отзыва
        private void BtnAddReview_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser == null)
            {
                MessageBox.Show("⚠️ Для оставления отзыва необходимо войти в систему",
                    "Требуется авторизация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 🔹 Показываем форму, скрываем кнопку
            ReviewForm.Visibility = Visibility.Visible;
            BtnAddReview.Visibility = Visibility.Collapsed;
        }

        // 🔹 Отправка отзыва
        private async void BtnSubmitReview_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser == null || _product == null) return;
            if (_selectedRating == 0) return;
            if (string.IsNullOrWhiteSpace(TxtReviewComment.Text) || TxtReviewComment.Text == "Ваш комментарий...") return;

            try
            {
                var dto = new ReviewCreateDto
                {
                    UserId = _currentUser.Id,
                    ProductId = _product.Id,
                    Rating = _selectedRating,
                    Comment = TxtReviewComment.Text.Trim()
                };

                var result = await _apiService.CreateReviewAsync(dto);

                if (result != null)
                {
                    MessageBox.Show("✅ Спасибо за ваш отзыв!", "Отправлено",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    // 🔹 Сброс формы
                    _selectedRating = 0;
                    TxtReviewComment.Text = "Ваш комментарий...";
                    TxtReviewComment.Foreground = Brushes.Gray;
                    foreach (Button star in SpRating.Children.OfType<Button>())
                        star.Foreground = Brushes.Gray;
                    TxtSelectedRating.Text = "";
                    BtnSubmitReview.IsEnabled = false;

                    // 🔹 Скрываем форму, показываем кнопку
                    ReviewForm.Visibility = Visibility.Collapsed;
                    BtnAddReview.Visibility = Visibility.Visible;

                    // 🔹 Перезагружаем отзывы
                    await LoadProductReviewsAsync();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось отправить отзыв", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка BtnSubmitReview_Click: {ex.Message}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadFavoriteStatusAsync()
        {
            try
            {
                bool isInFavorites = await _apiService.IsInFavoritesAsync(_currentUser!.Id, _productId);
                UpdateFavoriteButton(isInFavorites);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ Не удалось загрузить статус избранного: {ex.Message}");
            }
        }

        private void UpdateFavoriteButton(bool isInFavorites)
        {
            var colorRed = Color.FromRgb(0xE3, 0x06, 0x13);
            var colorGray = Colors.Gray;

            if (isInFavorites)
            {
                BtnFavorite.Content = "❤️";
                BtnFavorite.ToolTip = "Убрать из избранного";
                BtnFavorite.Foreground = new SolidColorBrush(colorRed);
            }
            else
            {
                BtnFavorite.Content = "🤍";
                BtnFavorite.ToolTip = "Добавить в избранное";
                BtnFavorite.Foreground = new SolidColorBrush(colorGray);
            }
        }

        private void FillProductData()
        {
            TxtName.Text = _product!.Name;
            TxtBrand.Text = !string.IsNullOrEmpty(_product.Brand) ? $"🏷️ {_product.Brand}" : "";
            TxtPrice.Text = $"{_product.Price:C0} ₽";

            // 🔹 Отображение остатка на складе
            TxtStockQuantity.Text = $"📦 На складе: {_product.StockQuantity} шт.";
            if (_product.StockQuantity == 0)
            {
                TxtStockQuantity.Foreground = Brushes.Red;
            }
            else if (_product.StockQuantity <= _product.MinStockThreshold)
            {
                TxtStockQuantity.Foreground = Brushes.Orange;
            }
            else
            {
                TxtStockQuantity.Foreground = Brushes.Green;
            }

            if (!string.IsNullOrWhiteSpace(_product.Description))
            {
                TxtDescription.Text = _product.Description;
            }
            else
            {
                TxtDescription.Text = "Описание отсутствует";
            }

            ParseAndFillComposition(_product.Attributes);

            if (!string.IsNullOrWhiteSpace(_product.Image))
            {
                string imagePath = _product.Image.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? _product.Image
                    : $"/Images/{_product.Image}";

                try
                {
                    ImgProduct.Source = new System.Windows.Media.Imaging.BitmapImage(
                        new Uri(imagePath, UriKind.RelativeOrAbsolute));
                }
                catch
                {
                    ImgProduct.Source = null;
                }
            }

            UpdateTotal();
        }

        private void ParseAndFillComposition(string? attributesJson)
        {
            if (string.IsNullOrWhiteSpace(attributesJson))
            {
                TxtComposition.Text = "Состав не указан";
                TxtWeight.Text = "";
                return;
            }

            try
            {
                using var doc = JsonDocument.Parse(attributesJson);
                var root = doc.RootElement;

                TxtComposition.Text = root.TryGetProperty("composition", out var comp)
                    ? comp.GetString() ?? "Состав не указан"
                    : "Состав не указан";

                string? weight = root.TryGetProperty("weight", out var w)
                    ? w.GetString()
                    : null;

                TxtWeight.Text = !string.IsNullOrWhiteSpace(weight) ? $"⚖️ {weight}" : "";
            }
            catch
            {
                TxtComposition.Text = "Состав не указан";
                TxtWeight.Text = "";
            }
        }

        private async void BtnFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (_currentUser == null || _product == null) return;

            try
            {
                bool isInFavorites = await _apiService.IsInFavoritesAsync(_currentUser.Id, _product.Id);

                if (isInFavorites)
                {
                    var favorites = await _apiService.GetFavoritesByUserIdAsync(_currentUser.Id);
                    var favItem = favorites?.FirstOrDefault(f => f.ProductId == _product.Id);

                    if (favItem != null)
                    {
                        bool success = await _apiService.RemoveFromFavoritesAsync(favItem.Id);
                        if (success)
                        {
                            UpdateFavoriteButton(false);
                            MessageBox.Show($"❌ «{_product.Name}» удалён из избранного",
                                "Удалено", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                }
                else
                {
                    bool success = await _apiService.AddToFavoritesAsync(_currentUser.Id, _product.Id);
                    if (success)
                    {
                        UpdateFavoriteButton(true);
                        MessageBox.Show($"✅ «{_product.Name}» добавлен в избранное!",
                            "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка BtnFavorite_Click: {ex.Message}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e) => CloseAndReturn();

        private void BtnIncrease_Click(object sender, RoutedEventArgs e)
        {
            // 🔹 Проверка: не больше, чем на складе
            if (_product != null && _quantity < _product.StockQuantity)
            {
                _quantity++;
                TxtQuantity.Text = _quantity.ToString();
                UpdateTotal();
            }
            else
            {
                MessageBox.Show($"⚠️ Максимальное количество: {_product?.StockQuantity} шт.",
                    "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnDecrease_Click(object sender, RoutedEventArgs e)
        {
            if (_quantity > 1)
            {
                _quantity--;
                TxtQuantity.Text = _quantity.ToString();
                UpdateTotal();
            }
        }

        private void UpdateTotal()
        {
            if (_product != null)
            {
                decimal total = _product.Price * _quantity;
                TxtTotal.Text = $"{total:C0} ₽";
            }
        }

        // 🔹 ИСПРАВЛЕНО: Реальное добавление в корзину
        private async void BtnAddToCart_Click(object sender, RoutedEventArgs e)
        {
            // 🔹 Проверка авторизации
            if (_currentUser == null)
            {
                MessageBox.Show("⚠️ Для добавления в корзину необходимо войти в систему",
                    "Требуется авторизация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_product == null) return;

            // 🔹 Проверка наличия на складе
            if (_product.StockQuantity < _quantity)
            {
                MessageBox.Show($"⚠️ Недостаточно товара на складе. Доступно: {_product.StockQuantity} шт.",
                    "Нет в наличии", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // 🔹 РЕАЛЬНЫЙ ВЫЗОВ API для добавления в корзину
                var result = await _apiService.AddToCartAsync(_currentUser.Id, _product.Id, _quantity);

                if (result != null)
                {
                    MessageBox.Show(
                        $"✅ {_product.Name} ({_quantity} шт.)\n💰 Сумма: {TxtTotal.Text}\n" +
                        "добавлен в корзину!",
                        "Успешно",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    // 🔹 Обновляем данные в главном окне
                    await NotifyMainWindowDataChanged();
                }
                else
                {
                    MessageBox.Show("❌ Не удалось добавить товар в корзину", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка BtnAddToCart_Click: {ex.Message}");
                MessageBox.Show($"❌ Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 🔹 НОВЫЙ МЕТОД: Уведомление главного окна об изменении данных
        private async Task NotifyMainWindowDataChanged()
        {
            if (_mainWindow != null)
            {
                await _mainWindow.RefreshDataAsync();
            }
        }

        private void CloseAndReturn()
        {
            // 🔹 Обновляем данные перед закрытием
            _ = NotifyMainWindowDataChanged();

            _mainWindow.Show();
            _mainWindow.Activate();
            this.Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _mainWindow.Show();
            _mainWindow.Activate();
        }
    }
}