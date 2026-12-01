using System.IO;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Models.ViewModels;
using LentSoft.Web.Services;
using LentSoft.Web.Services.FrameModels;
using LentSoft.Web.Services.Reviews;

namespace LentSoft.Web.Controllers;

public class ProductController : Controller
{
    private readonly IProductService _productService;
    private readonly IFavoriteService _favoriteService;
    private readonly IFileStorageService _fileStorageService;
    private readonly IReviewStore? _reviewStore;
    private readonly IFrameModelStore? _frameModelStore;
    private readonly ILogger<ProductController>? _logger;

    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxImageSizeBytes = 5 * 1024 * 1024; // 5 MB

    [ActivatorUtilitiesConstructor]
    public ProductController(
        IProductService productService,
        IFavoriteService favoriteService,
        IFileStorageService fileStorageService,
        IReviewStore? reviewStore = null,
        IFrameModelStore? frameModelStore = null,
        ILogger<ProductController>? logger = null)
    {
        _productService = productService;
        _favoriteService = favoriteService;
        _fileStorageService = fileStorageService;
        _reviewStore = reviewStore;
        _frameModelStore = frameModelStore;
        _logger = logger;
    }

    public ProductController(
        IProductService productService,
        IFavoriteService favoriteService,
        IWebHostEnvironment webHostEnvironment,
        ILogger<ProductController>? logger = null)
        : this(productService, favoriteService, new LocalFileStorageService(webHostEnvironment, Microsoft.Extensions.Options.Options.Create(new FileStorageSettings())), null, null, logger)
    {
    }

    /// <summary>
    /// Public store page — migrated from Views/tienda.html
    /// </summary>
    public async Task<IActionResult> Tienda(string? categoria, string? marca, string? rangoPrecio, string? search = null)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var products = await _productService.FilterAsync(categoria, marca, rangoPrecio, normalizedSearch);
        var categorias = await _productService.GetCategoriasAsync();
        var marcas = await _productService.GetMarcasAsync();
        var featured = await _productService.GetFeaturedAsync();

