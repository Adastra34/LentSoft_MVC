using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Models;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class TiendaViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly ICartService _cartService;
    private readonly ILocalizationService _locService;
    private readonly IFavoriteService _favService;
    private readonly IOrderHistoryService _orderService;
    private readonly IInvoiceService _invoiceService;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedCategory = "Todas";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCheckoutError))]
    private string? _checkoutErrorMessage;

    [ObservableProperty]
    private bool _isCheckoutConnectionError;

    public bool HasCheckoutError => !string.IsNullOrWhiteSpace(CheckoutErrorMessage);

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _hasError;

    [ObservableProperty]
    private string? _errorMessage;

    public bool ShowEmptyState => !HasError && Products.Count == 0;

    [ObservableProperty]
    private ProductDto? _selectedProduct;

    [ObservableProperty]
    private bool _isDetailModalVisible;

    [ObservableProperty]
    private bool _isCartModalVisible;

    [ObservableProperty]
    private bool _isCartListStepVisible = true;

    [ObservableProperty]
    private bool _isCheckoutStepVisible = false;

    [ObservableProperty]
    private string _cardNumber = string.Empty;

    [ObservableProperty]
    private string _cardHolderName = string.Empty;

    [ObservableProperty]
    private string _cardExpiry = string.Empty;

    [ObservableProperty]
    private string _cardCvv = string.Empty;

    [ObservableProperty]
    private string _shippingAddress = string.Empty;

    [ObservableProperty]
    private int _cartItemCount;

    [ObservableProperty]
    private string _cartTotalDisplay = "$ 0 COP";

    [ObservableProperty]
    private bool _isToastVisible;

    [ObservableProperty]
    private string _toastMessage = "Producto añadido al carrito";

    [ObservableProperty]
    private string _currentLanguageDisplay = "ES";

    [ObservableProperty]
    private string _selectedProductFavHeart = "icon_heart.svg";

    [ObservableProperty]
    private bool _isChatModalVisible;

    [ObservableProperty]
    private string _chatInputText = string.Empty;

    public ObservableCollection<ChatMessageDto> ChatMessages { get; } = new();

    // Dynamic Localized UI String Properties
    [ObservableProperty] private string _shopTitle = "Tienda Óptica";
    [ObservableProperty] private string _searchPlaceholderText = "Buscar monturas, lentes...";
    [ObservableProperty] private string _categoryAllText = "Todas";
    [ObservableProperty] private string _categoryFramesText = "Monturas";
    [ObservableProperty] private string _categoryContactText = "Contacto";
    [ObservableProperty] private string _categorySunText = "Sol";
    [ObservableProperty] private string _categoryAccText = "Accesorios";
    [ObservableProperty] private string _addToCartText = "Añadir al Carrito";
    [ObservableProperty] private string _cartTitleText = "Tu Carrito de Compras";
    [ObservableProperty] private string _checkoutButtonText = "Proceder al pago =";
    [ObservableProperty] private string _paymentTitleText = "Método de Pago Simulado";
    [ObservableProperty] private string _cardNumberText = "Número de Tarjeta";
    [ObservableProperty] private string _cardHolderText = "Nombre en la Tarjeta";
    [ObservableProperty] private string _cardExpiryText = "Fecha de Expiración";
    [ObservableProperty] private string _cardCvvText = "CVV";
    [ObservableProperty] private string _shippingAddressText = "Dirección de Envío";
    [ObservableProperty] private string _confirmPaymentText = "Confirmar Pago";
    [ObservableProperty] private string _descriptionText = "Descripción";
    [ObservableProperty] private string _warrantyTitle = "Garantía incluida";
    [ObservableProperty] private string _warrantyDesc = "Cobertura de 12 meses ante defectos de fábrica en todas tus monturas.";
    [ObservableProperty] private string _shippingTitle = "Envío gratis";
    [ObservableProperty] private string _shippingDesc = "Recibe tu pedido a domicilio en un plazo de 3 a 5 días hábiles sin costo.";
    [ObservableProperty] private string _qualityTitle = "Calidad garantizada";
    [ObservableProperty] private string _qualityDesc = "Materiales duraderos, cómodos y avalados por profesionales de la salud visual.";
    [ObservableProperty] private string _noProductsText = "No se encontraron productos";
    [ObservableProperty] private string _noProductsSubtext = "Prueba con otra categoría o búsqueda.";
    [ObservableProperty] private string _emptyCartTitle = "Tu carrito está vacío";
    [ObservableProperty] private string _emptyCartSubtitle = "Explora la tienda y añade tus productos preferidos.";
    [ObservableProperty] private string _backText = "← Regresar";

    public ObservableCollection<ProductDto> Products { get; } = new();
    public ObservableCollection<CartItemDto> CartItems { get; } = new();

    public ObservableCollection<string> Categories { get; } = new()
    {
        "Todas",
        "Monturas",
        "Contacto",
        "Sol",
        "Accesorios"
    };

    public TiendaViewModel(
        IApiService apiService,
        ICartService cartService,
        ILocalizationService locService,
        IFavoriteService favService,
        IOrderHistoryService orderService,
        IInvoiceService invoiceService)
    {
        _apiService = apiService;
        _cartService = cartService;
        _locService = locService;
        _favService = favService;
        _orderService = orderService;
        _invoiceService = invoiceService;

        _cartService.CartChanged += OnCartChanged;
        _locService.LanguageChanged += OnLanguageChanged;
        _favService.FavoritesChanged += OnFavoritesChanged;

        ChatMessages.Add(new ChatMessageDto
        {
            Sender = "Bot",
            Message = _locService.GetString("Chat_Greeting")
        });
        ToastMessage = _locService.GetString("AddedToCart");

        RefreshCartState();
        RefreshLanguageDisplay();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            RefreshLanguageDisplay();
        });
    }

    private void OnFavoritesChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (SelectedProduct != null)
            {
                SelectedProductFavHeart = _favService.IsFavorite(SelectedProduct.Id) ? "icon_heart_filled.svg" : "icon_heart.svg";
            }
        });
    }

    private void RefreshLanguageDisplay()
    {
        CurrentLanguageDisplay = _locService.CurrentLanguage == "ES" ? "ES" : "EN";

        ShopTitle = _locService.GetString("ShopTitle");
        SearchPlaceholderText = _locService.GetString("SearchPlaceholder");
        CategoryAllText = _locService.GetString("All");
        CategoryFramesText = _locService.GetString("Frames");
        CategoryContactText = _locService.GetString("ContactLenses");
        CategorySunText = _locService.GetString("Sun");
        CategoryAccText = _locService.GetString("Accessories");
        AddToCartText = _locService.GetString("AddToCart");
        CartTitleText = _locService.GetString("CartTitle");
        CheckoutButtonText = _locService.GetString("CheckoutButton");
        PaymentTitleText = _locService.GetString("PaymentTitle");
        CardNumberText = _locService.GetString("CardNumber");
        CardHolderText = _locService.GetString("CardHolder");
        CardExpiryText = _locService.GetString("Expiry");
        CardCvvText = _locService.GetString("Cvv");
        ShippingAddressText = _locService.GetString("Address");
        ConfirmPaymentText = _locService.GetString("ConfirmPayment");
        DescriptionText = _locService.GetString("Description");
        WarrantyTitle = _locService.GetString("WarrantyTitle");
        WarrantyDesc = _locService.GetString("WarrantyDesc");
        ShippingTitle = _locService.GetString("ShippingTitle");
        ShippingDesc = _locService.GetString("ShippingDesc");
        QualityTitle = _locService.GetString("QualityTitle");
        QualityDesc = _locService.GetString("QualityDesc");
        NoProductsText = _locService.GetString("NoProductsFound");
        NoProductsSubtext = _locService.GetString("TryAnotherCategory");
        EmptyCartTitle = _locService.GetString("EmptyCartText");
        EmptyCartSubtitle = _locService.GetString("EmptyCartSubtext");
        BackText = _locService.GetString("Back");

        if (Products.Count > 0)
        {
            var currentList = Products.ToList();
            Products.Clear();
            foreach (var p in currentList)
            {
                Products.Add(p);
            }
        }

        if (ChatMessages.Count == 1 && ChatMessages[0].IsBot)
        {
            ChatMessages[0].Message = _locService.GetString("Chat_Greeting");
        }

        if (ChatMessages.Count > 0)
        {
            var currentMessages = ChatMessages.ToList();
            ChatMessages.Clear();
            foreach (var msg in currentMessages)
            {
                ChatMessages.Add(msg);
            }
        }
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        string nextLang = _locService.CurrentLanguage == "ES" ? "EN" : "ES";
        _locService.SetLanguage(nextLang);
        ShowGreenToast(nextLang == "ES" ? "Idioma: Español (ES)" : "Language: English (EN)");
    }

    private void OnCartChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(RefreshCartState);
    }

    private void RefreshCartState()
    {
        CartItemCount = _cartService.TotalItemsCount;
        CartTotalDisplay = _cartService.DisplayTotalAmount;

        var currentItems = _cartService.Items.ToList();
        
        for (int i = CartItems.Count - 1; i >= 0; i--)
        {
            if (!currentItems.Any(ci => ci.Product.Id == CartItems[i].Product.Id))
            {
                CartItems.RemoveAt(i);
            }
        }

        foreach (var item in currentItems)
        {
            var existing = CartItems.FirstOrDefault(ci => ci.Product.Id == item.Product.Id);
            if (existing == null)
            {
                CartItems.Add(item);
            }
            else
            {
                existing.Cantidad = item.Cantidad;
            }
        }
    }

    [RelayCommand]
    public async Task LoadProductsAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            HasError = false;
            Products.Clear();

            string? catQuery = SelectedCategory.Equals("Todas", StringComparison.OrdinalIgnoreCase) ? null : SelectedCategory;
            var list = await _apiService.GetProductsAsync(catQuery, SearchText);

            foreach (var p in list)
            {
                Products.Add(p);
            }
        }
        catch (ApiUnavailableException ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    [RelayCommand]
    private async Task SelectCategoryAsync(string category)
    {
        if (SelectedCategory == category) return;

        SelectedCategory = category;
        await LoadProductsAsync();
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        await LoadProductsAsync();
    }

    [RelayCommand]
    private void ProductSelected(ProductDto product)
    {
        if (product == null) return;
        SelectedProduct = product;
        SelectedProductFavHeart = _favService.IsFavorite(product.Id) ? "icon_heart_filled.svg" : "icon_heart.svg";
        IsDetailModalVisible = true;
    }

    [RelayCommand]
    private void CloseDetailModal()
    {
        IsDetailModalVisible = false;
        SelectedProduct = null;
    }

    [RelayCommand]
    private void ToggleFavorite(ProductDto? product)
    {
        var target = product ?? SelectedProduct;
        if (target == null) return;

        _favService.ToggleFavorite(target);
        bool isFav = _favService.IsFavorite(target.Id);
        SelectedProductFavHeart = isFav ? "icon_heart_filled.svg" : "icon_heart.svg";

        int index = Products.IndexOf(target);
        if (index >= 0)
        {
            Products[index] = target;
        }

        ShowGreenToast(isFav ? $"{target.DisplayNombre} {_locService.GetString("MyFavorites")}" : $"{target.DisplayNombre}");
    }

    [RelayCommand]
    private void OpenChatModal()
    {
        IsChatModalVisible = true;
    }

    [RelayCommand]
    private void CloseChatModal()
    {
        IsChatModalVisible = false;
    }

    [RelayCommand]
    private async Task SendChatMessageAsync()
    {
        if (string.IsNullOrWhiteSpace(ChatInputText)) return;

        string userText = ChatInputText.Trim();
        ChatInputText = string.Empty;

        ChatMessages.Add(new ChatMessageDto
        {
            Sender = "User",
            Message = userText
        });

        var botReply = await _apiService.AskChatBotAsync(userText, ChatMessages.ToList());
        ChatMessages.Add(new ChatMessageDto
        {
            Sender = "Bot",
            Message = botReply
        });
    }

    [RelayCommand]
    private void AddToCart(ProductDto? product)
    {
        var targetProduct = product ?? SelectedProduct;
        if (targetProduct == null) return;

        _cartService.AddProduct(targetProduct);
        CloseDetailModal();

        ShowGreenToast(_locService.GetString("AddedToCart"));
    }

    private void ShowGreenToast(string message)
    {
        ToastMessage = message;
        IsToastVisible = true;

        Task.Run(async () =>
        {
            await Task.Delay(2500);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                IsToastVisible = false;
            });
        });
    }

    [RelayCommand]
    private void OpenCartModal()
    {
        CheckoutErrorMessage = null;
        IsCheckoutConnectionError = false;
        IsCartListStepVisible = true;
        IsCheckoutStepVisible = false;
        IsCartModalVisible = true;
    }

    [RelayCommand]
    private void CloseCartModal()
    {
        CheckoutErrorMessage = null;
        IsCheckoutConnectionError = false;
        IsCartModalVisible = false;
        IsCartListStepVisible = true;
        IsCheckoutStepVisible = false;
    }

    [RelayCommand]
    private void IncreaseCartItem(int productId)
    {
        _cartService.IncreaseQuantity(productId);
    }

    [RelayCommand]
    private void DecreaseCartItem(int productId)
    {
        _cartService.DecreaseQuantity(productId);
    }

    [RelayCommand]
    private void RemoveCartItem(int productId)
    {
        _cartService.RemoveProduct(productId);
    }

    [RelayCommand]
    private async Task ProceedToCheckoutAsync()
    {
        if (_cartService.TotalItemsCount == 0)
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_CarritoVacioTitulo"),
                _locService.GetString("Tienda_Val_CarritoVacio"),
                _locService.GetString("Accept"));
            return;
        }

        CheckoutErrorMessage = null;
        IsCheckoutConnectionError = false;
        IsCartListStepVisible = false;
        IsCheckoutStepVisible = true;
    }

    [RelayCommand]
    private void BackToCartList()
    {
        CheckoutErrorMessage = null;
        IsCheckoutConnectionError = false;
        IsCheckoutStepVisible = false;
        IsCartListStepVisible = true;
    }

    [RelayCommand]
    private async Task ConfirmPaymentAsync()
    {
        if (IsBusy) return;

        CheckoutErrorMessage = null;
        IsCheckoutConnectionError = false;

        if (_cartService.TotalItemsCount == 0)
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_CarritoVacioTitulo"),
                _locService.GetString("Tienda_Val_CarritoVacio"),
                _locService.GetString("Accept"));
            return;
        }

        if (string.IsNullOrWhiteSpace(ShippingAddress))
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_CampoRequerido"),
                _locService.GetString("Tienda_Val_DireccionRequerida"),
                _locService.GetString("Accept"));
            return;
        }

        if (string.IsNullOrWhiteSpace(CardHolderName))
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_CampoRequerido"),
                _locService.GetString("Tienda_Val_TitularRequerido"),
                _locService.GetString("Accept"));
            return;
        }

        // Validación algoritmo de Luhn y formato de tarjeta
        var cleanCardNum = Regex.Replace(CardNumber ?? string.Empty, @"[^\d]", "");
        if (cleanCardNum.Length < 13 || cleanCardNum.Length > 19 || !IsValidLuhn(cleanCardNum))
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_TarjetaInvalidaTitulo"),
                _locService.GetString("Tienda_Val_TarjetaInvalida"),
                _locService.GetString("Accept"));
            return;
        }

        // Validación de fecha de expiración (MM/YY)
        var expiryMatch = Regex.Match((CardExpiry ?? string.Empty).Trim(), @"^(0[1-9]|1[0-2])\/(\d{2})$");
        if (!expiryMatch.Success)
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_FechaInvalidaTitulo"),
                _locService.GetString("Tienda_Val_FechaInvalida"),
                _locService.GetString("Accept"));
            return;
        }

        int expMonth = int.Parse(expiryMatch.Groups[1].Value);
        int expYear = 2000 + int.Parse(expiryMatch.Groups[2].Value);
        var now = DateTime.UtcNow;
        if (expYear < now.Year || (expYear == now.Year && expMonth < now.Month))
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_TarjetaExpiradaTitulo"),
                _locService.GetString("Tienda_Val_TarjetaExpirada"),
                _locService.GetString("Accept"));
            return;
        }

        // Validación de CVV (3 o 4 dígitos)
        var cleanCvv = Regex.Replace(CardCvv ?? string.Empty, @"[^\d]", "");
        if (cleanCvv.Length < 3 || cleanCvv.Length > 4)
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_Val_CvvInvalidoTitulo"),
                _locService.GetString("Tienda_Val_CvvInvalido"),
                _locService.GetString("Accept"));
            return;
        }

        try
        {
            IsBusy = true;

            var request = new MobileCheckoutRequestDto
            {
                Items = _cartService.Items.Select(i => new MobileCheckoutItemRequestDto
                {
                    ProductId = i.Product.Id,
                    Cantidad = i.Cantidad
                }).ToList(),
                NumeroTarjeta = cleanCardNum,
                NombreTarjeta = CardHolderName.Trim(),
                Expiracion = CardExpiry!.Trim(),
                Cvv = cleanCvv,
                DireccionEnvio = ShippingAddress.Trim()
            };

            var response = await _apiService.CheckoutAsync(request);

            // Compra real exitosa: vaciar carrito local y limpiar tarjeta
            _cartService.Clear();
            CardNumber = string.Empty;
            CardHolderName = string.Empty;
            CardExpiry = string.Empty;
            CardCvv = string.Empty;

            // Refrescar facturas y pedidos desde el servidor sin bloquear el éxito si alguno tarda
            try
            {
                var serverInvoices = await _apiService.GetInvoicesAsync();
                _invoiceService.SyncInvoices(serverInvoices);
            }
            catch { }

            try
            {
                await _apiService.GetOrdersAsync();
            }
            catch { }

            CloseCartModal();

            string invoiceRef = !string.IsNullOrWhiteSpace(response.NumeroFactura)
                ? response.NumeroFactura
                : response.NumeroPedido;
            ShowGreenToast(string.Format(_locService.GetString("Tienda_CheckoutSuccessWithInvoice"), invoiceRef));
        }
        catch (CheckoutValidationException ex)
        {
            IsCheckoutConnectionError = false;
            CheckoutErrorMessage = ex.Message;
            await Shell.Current.DisplayAlert(
                _locService.GetString("Tienda_CheckoutErrorTitle"),
                ex.Message,
                _locService.GetString("Accept"));
        }
        catch (ApiUnavailableException ex)
        {
            IsCheckoutConnectionError = true;
            CheckoutErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            IsCheckoutConnectionError = true;
            CheckoutErrorMessage = _locService.GetString("Error_NoConnection");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool IsValidLuhn(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return false;

        int sum = 0;
        bool alternate = false;

        for (int i = number.Length - 1; i >= 0; i--)
        {
            if (!char.IsDigit(number[i])) return false;

            int n = number[i] - '0';
            if (alternate)
            {
                n *= 2;
                if (n > 9) n -= 9;
            }

            sum += n;
            alternate = !alternate;
        }

        return sum % 10 == 0;
    }
}
