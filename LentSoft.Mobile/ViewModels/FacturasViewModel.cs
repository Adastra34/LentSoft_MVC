using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Models;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class FacturasViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly IInvoiceService _invoiceService;
    private readonly ILocalizationService _locService;

    private int _currentInvoiceId;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _isEmpty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _hasError;

    [ObservableProperty]
    private string? _errorMessage;

    public bool ShowEmptyState => IsEmpty && !HasError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetailContent), nameof(CanDownloadPdf))]
    private InvoiceDto? _selectedInvoice;

    [ObservableProperty]
    private bool _isDetailModalVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetailContent), nameof(CanDownloadPdf))]
    private bool _isLoadingDetail;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetailContent), nameof(CanDownloadPdf))]
    private bool _hasDetailError;

    [ObservableProperty]
    private string? _detailErrorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadPdf), nameof(DownloadPdfButtonText))]
    private bool _isDownloadingPdf;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPdfError))]
    private string? _pdfErrorMessage;

    public bool HasDetailContent => !IsLoadingDetail && !HasDetailError && SelectedInvoice != null;
    public bool HasPdfError => !string.IsNullOrWhiteSpace(PdfErrorMessage);
    public bool CanDownloadPdf => !IsDownloadingPdf && HasDetailContent;
    public string DownloadPdfButtonText => IsDownloadingPdf
        ? _locService.GetString("Facturas_Detalle_DescargandoPdf")
        : _locService.GetString("Facturas_Detalle_DescargarPdf");

    public ObservableCollection<InvoiceDto> Invoices { get; } = new();

    public FacturasViewModel(IApiService apiService, IInvoiceService invoiceService, ILocalizationService locService)
    {
        _apiService = apiService;
        _invoiceService = invoiceService;
        _locService = locService;

        _invoiceService.InvoicesChanged += OnInvoicesChanged;
        _locService.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            OnPropertyChanged(nameof(DownloadPdfButtonText));

            if (Invoices.Count > 0)
            {
                var currentInvoices = Invoices.ToList();
                Invoices.Clear();
                foreach (var inv in currentInvoices)
                {
                    Invoices.Add(inv);
                }
            }

            if (SelectedInvoice != null)
            {
                OnPropertyChanged(nameof(SelectedInvoice));
            }
        });
    }

    private void OnInvoicesChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(SyncFromService);
    }

    private void SyncFromService()
    {
        Invoices.Clear();
        foreach (var inv in _invoiceService.Invoices)
        {
            Invoices.Add(inv);
        }
        IsEmpty = Invoices.Count == 0;
    }

    [RelayCommand]
    public async Task LoadInvoicesAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            HasError = false;

            var apiList = await _apiService.GetInvoicesAsync();
            _invoiceService.SyncInvoices(apiList);
            SyncFromService();
        }
        catch (ApiUnavailableException ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
            IsEmpty = false;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
            IsEmpty = false;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task InvoiceSelectedAsync(InvoiceDto invoice)
    {
        if (invoice == null) return;

        _currentInvoiceId = invoice.Id;
        SelectedInvoice = invoice;
        PdfErrorMessage = null;
        IsDetailModalVisible = true;

        await LoadInvoiceDetailAsync(invoice.Id);
    }

    [RelayCommand]
    private async Task RetryDetailAsync()
    {
        if (_currentInvoiceId <= 0) return;
        await LoadInvoiceDetailAsync(_currentInvoiceId);
    }

    private async Task LoadInvoiceDetailAsync(int invoiceId)
    {
        if (IsLoadingDetail) return;

        try
        {
            IsLoadingDetail = true;
            HasDetailError = false;
            DetailErrorMessage = null;

            var detail = await _apiService.GetInvoiceDetailAsync(invoiceId);
            if (_currentInvoiceId == invoiceId)
            {
                SelectedInvoice = detail;
            }
        }
        catch (ApiUnavailableException ex)
        {
            HasDetailError = true;
            DetailErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            HasDetailError = true;
            DetailErrorMessage = _locService.GetString("Facturas_Detalle_ErrorCargar");
        }
        finally
        {
            IsLoadingDetail = false;
        }
    }

    [RelayCommand]
    private async Task DownloadPdfAsync()
    {
        if (IsDownloadingPdf || SelectedInvoice == null) return;

        try
        {
            IsDownloadingPdf = true;
            PdfErrorMessage = null;

            var pdfBytes = await _apiService.DownloadInvoicePdfAsync(SelectedInvoice.Id);
            var rawName = string.IsNullOrWhiteSpace(SelectedInvoice.NumeroFactura)
                ? $"Factura-{SelectedInvoice.Id}"
                : SelectedInvoice.NumeroFactura;
            var safeName = string.Concat(rawName.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = $"Factura-{SelectedInvoice.Id}";
            var fileName = safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? safeName : $"{safeName}.pdf";

            var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);
            await File.WriteAllBytesAsync(filePath, pdfBytes);

            bool opened = false;
            try
            {
                opened = await Launcher.Default.OpenAsync(new OpenFileRequest(fileName, new ReadOnlyFile(filePath, "application/pdf")));
            }
            catch
            {
                opened = false;
            }

            if (!opened)
            {
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = fileName,
                    File = new ShareFile(filePath, "application/pdf")
                });
            }
        }
        catch (ApiUnavailableException ex)
        {
            PdfErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            PdfErrorMessage = _locService.GetString("Facturas_Detalle_PdfError");
        }
        finally
        {
            IsDownloadingPdf = false;
        }
    }

    [RelayCommand]
    private void CloseDetailModal()
    {
        IsDetailModalVisible = false;
        SelectedInvoice = null;
        HasDetailError = false;
        DetailErrorMessage = null;
        PdfErrorMessage = null;
        _currentInvoiceId = 0;
    }
}