        // Load user favorites if authenticated
        var favoriteIds = new HashSet<int>();
        if (User.Identity?.IsAuthenticated == true)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(userIdStr, out var userId))
            {
                favoriteIds = await _favoriteService.GetUserFavoriteProductIdsAsync(userId);
            }
        }

        var viewModel = new ProductListViewModel
        {
            Products = products,
            FeaturedProducts = featured,
            Categoria = categoria,
            Marca = marca,
            RangoPrecio = rangoPrecio,
            Search = normalizedSearch,
            Categorias = categorias,
            Marcas = marcas,
            FavoriteProductIds = favoriteIds
        };

        if (_reviewStore != null)
        {
            var allIds = products.Select(p => p.Id).Concat(featured.Select(p => p.Id));
            ViewBag.ReviewSummaries = await _reviewStore.GetSummariesAsync(allIds);
        }

        return View(viewModel);
    }

    /// <summary>
    /// Toggle favorite via AJAX — returns JSON { isFavorite: true/false }
    /// </summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ToggleFavorite(int productId)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var isFavorite = await _favoriteService.ToggleFavoriteAsync(userId, productId);
            return Json(new { success = true, isFavorite });
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al conmutar favorito para producto {ProductId}", productId);
            return Json(new { success = false, message = "Ocurrió un error al procesar la solicitud." });
        }
    }

    /// <summary>
    /// Admin: Create product (POST) — migrated from ProductController.js create()
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Product product, IFormFile? ImagenArchivo, List<IFormFile>? ImagenesAdicionales)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.Headers.Accept.ToString().Contains("application/json");

        if (ImagenArchivo != null && ImagenArchivo.Length > 0)
        {
            var (success, relativePath, error) = await _fileStorageService.SaveImageAsync(ImagenArchivo, "products", AllowedImageExtensions, MaxImageSizeBytes);
            if (!success)
            {
                if (isAjax) return Json(new { success = false, message = error });
                TempData["ErrorMessage"] = error;
                return RedirectToAction("Admin", "Dashboard");
            }
            product.ImagenUrl = relativePath;
        }

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del producto no válidos.";
            if (isAjax) return Json(new { success = false, message = firstError });
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Admin", "Dashboard");
        }

        if (!Request.Form.ContainsKey("StockBodega") && !Request.Form.ContainsKey("StockLocal"))
        {
            product.StockBodega = product.Stock;
            product.StockLocal = 0;
        }
        product.RecalcularStockTotal();

        if (product.Stock == 0)
        {
            product.Activo = false;
        }

        try
        {
            var created = await _productService.CreateAsync(product);

            if (ImagenesAdicionales != null && ImagenesAdicionales.Count > 0)
            {
                var dbContext = HttpContext.RequestServices.GetService<LentSoftDbContext>();
                if (dbContext != null)
                {
                    int order = 1;
                    foreach (var file in ImagenesAdicionales)
                    {
                        if (file != null && file.Length > 0)
                        {
                            var (saved, path, _) = await _fileStorageService.SaveImageAsync(file, "products", AllowedImageExtensions, MaxImageSizeBytes);
                            if (saved && !string.IsNullOrEmpty(path))
                            {
                                dbContext.ProductImages.Add(new ProductImage
                                {
                                    ProductId = created.Id,
                                    ImagenUrl = path,
                                    Orden = order++,
                                    FechaCreacion = DateTime.UtcNow
                                });
                            }
                        }
                    }
                    await dbContext.SaveChangesAsync();
                }
            }

            if (isAjax) return Json(new { success = true, message = "Producto creado exitosamente.", data = created });
            TempData["SuccessMessage"] = "Producto creado exitosamente.";
        }
        catch (DbUpdateConcurrencyException)
        {
            var msg = "El producto fue modificado por otro usuario, vuelve a intentarlo.";
            if (isAjax) return Json(new { success = false, message = msg });
            TempData["ErrorMessage"] = msg;
        }
        catch (InvalidOperationException ex)
        {
            if (isAjax) return Json(new { success = false, message = ex.Message });
            TempData["ErrorMessage"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al crear el producto {Nombre}", product.Nombre);
            var safeMsg = "Ocurrió un error al crear el producto. Por favor intente más tarde.";
            if (isAjax) return Json(new { success = false, message = safeMsg });
            TempData["ErrorMessage"] = safeMsg;
        }

        return RedirectToAction("Admin", "Dashboard");
    }

    /// <summary>
    /// Elimina una foto adicional por Id (solo admin)
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int id)
    {
        var dbContext = HttpContext.RequestServices.GetService<LentSoftDbContext>();
        if (dbContext == null)
        {
            return Json(new { success = false, message = "Servicio de datos no disponible." });
        }

        var image = await dbContext.ProductImages.FindAsync(id);
        if (image == null)
        {
            return Json(new { success = false, message = "Foto adicional no encontrada." });
        }

        if (!string.IsNullOrEmpty(image.ImagenUrl))
        {
            _fileStorageService.DeleteFile(image.ImagenUrl);
        }

        dbContext.ProductImages.Remove(image);
        await dbContext.SaveChangesAsync();

        return Json(new { success = true, message = "Foto adicional eliminada exitosamente." });
    }

    /// <summary>
    /// Admin: Delete product — migrated from ProductController.js delete()
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.Headers.Accept.ToString().Contains("application/json");

        try
        {
            var dbContext = HttpContext.RequestServices.GetService<LentSoftDbContext>();
            if (dbContext != null)
            {
                var additionalImages = await dbContext.ProductImages.Where(pi => pi.ProductId == id).ToListAsync();
                foreach (var img in additionalImages)
                {
                    if (!string.IsNullOrEmpty(img.ImagenUrl))
                    {
                        _fileStorageService.DeleteFile(img.ImagenUrl);
                    }
                }
            }

            var deleted = await _productService.DeleteAsync(id);
            if (deleted)
            {
                if (isAjax) return Json(new { success = true, message = "Producto eliminado exitosamente.", id });
                TempData["SuccessMessage"] = "Producto eliminado exitosamente.";
            }
            else
            {
                if (isAjax) return Json(new { success = false, message = "Producto no encontrado." });
                TempData["ErrorMessage"] = "Producto no encontrado.";
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            var msg = "El producto fue modificado por otro usuario, vuelve a intentarlo.";
            if (isAjax) return Json(new { success = false, message = msg });
            TempData["ErrorMessage"] = msg;
        }
        catch (InvalidOperationException ex)
        {
            if (isAjax) return Json(new { success = false, message = ex.Message });
            TempData["ErrorMessage"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al eliminar el producto #{Id}", id);
            var safeMsg = "Ocurrió un error al eliminar el producto. Por favor intente más tarde.";
            if (isAjax) return Json(new { success = false, message = safeMsg });
            TempData["ErrorMessage"] = safeMsg;
        }

        return RedirectToAction("Admin", "Dashboard");
    }

    /// <summary>
    /// Admin: Get product data for editing (GET)
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await _productService.GetByIdAsync(id);
        if (product == null)
        {
            return NotFound();
        }
        return Json(product);
    }

    /// <summary>
    /// Admin: Edit product (POST)
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Product product, IFormFile? ImagenArchivo, List<IFormFile>? ImagenesAdicionales)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.Headers.Accept.ToString().Contains("application/json");

        var existingProduct = await _productService.GetByIdAsync(product.Id);
        if (existingProduct == null)
        {
            if (isAjax) return Json(new { success = false, message = "Producto no encontrado." });
            TempData["ErrorMessage"] = "Producto no encontrado.";
            return RedirectToAction("Admin", "Dashboard", new { section = "inventario", subtab = "productos" });
        }

        string? oldImageUrlToDelete = null;

        if (ImagenArchivo != null && ImagenArchivo.Length > 0)
        {
            var (success, relativePath, error) = await _fileStorageService.SaveImageAsync(ImagenArchivo, "products", AllowedImageExtensions, MaxImageSizeBytes);
            if (!success)
            {
                if (isAjax) return Json(new { success = false, message = error });
                TempData["ErrorMessage"] = error;
                return RedirectToAction("Admin", "Dashboard", new { section = "inventario", subtab = "productos" });
            }
            oldImageUrlToDelete = existingProduct.ImagenUrl;
            product.ImagenUrl = relativePath;
        }
        else
        {
            // Conservar la imagen existente si no se sube nada nuevo
            if (string.IsNullOrWhiteSpace(product.ImagenUrl))
            {
                product.ImagenUrl = existingProduct.ImagenUrl;
            }
        }

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del producto no válidos.";
            if (isAjax) return Json(new { success = false, message = firstError });
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Admin", "Dashboard", new { section = "inventario", subtab = "productos" });
        }

        if (!Request.Form.ContainsKey("StockBodega") && !Request.Form.ContainsKey("StockLocal"))
        {
            product.StockBodega = product.Stock;
            product.StockLocal = 0;
        }
        product.RecalcularStockTotal();

        if (product.Stock == 0)
        {
            product.Activo = false;
        }

        try
        {
            var updated = await _productService.UpdateAsync(product.Id, product);
            if (updated == null)
            {
                if (isAjax) return Json(new { success = false, message = "Producto no encontrado." });
                TempData["ErrorMessage"] = "Producto no encontrado.";
            }
            else
            {
                // Si la actualización fue exitosa y se subió una nueva imagen, borrar la previa si era local
                if (!string.IsNullOrEmpty(oldImageUrlToDelete))
                {
                    _fileStorageService.DeleteFile(oldImageUrlToDelete);
                }

                if (ImagenesAdicionales != null && ImagenesAdicionales.Count > 0)
                {
                    var dbContext = HttpContext.RequestServices.GetService<LentSoftDbContext>();
                    if (dbContext != null)
                    {
                        int maxOrder = await dbContext.ProductImages.Where(pi => pi.ProductId == product.Id).Select(pi => (int?)pi.Orden).MaxAsync() ?? 0;
                        foreach (var file in ImagenesAdicionales)
                        {
                            if (file != null && file.Length > 0)
                            {
                                var (saved, path, _) = await _fileStorageService.SaveImageAsync(file, "products", AllowedImageExtensions, MaxImageSizeBytes);
                                if (saved && !string.IsNullOrEmpty(path))
                                {
                                    dbContext.ProductImages.Add(new ProductImage
                                    {
                                        ProductId = product.Id,
                                        ImagenUrl = path,
                                        Orden = ++maxOrder,
                                        FechaCreacion = DateTime.UtcNow
                                    });
                                }
                            }
                        }
                        await dbContext.SaveChangesAsync();
                    }
                }

                bool stockAgotado = updated.Stock == 0;
                string msg = stockAgotado
                    ? $"Producto actualizado. El stock llegó a 0 y fue inactivado automáticamente."
                    : "Producto actualizado exitosamente.";

                if (isAjax)
                {
                    return Json(new { 
                        success = true, 
                        message = msg, 
                        data = updated, 
                        stockAgotado = stockAgotado 
                    });
                }

                if (stockAgotado)
                {
                    TempData["WarningMessage"] = msg;
                }
                else
                {
                    TempData["SuccessMessage"] = msg;
                }
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            var msg = "El producto fue modificado por otro usuario, vuelve a intentarlo.";
            if (isAjax) return Json(new { success = false, message = msg });
            TempData["ErrorMessage"] = msg;
        }
        catch (InvalidOperationException ex)
        {
            if (isAjax) return Json(new { success = false, message = ex.Message });
            TempData["ErrorMessage"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar el producto #{Id}", product.Id);
            var safeMsg = "Ocurrió un error al actualizar el producto. Por favor intente más tarde.";
            if (isAjax) return Json(new { success = false, message = safeMsg });
            TempData["ErrorMessage"] = safeMsg;
        }

        return RedirectToAction("Admin", "Dashboard", new { section = "inventario", subtab = "productos" });
    }

    /// <summary>
    /// Admin: Toggle product active status (POST)
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        try
        {
            var product = await _productService.GetByIdAsync(id);
            if (product == null)
            {
                return Json(new { success = false, message = "Producto no encontrado." });
            }

            if (product.Activo)
            {
                var success = await _productService.DeleteAsync(id);
                return Json(new { success, active = false, activo = false, message = "Producto inactivado exitosamente." });
            }
            else
            {
                if (product.Stock == 0)
                {
                    return Json(new { success = false, message = "No se puede activar un producto con stock 0. Reponga el inventario primero." });
                }
                var success = await _productService.ReactivateAsync(id);
                return Json(new { success, active = true, activo = true, message = "Producto activado exitosamente." });
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar estado del producto #{Id}", id);
            return Json(new { success = false, message = "Ocurrió un error al actualizar el estado del producto." });
        }
    }

    /// <summary>
    /// GET /Product/Details/{id}
    /// </summary>
    public async Task<IActionResult> Details(int id)
    {
        var product = await _productService.GetByIdAsync(id);
        if (product == null)
        {
            return NotFound();
        }

        var isFavorite = false;
        var isAuthenticated = User?.Identity?.IsAuthenticated == true;
        string? currentUserId = null;
        var isAdmin = false;
        if (isAuthenticated && User != null)
        {
            currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            isAdmin = User.IsInRole("admin");
            if (int.TryParse(currentUserId, out var userId))
            {
                var favoriteIds = await _favoriteService.GetUserFavoriteProductIdsAsync(userId);
                isFavorite = favoriteIds.Contains(id);
            }
        }

        var reviewsVm = new ProductReviewsViewModel
        {
            ProductId = id,
            IsAuthenticated = isAuthenticated,
            IsAdmin = isAdmin,
            CurrentUserId = currentUserId
        };

        if (_reviewStore != null)
        {
            reviewsVm.Summary = await _reviewStore.GetSummaryAsync(id);
            reviewsVm.Reviews = await _reviewStore.GetByProductAsync(id);
            if (isAuthenticated && !string.IsNullOrEmpty(currentUserId) && !isAdmin)
            {
                reviewsVm.CurrentUserReview = await _reviewStore.GetByUserAndProductAsync(currentUserId, id);
            }
        }

        if (_frameModelStore != null)
        {
            var customModel = await _frameModelStore.GetByProductAsync(id);
            ViewBag.HasCustomFrameModel = customModel != null && !string.IsNullOrWhiteSpace(customModel.ModelPath);
        }

        var viewModel = new ProductDetailsViewModel
        {
            Product = product,
            IsFavorite = isFavorite,
            IsAuthenticated = isAuthenticated,
            Reviews = reviewsVm
        };

        return View(viewModel);
    }

    /// <summary>
    /// GET /Product/MuestraMontura/{id?}
    /// </summary>
    public async Task<IActionResult> MuestraMontura(int? id)
    {
        var glasses = await _productService.GetGafasAsync();
        Product? preselected = null;

        if (id.HasValue)
        {
            preselected = glasses.FirstOrDefault(g => g.Id == id.Value);
            if (preselected == null)
            {
                preselected = await _productService.GetByIdAsync(id.Value);
            }
        }

        var viewModel = new MuestraMonturaViewModel
        {
            Gafas = glasses,
            PreselectedProduct = preselected
        };

        if (_frameModelStore != null)
        {
            var manifest = await _frameModelStore.GetManifestAsync();
            ViewBag.FrameModels = manifest.Models.ToDictionary(m => m.ProductId, m => m);
        }

        return View(viewModel);
    }

    /// <summary>
    /// GET /Product/CheckStock?productId={id}&quantity={qty}
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> CheckStock(int productId, int quantity)
    {
        var product = await _productService.GetByIdAsync(productId);
        if (product == null)
        {
            return Json(new { success = false, message = "Producto no encontrado." });
        }
        var available = product.Stock;
        return Json(new { success = true, available, sufficient = available >= quantity });
    }


    /// <summary>
    /// POST /Product/BulkToggleStatus (Admin AJAX)
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkToggleStatus([FromBody] BulkToggleRequest request)
    {
        if (request?.Ids == null || !request.Ids.Any())
            return Json(new { success = false, message = "No se seleccionaron productos." });

        int count = 0;
        foreach (var id in request.Ids)
        {
            var p = await _productService.GetByIdAsync(id);
            if (p == null) continue;
            if (request.Activo)
            {
                if (p.Stock > 0 && !p.Activo)
                {
                    await _productService.ReactivateAsync(id);
                    count++;
                }
            }
            else
            {
                if (p.Activo)
                {
                    await _productService.DeleteAsync(id);
                    count++;
                }
            }
        }
        return Json(new { success = true, modified = count, message = $"{count} productos actualizados correctamente." });
    }

    /// <summary>
    /// GET /Product/SearchAjax?term={term}&limit={limit}
    /// Carga bajo demanda para selectores y autocompletado de productos
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> SearchAjax(string? term, int limit = 20)
    {
        var items = await _productService.SearchAsync(term, limit);
        var results = items.Select(p => new
        {
            id = p.Id,
            nombre = p.Nombre,
            sku = p.Sku ?? "",
            precio = p.Precio,
            costoCompra = p.CostoCompra,
            stock = p.Stock,
            categoria = p.Categoria
        });

        return Json(new { success = true, data = results });
    }
}

public class BulkToggleRequest
{
    public List<int> Ids { get; set; } = new();
    public bool Activo { get; set; }
}
