// 📁 DIPLOM/Services/ApiService.cs
using API.Models;
using API.Models.YooKassa;
using DIPLOM.Models;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace DIPLOM.Services
{
    public class ApiService
    {
        // 🔹 Singleton: экземпляр создаётся при загрузке класса
        public static ApiService Instance { get; } = new ApiService();

        private readonly HttpClient _httpClient;
        private const string BaseUrl = "http://strhzy.ru:8080/api/";
        private const string HttpsUrl = "https://strhzy.ru:8080/api/";
        public JsonSerializerOptions JsonOptions => _jsonOptions;

        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReferenceHandler = ReferenceHandler.IgnoreCycles
        };

        // 🔹 Приватный конструктор для Singleton
        private ApiService()
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            _httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri(BaseUrl),
                Timeout = TimeSpan.FromSeconds(30)
            };

            Debug.WriteLine($"🔧 ApiService создан: BaseUrl = {BaseUrl}");
        }

        // 🔹 Внутренний метод: отправка запроса
        private async Task<HttpResponseMessage?> SendRequestAsync(HttpMethod method, string endpoint, HttpContent? content = null)
        {
            try
            {
                var request = new HttpRequestMessage(method, new Uri(_httpClient.BaseAddress!, endpoint)) { Content = content };
                Debug.WriteLine($"📡 {method} {endpoint}");
                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode) { Debug.WriteLine($"✅ Успех: {response.StatusCode}"); return response; }

                var errorContent = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"⚠️ Ошибка {(int)response.StatusCode}: {response.ReasonPhrase} | {errorContent}");
                return response;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка запроса: {ex.Message}"); return null; }
        }

        // 🔹 Метод для GET-запросов с fallback на HTTPS
        private async Task<HttpResponseMessage?> TryRequestAsync(string endpoint)
        {
            try
            {
                Debug.WriteLine($"📡 GET {_httpClient.BaseAddress}{endpoint}");
                var response = await _httpClient.GetAsync(endpoint);
                if (response.IsSuccessStatusCode) { Debug.WriteLine($"✅ Успех: {response.StatusCode}"); return response; }
                Debug.WriteLine($"⚠️ Ошибка {(int)response.StatusCode}: {response.ReasonPhrase}");
                return response;
            }
            catch (HttpRequestException httpEx)
            {
                Debug.WriteLine($"❌ HTTP не доступен: {httpEx.Message}");
                Debug.WriteLine($"🔄 Пробуем HTTPS...");
                try
                {
                    using var httpsClient = new HttpClient(new HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    })
                    { BaseAddress = new Uri(HttpsUrl), Timeout = TimeSpan.FromSeconds(30) };
                    Debug.WriteLine($"📡 GET {HttpsUrl}{endpoint}");
                    var response = await httpsClient.GetAsync(endpoint);
                    if (response.IsSuccessStatusCode) { Debug.WriteLine($"✅ Успех по HTTPS: {response.StatusCode}"); return response; }
                    Debug.WriteLine($"❌ HTTPS вернул {(int)response.StatusCode}");
                    return response;
                }
                catch (Exception httpsEx) { Debug.WriteLine($"❌ HTTPS тоже не доступен: {httpsEx.Message}"); }
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Неожиданная ошибка: {ex.Message}"); if (ex.InnerException != null) Debug.WriteLine($"   Причина: {ex.InnerException.Message}"); }
            return null;
        }

        // ==========================================
        // 🔹 АВТОРИЗАЦИЯ И РЕГИСТРАЦИЯ
        // ==========================================

        public async Task<User?> LoginAsync(string login, string password)
        {
            try
            {
                Debug.WriteLine($"🔐 Попытка входа: {login}");
                var requestBody = new { login = login, password = password };
                var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("User/login", content);

                if (!response.IsSuccessStatusCode) { var error = await response.Content.ReadAsStringAsync(); Debug.WriteLine($"❌ Ошибка входа {(int)response.StatusCode}: {error}"); return null; }

                var responseJson = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"📥 Ответ сервера: {responseJson}");
                var user = JsonSerializer.Deserialize<User>(responseJson, _jsonOptions);
                if (user != null) Debug.WriteLine($"✅ Вход выполнен: {user.Login} (RoleId: {user.RoleId})");
                return user;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка при входе: {ex.Message}"); return null; }
        }

        public async Task<bool> RequestVerificationCodeAsync(string login, string email)
        {
            try
            {
                Debug.WriteLine($"📧 Запрос кода: login={login}, email={email}");
                var dto = new { Login = login, Email = email };
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("Auth/request-code", content);
                var responseContent = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"📥 Ответ: {(int)response.StatusCode} {responseContent}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка RequestVerificationCodeAsync: {ex.Message}"); return false; }
        }

        public async Task<RegisteredUserDto?> VerifyAndRegisterAsync(string login, string email, string password, string code)
        {
            try
            {
                Debug.WriteLine($"✅ Завершение регистрации: {email}");
                var dto = new { Login = login, Email = email, Password = password, Code = code.ToUpper() };
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("Auth/verify-and-register", content);
                var responseContent = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"📥 Ответ: {(int)response.StatusCode} {responseContent}");
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<RegisteredUserDto>(responseContent, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка VerifyAndRegisterAsync: {ex.Message}"); return null; }
        }

        // ==========================================
        // 🔹 ТОВАРЫ И КАТЕГОРИИ
        // ==========================================

        public async Task<List<Product>?> GetProductsAsync()
        {
            Debug.WriteLine($"🛒 Запрос товаров: {BaseUrl}Product");
            var response = await TryRequestAsync("Product");
            if (response == null) { Debug.WriteLine("❌ Все попытки запроса товаров провалились"); return null; }
            if (!response.IsSuccessStatusCode) { var error = await response.Content.ReadAsStringAsync(); Debug.WriteLine($"❌ Ошибка {(int)response.StatusCode}: {error}"); return null; }
            var json = await response.Content.ReadAsStringAsync();
            Debug.WriteLine($"📄 JSON получен: {json.Length} байт");
            try { var products = JsonSerializer.Deserialize<List<Product>>(json, _jsonOptions); Debug.WriteLine($"✅ Десериализовано: {products?.Count ?? 0} товаров"); return products; }
            catch (JsonException jsonEx) { Debug.WriteLine($"❌ Ошибка парсинга JSON: {jsonEx.Message}"); return null; }
        }

        public async Task<Product?> GetProductByIdAsync(int id)
        {
            Debug.WriteLine($"🔍 Запрос товара по ID: {id}");
            var endpoint = $"Product/{id}";
            var response = await TryRequestAsync(endpoint);
            if (response == null) { Debug.WriteLine($"❌ Не удалось загрузить товар с ID={id}"); return null; }
            if (!response.IsSuccessStatusCode) { var error = await response.Content.ReadAsStringAsync(); Debug.WriteLine($"❌ Ошибка {(int)response.StatusCode}: {error}"); return null; }
            var json = await response.Content.ReadAsStringAsync();
            Debug.WriteLine($"📄 JSON товара: {json.Length} байт");
            try { var product = JsonSerializer.Deserialize<Product>(json, _jsonOptions); if (product != null) Debug.WriteLine($"✅ Загружен товар: {product.Name} (ID={product.Id})"); return product; }
            catch (JsonException jsonEx) { Debug.WriteLine($"❌ Ошибка парсинга товара: {jsonEx.Message}"); return null; }
        }

        public async Task<List<ProductCategory>?> GetCategoriesAsync()
        {
            Debug.WriteLine($"📂 Запрос категорий: {BaseUrl}ProductCategory");
            var response = await TryRequestAsync("ProductCategory");
            if (response == null) { Debug.WriteLine("❌ Не удалось загрузить категории"); return null; }
            if (!response.IsSuccessStatusCode) { Debug.WriteLine($"❌ Ошибка категорий: {(int)response.StatusCode}"); return null; }
            var json = await response.Content.ReadAsStringAsync();
            Debug.WriteLine($"📄 Категории: {json.Length} байт");
            try { var categories = JsonSerializer.Deserialize<List<ProductCategory>>(json, _jsonOptions); Debug.WriteLine($"✅ Загружено {categories?.Count ?? 0} категорий"); return categories; }
            catch (JsonException jsonEx) { Debug.WriteLine($"❌ Ошибка парсинга категорий: {jsonEx.Message}"); return null; }
        }

        // ==========================================
        // 🔹 КОРЗИНА
        // ==========================================

        public async Task<List<CartItemDto>?> GetCartItemsByUserIdAsync(int userId)
        {
            try
            {
                Debug.WriteLine($"🛒 Запрос корзины: GET CartItem/user/{userId}");
                var endpoint = $"CartItem/user/{userId}";
                var response = await TryRequestAsync(endpoint);
                if (response == null) { Debug.WriteLine("❌ Не удалось подключиться к API"); return null; }
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) { Debug.WriteLine($"❌ Ошибка {(int)response.StatusCode}: {content}"); if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return new List<CartItemDto>(); return null; }
                var items = JsonSerializer.Deserialize<List<CartItemDto>>(content, _jsonOptions);
                Debug.WriteLine($"✅ Загружено {items?.Count ?? 0} товаров в корзине");
                return items;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetCartItemsByUserIdAsync: {ex.Message}"); if (ex.InnerException != null) Debug.WriteLine($"   Причина: {ex.InnerException.Message}"); return null; }
        }

        public async Task<CartItemDto?> AddToCartAsync(int userId, int productId, int quantity = 1)
        {
            try
            {
                Debug.WriteLine($"🛒 Добавление в корзину: userId={userId}, productId={productId}, qty={quantity}");
                var dto = new { UserId = userId, ProductId = productId, Quantity = quantity };
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "CartItem", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"📥 Ответ: {(int)response.StatusCode} {responseContent}");
                if (!response.IsSuccessStatusCode) return null;
                var result = JsonSerializer.Deserialize<CartItemDto>(responseContent, _jsonOptions);
                Debug.WriteLine($"✅ Товар добавлен: CartItemId={result?.Id}");
                return result;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка AddToCartAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> UpdateCartItemAsync(int cartItemId, int quantity)
        {
            try { Debug.WriteLine($"🔄 Обновление корзины: id={cartItemId}, qty={quantity}"); var dto = new { Quantity = quantity }; var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Put, $"CartItem/{cartItemId}", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка UpdateCartItemAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> DeleteCartItemAsync(int cartItemId)
        {
            try { Debug.WriteLine($"🗑️ Удаление из корзины: id={cartItemId}"); var response = await SendRequestAsync(HttpMethod.Delete, $"CartItem/{cartItemId}"); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка DeleteCartItemAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> ClearCartAsync(int userId)
        {
            try { Debug.WriteLine($"🗑️ Очистка корзины: userId={userId}"); var response = await SendRequestAsync(HttpMethod.Delete, $"CartItem/user/{userId}"); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка ClearCartAsync: {ex.Message}"); return false; }
        }

        // ==========================================
        // 🔹 ИЗБРАННОЕ
        // ==========================================

        public async Task<List<FavoriteDto>?> GetFavoritesByUserIdAsync(int userId)
        {
            try
            {
                Debug.WriteLine($"❤️ Запрос избранного: GET Favorite/user/{userId}");
                var endpoint = $"Favorite/user/{userId}";
                var response = await TryRequestAsync(endpoint);
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) { Debug.WriteLine($"❌ Ошибка {(int)response.StatusCode}: {content}"); if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return new List<FavoriteDto>(); return null; }
                var items = JsonSerializer.Deserialize<List<FavoriteDto>>(content, _jsonOptions);
                Debug.WriteLine($"✅ Загружено {items?.Count ?? 0} товаров в избранном");
                return items;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetFavoritesByUserIdAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> AddToFavoritesAsync(int userId, int productId)
        {
            try { Debug.WriteLine($"❤️ Добавление в избранное: userId={userId}, productId={productId}"); var dto = new { UserId = userId, ProductId = productId }; var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Post, "Favorite", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка AddToFavoritesAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> RemoveFromFavoritesAsync(int favoriteId)
        {
            try { Debug.WriteLine($"🗑️ Удаление из избранного: id={favoriteId}"); var response = await SendRequestAsync(HttpMethod.Delete, $"Favorite/{favoriteId}"); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка RemoveFromFavoritesAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> IsInFavoritesAsync(int userId, int productId)
        {
            try { var favorites = await GetFavoritesByUserIdAsync(userId); return favorites?.Any(f => f.ProductId == productId) == true; }
            catch { return false; }
        }

        public async Task<bool> MoveFavoriteToCartAsync(int userId, int productId) { var result = await AddToCartAsync(userId, productId, 1); return result != null; }

        // ==========================================
        // 🔹 ЗАКАЗЫ
        // ==========================================

        public async Task<Order?> CreateOrderAsync(int userId, string? comment = null)
        {
            try
            {
                Debug.WriteLine($"🛒 Создание заказа для пользователя {userId}, комментарий: {comment ?? "—"}");

                var dto = new { UserId = userId, Comment = comment };
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                Debug.WriteLine($"📤 POST Order: {json}");

                var response = await SendRequestAsync(HttpMethod.Post, "Order", content);

                if (response == null)
                {
                    Debug.WriteLine("❌ Не удалось подключиться к серверу");
                    return null;
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                Debug.WriteLine($"📥 Ответ сервера ({(int)response.StatusCode}): {responseContent}");

                if (!response.IsSuccessStatusCode)
                {
                    // 🔹 🔹 🔹 ВАЖНО: показываем детальную ошибку от сервера
                    Debug.WriteLine($"❌ Ошибка создания заказа: {responseContent}");
                    return null;
                }

                var orderDto = JsonSerializer.Deserialize<OrderDto>(responseContent, _jsonOptions);
                if (orderDto == null)
                {
                    Debug.WriteLine("❌ Не удалось десериализовать ответ сервера");
                    return null;
                }

                var order = ConvertOrderDtoToOrder(orderDto);
                Debug.WriteLine($"✅ Заказ создан: #{order.Id}, сумма: {order.TotalAmount:C0}");
                return order;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка CreateOrderAsync: {ex.Message}\nStackTrace: {ex.StackTrace}");
                if (ex.InnerException != null)
                    Debug.WriteLine($"   Inner: {ex.InnerException.Message}");
                return null;
            }
        }

        public async Task<List<Order>?> GetOrdersByUserIdAsync(int userId)
        {
            try
            {
                Debug.WriteLine($"📋 Запрос истории заказов: GET Order/user/{userId}");
                var endpoint = $"Order/user/{userId}";
                var response = await TryRequestAsync(endpoint);

                if (response == null)
                {
                    Debug.WriteLine("❌ Не удалось подключиться к серверу");
                    return null;
                }

                var content = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Debug.WriteLine($"❌ Ошибка {(int)response.StatusCode}: {content}");
                    // Если заказов нет — возвращаем пустой список, а не null
                    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                        return new List<Order>();
                    return null;
                }

                // 🔹 🔹 🔹 Десериализуем в список простых объектов (без сложных вложенностей)
                var orderDtos = JsonSerializer.Deserialize<List<OrderDto>>(content, _jsonOptions);

                if (orderDtos == null)
                {
                    Debug.WriteLine("❌ Не удалось десериализовать список заказов");
                    return null;
                }

                Debug.WriteLine($"✅ Загружено {orderDtos.Count} заказов");

                // 🔹 Конвертируем каждый DTO в модель, безопасно обрабатывая null
                var orders = new List<Order>();
                foreach (var dto in orderDtos)
                {
                    var order = ConvertOrderDtoToOrder(dto);
                    if (order != null) orders.Add(order);
                }

                Debug.WriteLine($"✅ Конвертировано {orders.Count} заказов");
                return orders.OrderByDescending(o => o.CreatedAt).ToList();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetOrdersByUserIdAsync: {ex.Message}");
                return null;
            }
        }

        public async Task<Order?> GetOrderByIdAsync(int orderId)
        {
            try
            {
                Debug.WriteLine($"🔍 Запрос деталей заказа #{orderId}");
                var endpoint = $"Order/{orderId}";
                var response = await TryRequestAsync(endpoint);
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                var orderDto = JsonSerializer.Deserialize<OrderDto>(content, _jsonOptions);
                if (orderDto == null) return null;
                return ConvertOrderDtoToOrder(orderDto);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetOrderByIdAsync: {ex.Message}"); return null; }
        }

        private Order ConvertOrderDtoToOrder(OrderDto dto)
        {
            if (dto == null) return null;

            return new Order
            {
                Id = dto.Id,
                UserId = dto.UserId,
                StatusId = dto.StatusId,
                TotalAmount = dto.TotalAmount,
                Comment = dto.Comment,
                CreatedAt = dto.CreatedAt,

                // 🔹 Безопасное создание статуса
                Status = !string.IsNullOrWhiteSpace(dto.StatusName)
                    ? new OrderStatus { Name = dto.StatusName }
                    : null,

                // 🔹 🔹 🔹 Безопасная обработка OrderItems (может быть null!)
                OrderItems = dto.OrderItems != null
                    ? dto.OrderItems
                        .Where(oi => oi != null)  // Фильтруем null-элементы
                        .Select(oi => new OrderItem
                        {
                            Id = oi.Id,
                            OrderId = oi.OrderId,
                            ProductId = oi.ProductId,
                            ProductName = oi.ProductName,
                            ProductBrand = oi.ProductBrand,
                            Quantity = oi.Quantity,
                            PriceAtTime = oi.PriceAtTime,
                            CreatedAt = oi.CreatedAt
                        }).ToList()
                    : new List<OrderItem>(),  // ← Пустой список, если OrderItems = null

                User = null
            };
        }

        public async Task<List<OrderDto>?> GetOrdersAsync()
        {
            try { Debug.WriteLine("📋 Запрос всех заказов (админ)"); var response = await TryRequestAsync("Order"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var orders = JsonSerializer.Deserialize<List<OrderDto>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {orders?.Count ?? 0} заказов"); return orders; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetOrdersAsync: {ex.Message}"); return null; }
        }

        public async Task<List<OrderStatusDto>?> GetOrderStatusesAsync()
        {
            try { Debug.WriteLine("📊 Запрос статусов заказов"); var response = await TryRequestAsync("OrderStatus"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var statuses = JsonSerializer.Deserialize<List<OrderStatusDto>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {statuses?.Count ?? 0} статусов"); return statuses; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetOrderStatusesAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> UpdateOrderStatusAsync(int orderId, int statusId, int? cashierId = null)
        {
            try
            {
                Debug.WriteLine($"✏️ Обновление статуса заказа #{orderId} → {statusId}, CashierId={cashierId}");
                var dto = new { StatusId = statusId, CashierId = cashierId };
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Put, $"Order/{orderId}/status", content);
                return response?.IsSuccessStatusCode == true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка UpdateOrderStatusAsync: {ex.Message}");
                return false;
            }
        }

        // ==========================================
        // 🔹 УПРАВЛЕНИЕ ТОВАРАМИ
        // ==========================================

        public async Task<Product?> CreateProductAsync(ProductCreateDto dto)
        {
            try
            {
                Debug.WriteLine($"➕ Создание товара: {dto.Name}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "Product", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<Product>(responseContent, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка CreateProductAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> UpdateProductAsync(int productId, ProductUpdateDto dto)
        {
            try { Debug.WriteLine($"✏️ Обновление товара #{productId}: {dto.Name}"); var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Put, $"Product/{productId}", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка UpdateProductAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> DeleteProductAsync(int productId)
        {
            try { Debug.WriteLine($"🗑️ Удаление товара #{productId}"); var response = await SendRequestAsync(HttpMethod.Delete, $"Product/{productId}"); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка DeleteProductAsync: {ex.Message}"); return false; }
        }

        // ==========================================
        // 🔹 СТАТИСТИКА ДЛЯ АДМИНА
        // ==========================================

        public async Task<AdminStatsDto?> GetAdminStatsAsync()
        {
            try { Debug.WriteLine($"📊 Запрос статистики админа: GET Admin/stats"); var response = await TryRequestAsync("Admin/stats"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var stats = JsonSerializer.Deserialize<AdminStatsDto>(content, _jsonOptions); Debug.WriteLine($"✅ Статистика загружена"); return stats; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetAdminStatsAsync: {ex.Message}"); return null; }
        }

        public async Task<AdminStatsDto?> CalculateAdminStatsLocallyAsync()
        {
            try
            {
                Debug.WriteLine($"📊 Расчёт статистики локально...");
                var usersTask = GetUsersAsync();
                var ordersTask = GetOrdersAsync();
                var productsTask = GetProductsAsync();
                await Task.WhenAll(usersTask, ordersTask, productsTask);

                var users = usersTask.Result ?? new List<User>();
                var orders = ordersTask.Result ?? new List<OrderDto>();
                var products = productsTask.Result ?? new List<Product>();

                // 🔹 Вспомогательный метод с явным приведением типа
                IEnumerable<OrderItemDto> GetOrderItems(OrderDto order) =>
                    (IEnumerable<OrderItemDto>?)order.OrderItems ?? Enumerable.Empty<OrderItemDto>();

                return new AdminStatsDto
                {
                    TotalUsers = users.Count,
                    TotalOrders = orders.Count,
                    AverageCheck = orders.Any() ? orders.Average(o => o.TotalAmount) : 0,

                    // 🔹 ИСПРАВЛЕНО: используем метод с корректной типизацией
                    MostPopularProduct = orders
                        .SelectMany(GetOrderItems)
                        .GroupBy(oi => oi.ProductName)
                        .OrderByDescending(g => g.Count())
                        .FirstOrDefault()?.Key ?? "Нет данных",

                    PopularProductOrders = orders
                        .SelectMany(GetOrderItems)
                        .GroupBy(oi => oi.ProductName)
                        .OrderByDescending(g => g.Count())
                        .FirstOrDefault()?.Count() ?? 0
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка CalculateAdminStatsLocallyAsync: {ex.Message}");
                return null;
            }
        }

        // ==========================================
        // 🔹 ПОЛЬЗОВАТЕЛИ И РОЛИ
        // ==========================================

        public async Task<List<User>?> GetUsersAsync()
        {
            try { Debug.WriteLine($"👥 Запрос пользователей: GET User"); var response = await TryRequestAsync("User"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var users = JsonSerializer.Deserialize<List<User>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {users?.Count ?? 0} пользователей"); return users; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetUsersAsync: {ex.Message}"); return null; }
        }

        public async Task<List<Role>?> GetRolesAsync()
        {
            try { Debug.WriteLine($"🔑 Запрос ролей: GET Role"); var response = await TryRequestAsync("Role"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var roles = JsonSerializer.Deserialize<List<Role>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {roles?.Count ?? 0} ролей"); return roles; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetRolesAsync: {ex.Message}"); return null; }
        }

        public async Task<User?> CreateUserAsync(UserCreateDto dto)
        {
            try { Debug.WriteLine($"➕ Создание пользователя: {dto.Login}"); var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Post, "User", content); if (response == null) return null; var responseContent = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; return JsonSerializer.Deserialize<User>(responseContent, _jsonOptions); }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка CreateUserAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> UpdateUserAsync(int userId, UserUpdateDto dto)
        {
            try { Debug.WriteLine($"✏️ Обновление пользователя #{userId}: {dto.Login}"); var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Put, $"User/{userId}", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка UpdateUserAsync: {ex.Message}"); return false; }
        }

        // ==========================================
        // 🔹 СКЛАД
        // ==========================================

        public async Task<List<Product>?> GetLowStockProductsAsync()
        {
            try { Debug.WriteLine($"📦 Запрос товаров с низким остатком"); var response = await TryRequestAsync("Product/low-stock"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var products = JsonSerializer.Deserialize<List<Product>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {products?.Count ?? 0} товаров с низким остатком"); return products; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetLowStockProductsAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> AddStockAsync(int productId, int quantity, int userId, string? comment = null)
        {
            try { Debug.WriteLine($"📥 Приход товара #{productId}: +{quantity}"); var dto = new { ProductId = productId, Quantity = quantity, UserId = userId, Comment = comment, MovementType = "in" }; var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Post, "Stock/add", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка AddStockAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> DecreaseStockAsync(int productId, int quantity, int userId, string? comment = null, string? movementType = "order")
        {
            try { Debug.WriteLine($"📤 Расход товара #{productId}: -{quantity}"); var dto = new { ProductId = productId, Quantity = quantity, UserId = userId, Comment = comment, MovementType = movementType }; var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Post, "Stock/decrease", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка DecreaseStockAsync: {ex.Message}"); return false; }
        }

        public async Task<bool> UpdateStockAsync(int productId, int newQuantity, int userId, string? comment = null)
        {
            try { Debug.WriteLine($"✏️ Корректировка склада товара #{productId}: {newQuantity}"); var dto = new { ProductId = productId, NewQuantity = newQuantity, UserId = userId, Comment = comment }; var json = JsonSerializer.Serialize(dto, _jsonOptions); var content = new StringContent(json, Encoding.UTF8, "application/json"); var response = await SendRequestAsync(HttpMethod.Put, "Stock/update", content); return response?.IsSuccessStatusCode == true; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка UpdateStockAsync: {ex.Message}"); return false; }
        }

        public async Task<List<StockMovementDto>?> GetStockHistoryAsync(int productId)
        {
            try { Debug.WriteLine($"📋 Запрос истории склада для товара #{productId}"); var response = await TryRequestAsync($"Stock/history/{productId}"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var movements = JsonSerializer.Deserialize<List<StockMovementDto>>(content, _jsonOptions); Debug.WriteLine($"✅ Загружено {movements?.Count ?? 0} записей истории"); return movements; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetStockHistoryAsync: {ex.Message}"); return null; }
        }

        public async Task<StockSummaryDto?> GetStockSummaryAsync()
        {
            try { Debug.WriteLine($"📊 Запрос сводки по складу"); var response = await TryRequestAsync("Stock/summary"); if (response == null) return null; var content = await response.Content.ReadAsStringAsync(); if (!response.IsSuccessStatusCode) return null; var summary = JsonSerializer.Deserialize<StockSummaryDto>(content, _jsonOptions); Debug.WriteLine($"✅ Загружена сводка по складу"); return summary; }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetStockSummaryAsync: {ex.Message}"); return null; }
        }

        // ==========================================
        // 🔹 СИСТЕМА БАЛЛОВ ЛОЯЛЬНОСТИ
        // ==========================================

        public async Task<UserBonusDto?> GetUserBonusAsync(int userId)
        {
            try
            {
                Debug.WriteLine($"🎁 Запрос баланса баллов: userId={userId}");
                var response = await TryRequestAsync($"Bonus/user/{userId}");
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<UserBonusDto>(content, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetUserBonusAsync: {ex.Message}"); return null; }
        }

        public async Task<List<BonusTransactionDto>?> GetBonusHistoryAsync(int userId, int limit = 50)
        {
            try
            {
                Debug.WriteLine($"🎁 Запрос истории баллов: userId={userId}, limit={limit}");
                var response = await TryRequestAsync($"Bonus/transactions/{userId}?limit={limit}");
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<List<BonusTransactionDto>>(content, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetBonusHistoryAsync: {ex.Message}"); return null; }
        }

        public async Task<BonusRulesDto?> GetBonusRulesAsync()
        {
            try
            {
                Debug.WriteLine($"🎁 Запрос правил бонусной системы");
                var response = await TryRequestAsync("Bonus/rules");
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<BonusRulesDto>(content, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetBonusRulesAsync: {ex.Message}"); return null; }
        }

        public async Task<BonusEarnResultDto?> EarnBonusAsync(BonusEarnDto dto)
        {
            try
            {
                Debug.WriteLine($"🎁 Начисление баллов: userId={dto.UserId}, orderId={dto.OrderId}, amount={dto.OrderAmount}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "Bonus/earn", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<BonusEarnResultDto>(responseContent, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка EarnBonusAsync: {ex.Message}"); return null; }
        }

        public async Task<BonusSpendResultDto?> SpendBonusAsync(BonusSpendDto dto)
        {
            try
            {
                Debug.WriteLine($"🎁 Списывание баллов: userId={dto.UserId}, points={dto.PointsToSpend}, orderAmount={dto.OrderAmount}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "Bonus/spend", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<BonusSpendResultDto>(responseContent, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка SpendBonusAsync: {ex.Message}"); return null; }
        }

        public async Task<bool> LinkOrderToBonusSpendAsync(BonusLinkOrderDto dto)
        {
            try
            {
                Debug.WriteLine($"🎁 Привязка заказа к бонусу: transactionId={dto.TransactionId}, orderId={dto.OrderId}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "Bonus/link-order", content);
                return response?.IsSuccessStatusCode == true;
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка LinkOrderToBonusSpendAsync: {ex.Message}"); return false; }
        }

        public async Task<BonusAdjustResultDto?> AdjustBonusBalanceAsync(int userId, BonusAdjustDto dto)
        {
            try
            {
                Debug.WriteLine($"🎁 Корректировка баланса: userId={userId}, pointsChange={dto.PointsChange}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Put, $"Bonus/adjust/{userId}", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<BonusAdjustResultDto>(responseContent, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка AdjustBonusBalanceAsync: {ex.Message}"); return null; }
        }

        public async Task<BonusStatsDto?> GetBonusStatsAsync()
        {
            try
            {
                Debug.WriteLine($"🎁 Запрос статистики бонусной системы");
                var response = await TryRequestAsync("Bonus/stats");
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<BonusStatsDto>(content, _jsonOptions);
            }
            catch (Exception ex) { Debug.WriteLine($"💥 Ошибка GetBonusStatsAsync: {ex.Message}"); return null; }
        }

        // ==========================================
        // 🔹 ОТЧЁТ ПО КАССИРАМ (ИСПРАВЛЕНО)
        // ==========================================

        /// <summary>
        /// Получить отчёт по кассирам: количество заказов и суммы по дням
        /// 🔹 Требует передачи currentUserId для проверки прав
        /// 🔹 statusId: 11 = "Выдан" (только завершённые заказы)
        /// </summary>
        public async Task<List<CashierReportDto>?> GetCashierReportAsync(int currentUserId, DateTime dateFrom, DateTime dateTo, int statusId)
        {
            try
            {
                Debug.WriteLine($"📊 [REPORT] Запрос отчёта: UserId={currentUserId}, Period={dateFrom:yyyy-MM-dd}–{dateTo:yyyy-MM-dd}, StatusId={statusId}");

                // 🔹 🔹 🔹 ИСПРАВЛЕНО: Правильный эндпоинт и параметры в query string
                var endpoint = $"Order/report/cashier?" +
                              $"managerId={currentUserId}&" +  // ← В query string, не в заголовок!
                              $"dateFrom={dateFrom:yyyy-MM-dd}&" +
                              $"dateTo={dateTo:yyyy-MM-dd}&" +
                              $"statusId={statusId}";

                Debug.WriteLine($"🔗 [REPORT] GET {endpoint}");

                // 🔹 Используем TryRequestAsync для fallback на HTTPS
                var response = await TryRequestAsync(endpoint);

                if (response == null)
                {
                    Debug.WriteLine("❌ [REPORT] Не удалось подключиться к API");
                    return null;
                }

                var content = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Debug.WriteLine($"❌ [REPORT] Ошибка {(int)response.StatusCode}: {content}");
                    return null;
                }

                var report = JsonSerializer.Deserialize<List<CashierReportDto>>(content, _jsonOptions);
                Debug.WriteLine($"✅ [REPORT] Загружено: {report?.Count ?? 0} строк");
                return report;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 [REPORT] Ошибка: {ex.Message}");
                return null;
            }
        }

        public async Task<List<ReviewDto>?> GetReviewsAsync()
        {
            try
            {
                Debug.WriteLine("📝 Запрос всех отзывов (админ)");
                var response = await TryRequestAsync("Review");
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                var reviews = JsonSerializer.Deserialize<List<ReviewDto>>(content, _jsonOptions);
                Debug.WriteLine($"✅ Загружено {reviews?.Count ?? 0} отзывов");
                return reviews;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetReviewsAsync: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Получить отзывы для конкретного товара
        /// </summary>
        public async Task<List<ReviewDto>?> GetReviewsByProductIdAsync(int productId)
        {
            try
            {
                Debug.WriteLine($"📝 Запрос отзывов для товара #{productId}");
                var endpoint = $"Review/product/{productId}";
                var response = await TryRequestAsync(endpoint);
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                var reviews = JsonSerializer.Deserialize<List<ReviewDto>>(content, _jsonOptions);
                Debug.WriteLine($"✅ Загружено {reviews?.Count ?? 0} отзывов для товара #{productId}");
                return reviews;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetReviewsByProductIdAsync: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Создать новый отзыв
        /// </summary>
        public async Task<ReviewDto?> CreateReviewAsync(ReviewCreateDto dto)
        {
            try
            {
                Debug.WriteLine($"✍️ Создание отзыва: productId={dto.ProductId}, rating={dto.Rating}");
                var json = JsonSerializer.Serialize(dto, _jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await SendRequestAsync(HttpMethod.Post, "Review", content);
                if (response == null) return null;
                var responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<ReviewDto>(responseContent, _jsonOptions);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка CreateReviewAsync: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Удалить отзыв (только для админа)
        /// </summary>
        public async Task<bool> DeleteReviewAsync(int reviewId)
        {
            try
            {
                Debug.WriteLine($"🗑️ Удаление отзыва #{reviewId}");
                var response = await SendRequestAsync(HttpMethod.Delete, $"Review/{reviewId}");
                return response?.IsSuccessStatusCode == true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка DeleteReviewAsync: {ex.Message}");
                return false;
            }
        }


        public async Task<PaymentResponse?> CreatePaymentAsync(API.Models.YooKassa.PaymentRequest request, string? token = null)
        {
            try
            {
                Debug.WriteLine($"💳 Создание платежа: Заказ {request.OrderId}, Сумма {request.Amount} {request.Currency}");

                HttpClient client;
                bool isTemporaryClient = false;

                // 🔹 Создаём временный клиент ТОЛЬКО если есть токен
                if (!string.IsNullOrEmpty(token))
                {
                    client = CreateAuthenticatedClient(token);
                    isTemporaryClient = true;
                }
                else
                {
                    client = _httpClient;  // 👈 Используем общий клиент
                }

                try
                {
                    var json = JsonSerializer.Serialize(request, _jsonOptions);
                    var content = new StringContent(json, Encoding.UTF8, "application/json");

                    Debug.WriteLine($"📡 POST {client.BaseAddress}Payments/create");
                    var response = await client.PostAsync("Payments/create", content);

                    var responseContent = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"📥 Ответ: {(int)response.StatusCode} {responseContent}");

                    if (!response.IsSuccessStatusCode)
                    {
                        Debug.WriteLine($"❌ Ошибка создания платежа: {responseContent}");
                        return null;
                    }

                    var paymentResponse = JsonSerializer.Deserialize<API.Models.YooKassa.PaymentResponse>(responseContent, _jsonOptions);

                    if (paymentResponse != null)
                        Debug.WriteLine($"✅ Платёж создан: {paymentResponse.PaymentId}, статус: {paymentResponse.Status}");

                    return paymentResponse;
                }
                finally
                {
                    // 🔹 🔹 🔹 ВАЖНО: удаляем ТОЛЬКО временный клиент!
                    if (isTemporaryClient && client != null)
                    {
                        client.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка CreatePaymentAsync: {ex.Message}");
                if (ex.InnerException != null) Debug.WriteLine($"   Причина: {ex.InnerException.Message}");
                return null;
            }
        }

        /// <summary>
        /// Получить информацию о платеже по ID из ЮKassa
        /// </summary>
        public async Task<API.Models.YooKassa.PaymentResponse?> GetPaymentInfoAsync(string paymentId, string? token = null)
        {
            try
            {
                Debug.WriteLine($"🔍 Запрос информации о платеже: {paymentId}");

                HttpClient client;
                bool isTemporaryClient = false;

                if (!string.IsNullOrEmpty(token))
                {
                    client = CreateAuthenticatedClient(token);
                    isTemporaryClient = true;
                }
                else
                {
                    client = _httpClient;
                }

                try
                {
                    var response = await client.GetAsync($"Payments/{paymentId}");
                    var content = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        Debug.WriteLine($"❌ Ошибка получения платежа: {(int)response.StatusCode}");
                        return null;
                    }

                    return JsonSerializer.Deserialize<API.Models.YooKassa.PaymentResponse>(content, _jsonOptions);
                }
                finally
                {
                    if (isTemporaryClient && client != null)
                    {
                        client.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetPaymentInfoAsync: {ex.Message}");
                return null;
            }
        }




        /// <summary>
        /// Проверить статус заказа по вашему OrderId (через ваш API)
        /// </summary>
        // 📁 DIPLOM/Services/ApiService.cs

        public async Task<OrderPaymentStatus?> CheckOrderPaymentStatusAsync(int orderId, string? token = null)
        {
            try
            {
                Debug.WriteLine($"🔍 Проверка статуса оплаты заказа: {orderId}");

                HttpClient client;
                bool isTemporaryClient = false;

                if (!string.IsNullOrEmpty(token))
                {
                    client = CreateAuthenticatedClient(token);
                    isTemporaryClient = true;
                }
                else
                {
                    client = _httpClient;
                }

                try
                {
                    var response = await client.GetAsync($"Order/{orderId}/payment-status");
                    var content = await response.Content.ReadAsStringAsync();

                    Debug.WriteLine($"📥 Ответ статуса: {(int)response.StatusCode} {content}");

                    if (!response.IsSuccessStatusCode)
                        return null;

                    return JsonSerializer.Deserialize<OrderPaymentStatus>(content, _jsonOptions);
                }
                finally
                {
                    // 🔹 🔹 🔹 КЛЮЧЕВОЙ МОМЕНТ: не удаляем общий _httpClient!
                    if (isTemporaryClient && client != null)
                    {
                        client.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка CheckOrderPaymentStatusAsync: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Получить средний рейтинг для товара
        /// </summary>
        public async Task<double?> GetAverageRatingAsync(int productId)
        {
            try
            {
                Debug.WriteLine($"⭐ Запрос среднего рейтинга для товара #{productId}");
                var endpoint = $"Review/product/{productId}/average";
                var response = await TryRequestAsync(endpoint);
                if (response == null) return null;
                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode) return null;
                return JsonSerializer.Deserialize<double>(content, _jsonOptions);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 Ошибка GetAverageRatingAsync: {ex.Message}");
                return null;
            }
        }

        // 🔹 🔹 🔹 ДОБАВЬТЕ этот метод в класс ApiService:
        private HttpClient CreateAuthenticatedClient(string token)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            var client = new HttpClient(handler)
            {
                BaseAddress = new Uri(BaseUrl),
                Timeout = TimeSpan.FromSeconds(30)
            };

            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            return client;
        }

        /// <summary>
        /// Скачать отчёт по кассирам в формате CSV
        /// 🔹 Требует передачи currentUserId для проверки прав
        /// 🔹 statusId: 11 = "Выдан" (только завершённые заказы)
        /// </summary>
        public async Task<bool> DownloadCashierReportCsvAsync(int currentUserId, DateTime dateFrom, DateTime dateTo, int statusId, string filePath)
        {
            try
            {
                Debug.WriteLine($"💾 [EXPORT] Экспорт отчёта: UserId={currentUserId}, StatusId={statusId}, File={filePath}");

                // 🔹 🔹 🔹 ИСПРАВЛЕНО: Правильный эндпоинт и параметры
                var endpoint = $"Order/report/cashier/export?" +
                              $"managerId={currentUserId}&" +
                              $"dateFrom={dateFrom:yyyy-MM-dd}&" +
                              $"dateTo={dateTo:yyyy-MM-dd}&" +
                              $"statusId={statusId}";

                Debug.WriteLine($"🔗 [EXPORT] GET {endpoint}");

                var response = await TryRequestAsync(endpoint);

                if (response == null)
                {
                    Debug.WriteLine("❌ [EXPORT] Не удалось подключиться к API");
                    return false;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"❌ [EXPORT] Ошибка {(int)response.StatusCode}: {error}");
                    return false;
                }

                var bytes = await response.Content.ReadAsByteArrayAsync();
                await File.WriteAllBytesAsync(filePath, bytes);
                Debug.WriteLine($"✅ [EXPORT] Файл сохранён: {filePath} ({bytes.Length} байт)");
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"💥 [EXPORT] Ошибка: {ex.Message}");
                return false;
            }
        }

        // ==========================================
        // 🔹 DTO-классы
        // ==========================================


        public class OrderPaymentStatus
        {
            public string OrderId { get; set; } = string.Empty;
            public string PaymentId { get; set; } = string.Empty;
            public string PaymentStatus { get; set; } = string.Empty; // pending, succeeded, canceled, waiting_for_capture
            public decimal Amount { get; set; }
            public string Currency { get; set; } = "RUB";
            public DateTime? PaidAt { get; set; }
            public DateTime? ExpiresAt { get; set; }

            // 🔹 Удобные свойства для проверки
            [System.Text.Json.Serialization.JsonIgnore]
            public bool IsPaid => string.Equals(PaymentStatus, "succeeded", StringComparison.OrdinalIgnoreCase);

            [System.Text.Json.Serialization.JsonIgnore]
            public bool IsPending => string.Equals(PaymentStatus, "pending", StringComparison.OrdinalIgnoreCase);

            [System.Text.Json.Serialization.JsonIgnore]
            public bool IsCanceled => string.Equals(PaymentStatus, "canceled", StringComparison.OrdinalIgnoreCase);
        }
        public class CartItemDto { public int Id { get; set; } public int CartId { get; set; } public int ProductId { get; set; } public string? ProductName { get; set; } public string? ProductImage { get; set; } public decimal ProductPrice { get; set; } public string? ProductBrand { get; set; } public int Quantity { get; set; } public decimal TotalPrice => ProductPrice * Quantity; public DateTime? AddedAt { get; set; } }

        public class FavoriteDto { public int Id { get; set; } public int UserId { get; set; } public int ProductId { get; set; } public string? ProductName { get; set; } public string? ProductImage { get; set; } public decimal ProductPrice { get; set; } public string? ProductBrand { get; set; } public DateTime? AddedAt { get; set; } }

        public class RegisteredUserDto { public int Id { get; set; } public string Login { get; set; } = null!; public string Email { get; set; } = null!; public int? RoleId { get; set; } }

        public class ProductCreateDto
        {
            public string Name { get; set; } = null!;
            public string? Brand { get; set; }
            public decimal Price { get; set; }
            public decimal? NewPrice { get; set; }
            public int? CategoryId { get; set; }
            public bool IsActive { get; set; } = true;
            public string? Description { get; set; }
            public string? Image { get; set; }
            public string? Attributes { get; set; }
            public int? StockQuantity { get; set; } = 0;
            public int? MinStockThreshold { get; set; } = 5;
        }

        public class ProductUpdateDto : ProductCreateDto { }

        public class OrderCreateDto { public int UserId { get; set; } public string? Comment { get; set; } }


        public class OrderStatusDto { public int Id { get; set; } public string Name { get; set; } = null!; public string? Description { get; set; } }

        public class AdminStatsDto { public int TotalUsers { get; set; } public int TotalOrders { get; set; } public decimal AverageCheck { get; set; } public string? MostPopularProduct { get; set; } public int PopularProductOrders { get; set; } }

        public class OrderItemDto { public int Id { get; set; } public int OrderId { get; set; } public int ProductId { get; set; } public string? ProductName { get; set; } public string? ProductBrand { get; set; } public int Quantity { get; set; } public decimal PriceAtTime { get; set; } public DateTime? CreatedAt { get; set; } }

        public class UserCreateDto { public string Login { get; set; } = null!; public string Email { get; set; } = null!; public string? Password { get; set; } public string? Phone { get; set; } public int? RoleId { get; set; } public bool IsActive { get; set; } = true; }

        public class UserUpdateDto : UserCreateDto { }

        public class StockMovementDto { public int Id { get; set; } public int ProductId { get; set; } public string UserName { get; set; } = null!; public int QuantityChange { get; set; } public string MovementType { get; set; } = null!; public string? Comment { get; set; } public DateTime CreatedAt { get; set; } }

        public class StockSummaryDto { public int TotalProducts { get; set; } public decimal TotalStockValue { get; set; } public int LowStockCount { get; set; } public int OutOfStockCount { get; set; } public DateTime GeneratedAt { get; set; } }

        public class UserBonusDto { public int UserId { get; set; } public string UserName { get; set; } = null!; public int Balance { get; set; } public DateTime LastUpdated { get; set; } public BonusRulesDto? Rules { get; set; } }

        public class BonusTransactionDto { public int Id { get; set; } public int UserId { get; set; } public int? OrderId { get; set; } public int PointsChange { get; set; } public string OperationType { get; set; } = null!; public string? Description { get; set; } public int BalanceAfter { get; set; } public DateTime CreatedAt { get; set; } }

        public class BonusEarnDto { public int UserId { get; set; } public int OrderId { get; set; } public int OrderAmount { get; set; } }

        public class BonusEarnResultDto { public bool Success { get; set; } public string? Message { get; set; } public int PointsEarned { get; set; } public int NewBalance { get; set; } public int OldBalance { get; set; } }

        public class BonusSpendDto { public int UserId { get; set; } public int PointsToSpend { get; set; } public int OrderAmount { get; set; } }

        public class BonusSpendResultDto { public bool Success { get; set; } public string? Message { get; set; } public int PointsSpent { get; set; } public decimal DiscountAmount { get; set; } public int NewBalance { get; set; } public int OldBalance { get; set; } public int MaxAllowed { get; set; } }

        public class BonusLinkOrderDto { public int TransactionId { get; set; } public int OrderId { get; set; } }

        public class BonusAdjustDto { public int AdminUserId { get; set; } public int PointsChange { get; set; } public string? Description { get; set; } }

        public class BonusAdjustResultDto { public bool Success { get; set; } public string? Message { get; set; } public int PointsChanged { get; set; } public int NewBalance { get; set; } public int OldBalance { get; set; } }

        public class BonusStatsDto { public int TotalUsersWithBonus { get; set; } public long TotalPointsIssued { get; set; } public long TotalPointsSpent { get; set; } public long TotalPointsActive { get; set; } public int TotalTransactions { get; set; } public double AverageBalance { get; set; } public DateTime GeneratedAt { get; set; } }

        public class BonusRulesDto { public int EarnRatePercent { get; set; } = 1; public int MinOrderForEarn { get; set; } = 500; public int MaxSpendPercent { get; set; } = 50; public int PointsToRuble { get; set; } = 1; public int ExpirationDays { get; set; } = 365; }

        public class CashierReportDto { public int UserId { get; set; } public string CashierName { get; set; } = string.Empty; public DateTime WorkDate { get; set; } public int OrdersCount { get; set; } public decimal TotalAmount { get; set; } }

        public class CashierReportRequest { public DateTime DateFrom { get; set; } public DateTime DateTo { get; set; } }
    }
}